using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;

namespace AnoMech.Core.Game.Ai;

// Has the bots play their job's rotation (JobRotations) at the boss, for show: only the cast bars and animations go out.
// Nothing in the run can tell the difference, so it schedules no events, draws from streams of its own, and moves or turns
// nobody: a bot attacks from wherever its strat has it, and lets go of a cast to walk.
public sealed class BotAttacks(SimWorld world)
{
    private const float RecastBase = 2.5f;

    // The server is done with a cast this long before its bar runs out.
    private const float SlidecastSeconds = 0.5f;
    private const float LockAfterCast = 0.1f;
    private const float LimitBreakSeconds = 4f;
    private const uint LimitBreakCategory = 9;

    // What a press comes late by: after another press, on each round, and once the boss shows up.
    private const float PressSpread = 0.08f;
    private const float RoundSpread = 0.05f;
    private const float QuickestStart = 0.1f;
    private const float StartSpread = 0.9f;

    private const float ComboLasts = 30f;
    private const float Standstill = 0.001f;

    private sealed class Bot(SimPartyNpc member, JobRotation rotation, Rng rng)
    {
        public SimPartyNpc Member => member;
        public JobRotation Rotation => rotation;
        public Rng Rng => rng;

        public RotationStep[] String = rotation.Opener;
        public int Step;
        public readonly Queue<uint> Weaves = new();
        public int NextLoop, NextBurst;
        public float BurstAt = float.NegativeInfinity;
        public int Fillers;

        public float FreeAt, RoundAt;
        public float LastRound;
        public (RotationStep Step, SimEnemy Foe, float DoneAt)? Cast;
        public bool Idle = true;
        public Vector3 StoodAt = member.Position;
        public readonly Dictionary<uint, float> ReadyAt = new();
        public Action<uint, float>? Yields;
        public bool Broken;
    }

    private readonly Bot?[] bots = new Bot?[8];
    private readonly Dictionary<uint, ActionRow?> rows = new();
    private bool plays, engaged;
    private float clock;

    // Off for a fight that doesn't ask for it.
    public bool Enabled { get; set; }

    internal void StartRun(bool plays)
    {
        Reset();
        this.plays = plays;
    }

    // The party enters combat.
    internal void Engage() => engaged = true;

    internal void Reset()
    {
        for (var i = 0; i < bots.Length; i++) Release(i);
        Enabled = plays = engaged = false;
        clock = 0f;
    }

    // Takes down every cast bar, which the client would run on by itself.
    internal void Interrupt()
    {
        foreach (var bot in bots)
            if (bot is not null) Drop(bot);
    }

    internal void Tick(float deltaSeconds)
    {
        if (!plays || !Enabled || !engaged) return;
        clock += deltaSeconds;
        // Told to stand still, or to do nothing but walk.
        if (!Plugin.Config.BotAttacks || world.BotHabits.ToTheLetter)
        {
            Interrupt();
            return;
        }
        for (var i = 0; i < bots.Length; i++)
        {
            var member = world.Party.Get(i) as SimPartyNpc;
            if (!ReferenceEquals(bots[i]?.Member, member))
            {
                Release(i);
                bots[i] = member is null ? null : Seat(member, i);
            }
            if (bots[i] is not { Broken: false } bot) continue;
            try
            {
                Play(bot);
            }
            catch (Exception e)
            {
                bot.Broken = true;
                DiagnosticLog.Warn($"[BotAttacks] {bot.Member.Role} stops attacking for this run: {e}");
            }
        }
    }

    private Bot? Seat(SimPartyNpc member, int slot)
    {
        if (JobRotations.Of(member.ClassJob, world.DutyLevel) is not { } rotation) return null;
        var bot = new Bot(member, rotation, world.Rng.Fork($"bot-attacks-{slot}"));
        // What the strat has it do comes first, and is let finish.
        bot.Yields = (actionId, seconds) =>
        {
            Drop(bot);
            bot.Weaves.Clear();
            var busy = Row(actionId)?.ActionCategory == LimitBreakCategory ? LimitBreakSeconds : ActionLocks.Of(actionId, hardCast: false);
            bot.FreeAt = MathF.Max(bot.FreeAt, clock + MathF.Max(seconds, busy));
        };
        member.Casting.Scripted += bot.Yields;
        return bot;
    }

    private void Release(int slot)
    {
        if (bots[slot] is not { } bot) return;
        Drop(bot);
        bot.Member.Casting.Scripted -= bot.Yields;
        bots[slot] = null;
    }

    private static void Drop(Bot bot)
    {
        if (bot.Cast is not { } cast) return;
        bot.Cast = null;
        bot.Member.Casting.DropShownCast(cast.Step.Action);
    }

    private void Play(Bot bot)
    {
        var member = bot.Member;
        var walked = Vector3.DistanceSquared(member.Position, bot.StoodAt) > Standstill * Standstill;
        bot.StoodAt = member.Position;
        var foe = member.CanAttack ? NearestFoe(member) : null;
        if (bot.Cast is { } cast)
        {
            if (walked || foe is null || !CanBeHit(cast.Foe))
            {
                Drop(bot);
                bot.RoundAt = clock + bot.Rng.NextSingle() * PressSpread;
                return;
            }
            if (clock < cast.DoneAt) return;
            bot.Cast = null;
            Show(bot, cast.Step.Action, cast.Foe);
            bot.FreeAt = clock + LockAfterCast + bot.Rng.NextSingle() * PressSpread;
            Advance(bot, cast.Step);
            return;
        }
        if (foe is null)
        {
            bot.Idle = true;
            bot.Weaves.Clear();
            return;
        }
        if (bot.Idle)
        {
            bot.Idle = false;
            bot.RoundAt = MathF.Max(bot.RoundAt, clock + QuickestStart + bot.Rng.NextSingle() * StartSpread);
        }
        if (clock < bot.FreeAt || Weaves(bot, foe) || clock < bot.RoundAt) return;
        if (bot.LastRound < clock - ComboLasts && bot.Step < bot.String.Length) bot.Step = 0;
        PressNext(bot, foe);
    }

    private void PressNext(Bot bot, SimEnemy foe)
    {
        var step = NextStep(bot);
        var seconds = CastSeconds(bot, step);
        if (Reaches(bot, step.Action, foe))
        {
            if (seconds <= 0f)
            {
                Press(bot, step.Action, foe);
                Advance(bot, step);
                return;
            }
            if (StandsFor(bot, seconds - SlidecastSeconds))
            {
                bot.Cast = (step, foe, clock + seconds - SlidecastSeconds);
                StartRound(bot);
                bot.Member.Casting.ShowCast(step.Action, seconds, AimedAt(bot, Row(step.Action)!, foe));
                return;
            }
        }
        if (bot.Fillers >= bot.Rotation.OnTheMove.Length) return;
        var filler = bot.Rotation.OnTheMove[bot.Fillers];
        if (!Reaches(bot, filler, foe)) return;
        bot.Fillers++;
        Press(bot, filler, foe);
    }

    private void Press(Bot bot, uint actionId, SimEnemy foe)
    {
        StartRound(bot);
        Use(bot, actionId, foe);
    }

    private void Use(Bot bot, uint actionId, SimEnemy foe)
    {
        Show(bot, actionId, foe);
        var busy = MathF.Max(ActionLocks.Of(actionId, hardCast: false), JobRotations.Leaps.GetValueOrDefault(actionId));
        bot.FreeAt = clock + busy + bot.Rng.NextSingle() * PressSpread;
    }

    private void StartRound(Bot bot)
    {
        bot.LastRound = clock;
        bot.RoundAt = clock + bot.Rotation.Gcd + bot.Rng.NextSingle() * RoundSpread;
    }

    private static void Advance(Bot bot, RotationStep step)
    {
        bot.Step++;
        bot.Fillers = 0;
        bot.Weaves.Clear();
        foreach (var weave in step.Weaves) bot.Weaves.Enqueue(weave);
    }

    private RotationStep NextStep(Bot bot)
    {
        if (bot.Step < bot.String.Length) return bot.String[bot.Step];
        bot.Step = 0;
        if (clock >= bot.BurstAt)
        {
            bot.String = bot.Rotation.Bursts[bot.NextBurst++ % bot.Rotation.Bursts.Length];
            bot.BurstAt = clock + bot.Rotation.BurstEvery;
        }
        else bot.String = bot.Rotation.Loop[bot.NextLoop++ % bot.Rotation.Loop.Length];
        return bot.String[0];
    }

    // True while there is still something to weave before the next round, whether or not it went out just now.
    private bool Weaves(Bot bot, SimEnemy foe)
    {
        while (bot.Weaves.TryDequeue(out var weave))
        {
            var leap = JobRotations.Leaps.GetValueOrDefault(weave);
            var busy = MathF.Max(ActionLocks.Of(weave, hardCast: false), leap);
            if (clock + busy > bot.RoundAt || !Reaches(bot, weave, foe) || leap > 0f && !StandsFor(bot, leap) || !Recharged(bot, weave)) continue;
            Use(bot, weave, foe);
            return true;
        }
        return false;
    }

    private bool Recharged(Bot bot, uint actionId)
    {
        if (Row(actionId) is not { } row) return false;
        var ready = MathF.Max(clock, bot.ReadyAt.GetValueOrDefault(actionId));
        if (ready - clock > row.RecastSeconds * (Math.Max(1, (int)row.MaxCharges) - 1)) return false;
        bot.ReadyAt[actionId] = ready + row.RecastSeconds;
        return true;
    }

    private float CastSeconds(Bot bot, RotationStep step)
        => (step.CastSeconds ?? Row(step.Action)?.CastSeconds ?? 0f) * bot.Rotation.Gcd / RecastBase;

    private bool StandsFor(Bot bot, float seconds) => world.BotHabits.StandsUntil(bot.Member) > world.Events.Elapsed + seconds;

    // ── Aim ─────────────────────────────────────────────────────────────

    private void Show(Bot bot, uint actionId, SimEnemy foe)
    {
        var row = Row(actionId)!;
        bot.Member.Casting.ShowAction(actionId, AimedAt(bot, row, foe), Strikes(row) ? foe : bot.Member);
        if (Strikes(row)) world.Damage.ShowBotHit(bot.Member, foe, actionId);
    }

    private static SimCharacter AimedAt(Bot bot, ActionRow row, SimEnemy foe) => row.CanTargetSelf ? bot.Member : foe;

    // Around its user or at a target; what only helps its user or the party doesn't.
    private static bool Strikes(ActionRow row) => !row.CanTargetSelf || row.AttackType < 0;

    private bool Reaches(Bot bot, uint actionId, SimEnemy foe)
    {
        if (Row(actionId) is not { } row) return false;
        if (!Strikes(row)) return true;
        var range = row.CanTargetSelf ? row.EffectRange : row.Range < 0 ? bot.Rotation.Reach : row.Range;
        return Gap(bot.Member, foe) <= range;
    }

    private static float Gap(SimPartyNpc member, SimEnemy foe)
    {
        var way = foe.Position - member.Position;
        return new Vector2(way.X, way.Z).Length() - foe.HitboxRadius - member.HitboxRadius;
    }

    private SimEnemy? NearestFoe(SimPartyNpc member)
    {
        SimEnemy? nearest = null;
        foreach (var child in world.Children)
            if (child is SimEnemy enemy && CanBeHit(enemy) && (nearest is null || Gap(member, enemy) < Gap(member, nearest))) nearest = enemy;
        return nearest;
    }

    // The client can't deliver an action to an actor it doesn't have.
    private static bool CanBeHit(SimEnemy enemy)
        => enemy is { Targetable: true, IsActive: true, Dead: false, SpawnConfig.IsHostile: true, Proxy.Exists: true }
           && Natives.BattleCharas.IsInCharacterManager(enemy.GameObjectId.ObjectId);

    private ActionRow? Row(uint actionId)
    {
        if (!rows.TryGetValue(actionId, out var row)) rows[actionId] = row = Natives.Data.Action(actionId);
        return row;
    }
}
