using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Core.UserActions.Jobs;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Game;

// The party's damage against a phase's enrage. A scenario opens a check (Begin), says who has to be brought down
// how far (Track) and when that is judged (Decide); what only happens once the bosses are beaten goes through
// AfterCheck. A phase that is over as they die says so instead (EndsWhenBeaten, AfterPhase). A scenario that opens
// none plays as if there were no damage at all.
// Draws nothing from the run's Rng.
public sealed class DamageRace(SimWorld world)
{
    private const ushort Weakness = 43, BrinkOfDeath = 44, DamageDown = 2911, Invincibility = 775, TemporalPrison = 2165;
    private const float ComboSeconds = 30f;
    private const float SameMoment = 0.05f;

    private enum Stage { Fighting, Deciding, Missed }

    private sealed class Foe(SimEnemy enemy, double maxHealth, float floor, double damagePerHealth, float lead = 0f, float? lowest = null)
    {
        public SimEnemy Enemy => enemy;
        public double MaxHealth { get; } = maxHealth;
        public double Health { get; set; } = maxHealth;
        public float Floor { get; private set; } = floor;
        // Its HP goes no further down than this share, whatever it is hit with.
        public float Lowest { get; set; } = lowest ?? floor;
        private double cost = damagePerHealth;

        public bool Beaten => Health <= MaxHealth * Floor;
        public bool CanBeHit => enemy is { IsActive: true, Dead: false, Targetable: true } && !enemy.HasStatus(Invincibility);
        // How far it is from beaten, as the party sees it.
        public double Left => Health / MaxHealth - Floor + (Beaten ? 0 : lead);

        public void Lower(float to)
        {
            Floor = Lowest = to;
            cost = 1;
        }

        // What of it was more than it took to beat it.
        public double Take(double damage)
        {
            var stop = MaxHealth * Math.Max(Floor, Lowest);
            var room = Math.Max(0, Health - stop) * cost;
            if (damage < room)
            {
                Health -= damage / cost;
                return 0;
            }
            var over = damage - room;
            Health = Math.Max(Math.Min(Health, stop) - (Lowest < Floor ? over : 0), MaxHealth * Lowest);
            return over;
        }

        // Half of what it has left goes to `other`, of the same full HP.
        public Foe Halve(SimEnemy other, float itsFloor)
        {
            Health /= 2;
            return new Foe(other, MaxHealth, itsFloor, cost) { Health = Health };
        }

        public void Show() => enemy.SetHealth((uint)Math.Max(Beaten && Floor <= 0f ? 0 : 1, Math.Round(Health)), (uint)MaxHealth);
    }

    private sealed class Ticking(Foe foe, uint actionId, DamageOverTime dot, float strength)
    {
        public Foe Foe => foe;
        public uint ActionId => actionId;
        public int Left { get; private set; } = dot.Ticks;
        private float next = DamageOverTime.Interval;

        public double Tick(float deltaSeconds)
        {
            next -= deltaSeconds;
            if (next > 0f || Left == 0) return 0;
            next += DamageOverTime.Interval;
            Left--;
            return dot.Tick * strength;
        }
    }

    private readonly List<Foe> foes = [];
    private readonly List<Ticking> ticking = [];
    // What a Queen or a shadow has still to do: seconds left, damage.
    private readonly List<(uint CalledBy, uint ActionId, float In, double Damage)> helpers = [];
    // With when it was due.
    private readonly List<(float Due, Judging Judging, Action Action)> waiting = [];
    private readonly List<(Foe Foe, Action Action)> falls = [];
    private PhaseCheck? check;
    private Stage stage;
    private bool counts;
    private bool engaged;
    private float beganAt;
    private double needed, dealt, spare, own;
    private float secondsAveraged, secondsPressing;
    private uint comboAction;
    private float comboUntil;
    // What an event still to come was scheduled for: a later check's must not judge this one.
    private int round;
    // The fight ends as they are beaten, not at the enrage: what happens then, and when the enrage would have come.
    private (Action Down, float EnrageAt)? finish;
    // The phase ends as they are beaten: when it does on the timeline, when the enrage lands, and what else happens.
    private (float At, float EnrageAt, Action Over)? end;

    // A check was opened in this run.
    public bool Racing => check is not null;
    // The party fell short, and dies of it or just did.
    public bool Missed => stage == Stage.Missed;

    public event Action<CheckResult>? Decided;

    // Before the scenario runs. counts false: no check in this run, whatever it opens.
    internal void StartRun(bool counts)
    {
        Reset();
        this.counts = counts;
        if (counts) Natives.UserActions.Acted += OnActed;
    }

    // The party enters combat: nothing before it does any damage.
    internal void Engage()
    {
        engaged = true;
        CatchUp();
    }

    internal void Reset()
    {
        Natives.UserActions?.Acted -= OnActed;
        counts = engaged = false;
        check = null;
        stage = Stage.Fighting;
        foes.Clear();
        ticking.Clear();
        helpers.Clear();
        falls.Clear();
        waiting.Clear();
        finish = null;
        end = null;
        round++;
    }

    public void Begin(PhaseCheck phase)
    {
        if (!counts) return;
        check = phase;
        stage = Stage.Fighting;
        beganAt = world.Events.Elapsed;
        needed = dealt = spare = own = 0;
        secondsAveraged = secondsPressing = 0f;
        comboAction = 0;
        foes.Clear();
        ticking.Clear();
        helpers.Clear();
        falls.Clear();
        finish = null;
        end = null;
        round++;
    }

    // floor: the share of its HP it has to be brought down to.
    // lowest: the share its HP stops at, the floor unless said otherwise.
    // owed: damage the party still has to do on top, spread over the way down to the floor.
    // share: what it has left as it is met. lead: the party keeps it this share of its HP further down than the others.
    public void Track(SimEnemy? enemy, double maxHealth, float floor = 0f, double owed = 0, float share = 1f, float lead = 0f,
        float? lowest = null)
    {
        if (check is null || enemy is null) return;
        var toFloor = maxHealth * (1 - floor);
        foes.Add(new Foe(enemy, maxHealth, floor, (toFloor + owed) / toFloor, lead, lowest) { Health = maxHealth * share });
        // What is owed was counted when its first bearer was tracked.
        needed += toFloor - maxHealth * (1 - share);
        if (engaged) CatchUp();
    }

    // Another takes half of what one has left (TEA's Liquid Hand), and need only be brought down to its own floor.
    public void Split(SimEnemy from, SimEnemy to, float floor)
    {
        if (foes.FirstOrDefault(foe => foe.Enemy == from) is not { } whole) return;
        foes.Add(whole.Halve(to, floor));
        needed -= whole.MaxHealth * floor;
    }

    // It leaves the fight with this much damage still to do.
    public double Untrack(SimEnemy? enemy)
    {
        if (foes.FirstOrDefault(foe => foe.Enemy == enemy) is not { } gone) return 0;
        foes.Remove(gone);
        ticking.RemoveAll(dot => dot.Foe == gone);
        return Math.Max(0, gone.Health - gone.MaxHealth * gone.Floor);
    }

    // Its HP may run out from now on.
    public void LetDie(SimEnemy? enemy)
    {
        if (foes.FirstOrDefault(foe => foe.Enemy == enemy) is { } foe) foe.Lowest = foe.Floor;
    }

    // As its HP runs out, though the phase goes on; at once for one no check follows.
    public void WhenBeaten(SimEnemy? enemy, Action action)
    {
        if (foes.FirstOrDefault(foe => foe.Enemy == enemy) is { Beaten: false } foe) falls.Add((foe, action));
        else action();
    }

    // It has an enrage of its own, which goes off now.
    public void MustBeBeaten(SimEnemy? enemy, uint enrageActionId, float killsAfter)
    {
        if (check is null || stage != Stage.Fighting) return;
        if (foes.FirstOrDefault(foe => foe.Enemy == enemy) is { Beaten: false } foe) Settle(false, [foe], enrageActionId, killsAfter, phaseOver: false);
    }

    // The enrage's word on it: beaten now, or within the seconds the cast still has. lastFloor: what they have to be
    // brought down to from now on.
    public void Decide(float within = 0f, float? lastFloor = null)
    {
        if (check is null || stage != Stage.Fighting) return;
        stage = Stage.Deciding;
        if (foes.All(foe => foe.Beaten))
        {
            Settle(met: true);
            return;
        }
        if (lastFloor is { } floor) foes.ForEach(foe => foe.Lower(floor));
        if (within <= 0f)
        {
            Settle(met: false);
            return;
        }
        var asked = round;
        world.Events.Add(Judging.None, within, () =>
        {
            if (asked == round && stage == Stage.Deciding) Settle(foes.All(foe => foe.Beaten));
        });
    }

    // For a fight's last phase: beaten before the enrage, they go down there and then.
    public void FinishWhenBeaten(float enrageIn, Action down)
    {
        if (check is not null) finish = (down, world.Events.Elapsed + enrageIn);
    }

    // A phase that is over as they are beaten. What it still had coming then never comes, `over` clears the field, and
    // what follows (AfterPhase) moves to that moment. at: when it is over on its timeline, which a party that needs
    // longer has until the enrage lands to do.
    public void EndsWhenBeaten(float at, float enrageAt, Action over)
    {
        if (check is null) return;
        end = (world.Events.Elapsed + at, world.Events.Elapsed + enrageAt, over);
        world.Events.Add(Judging.None, at, DecideTheEnd);
    }

    private void DecideTheEnd()
    {
        if (end is { } due) Decide(due.EnrageAt - world.Events.Elapsed);
    }

    // What comes once the phase is over: the bosses going down, the phases after it. offset: from now, as the timeline has it.
    public void AfterPhase(Judging judging, float offset, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.AddAfterPhase(judging, offset, () =>
        {
            // The arena of a phase already under way may come in through here too: that is not its end.
            if (stage == Stage.Fighting && world.Events.Elapsed >= end?.At - SameMoment) DecideTheEnd();
            if (check is null || stage == Stage.Fighting) action();
            else waiting.Add((world.Events.Elapsed, judging, action));
        }, file, line);

    // At once unless a check is undecided, else when it is met; never when it is missed.
    public void AfterCheck(Action action)
    {
        if (check is null || stage == Stage.Fighting) action();
        else waiting.Add((world.Events.Elapsed, Judging.None, action));
    }

    private void Settle(bool met) => Settle(met, foes.Where(foe => !foe.Beaten).ToList(), check!.EnrageActionId, check.KillsAfter, phaseOver: true);

    private void Settle(bool met, IReadOnlyList<Foe> left, uint enrageActionId, float killsAfter, bool phaseOver)
    {
        var player = world.Party.Player;
        var result = new CheckResult(check!.Name, met,
            (float)(100 * spare / needed),
            string.Join(", ", left.Select(foe => Remaining(foe))),
            own, dealt > 0 ? (float)(own / dealt) : 0f, player is null || secondsAveraged > secondsPressing);
        DiagnosticLog.Info($"[DamageRace] t={world.Events.Elapsed:F2} {result.Describe()} Needed {needed:F0}, dealt {dealt:F0}.");
        Decided?.Invoke(result);
        if (met)
        {
            GoOn(phaseOver);
            return;
        }
        stage = Stage.Missed;
        var asked = round;
        world.Events.Add(Judging.None, killsAfter, () =>
        {
            if (asked != round) return;
            world.Party.WipeAllPlayers(enrageActionId, $"Enrage: {result.Left}");
            // In godmode everybody is still up, and the fight goes on.
            if (world.Party.IsAlive) GoOn(phaseOver);
        });
    }

    // As its HP bar has it, but never as having got there.
    private static string Remaining(Foe foe)
    {
        var health = Math.Max(100 * foe.Health / foe.MaxHealth, 100 * foe.Floor + 0.1);
        return FormattableString.Invariant(foe.Floor > 0f
            ? $"{foe.Enemy.DisplayName} was at {health:F1}%, needed {100 * foe.Floor:F0}%"
            : (FormattableString)$"{foe.Enemy.DisplayName} had {health:F1}% left");
    }

    private void GoOn(bool phaseOver)
    {
        stage = Stage.Fighting;
        var held = waiting.ToList();
        waiting.Clear();
        if (!phaseOver || end is not { } was)
        {
            held.ForEach(it => it.Action());
            return;
        }
        end = null;
        falls.Clear();
        var late = world.Events.Elapsed - was.At;
        DiagnosticLog.Info($"[DamageRace] t={world.Events.Elapsed:F2} {check!.Name} is over, {MathF.Abs(late):F1}s {(late < 0f ? "ahead of" : "behind")} its timeline.");
        world.Events.EndPhase(late);
        was.Over();
        foreach (var (due, judging, action) in held) world.Events.Add(judging, due - was.At, action);
    }

    // What the party would still have done by the enrage, at its pace so far.
    private void CountUntil(float enrageAt)
    {
        var fought = world.Events.Elapsed - beganAt;
        if (fought > 0f) spare += dealt / fought * Math.Max(0f, enrageAt - world.Events.Elapsed);
    }

    // The part of the phase's opening the run left out, at the average party's pace.
    private void CatchUp()
    {
        if (check is not { HitsFrom: < 0f } phase || foes.Count == 0 || dealt > 0) return;
        var missed = world.Events.Elapsed - beganAt - phase.HitsFrom;
        if (missed <= 0f) return;
        var damage = phase.Rates.Sum() * missed;
        dealt += damage;
        spare += MostLeft(foes)!.Take(damage);
    }

    internal void Tick(float deltaSeconds)
    {
        foreach (var foe in foes) foe.Show();
        if (check is null || !engaged || stage == Stage.Missed) return;
        foreach (var (role, member) in world.Party.FilledSlots())
        {
            var isPlayer = ReferenceEquals(member, world.Party.Player);
            if (isPlayer && Pressing is not null)
            {
                secondsPressing += deltaSeconds;
                continue;
            }
            if (isPlayer) secondsAveraged += deltaSeconds;
            if (MostLeft(foes.Where(foe => foe.CanBeHit)) is { } target)
                Hit(target, check.Rates[(int)role] * Pace(member) * deltaSeconds, member, isPlayer);
        }
        foreach (var dot in ticking)
            if (dot.Tick(deltaSeconds) is > 0 and var damage && dot.Foe.CanBeHit)
            {
                Hit(dot.Foe, damage, world.Party.Player, isPlayer: true);
                Show(dot.Foe, damage, 0);
            }
        ticking.RemoveAll(dot => dot.Left == 0);
        HelpersHit(deltaSeconds);
        foreach (var fall in falls.Where(fall => fall.Foe.Beaten).ToList())
        {
            falls.Remove(fall);
            fall.Action();
        }
        if (foes.Count == 0 || !foes.All(foe => foe.Beaten)) return;
        if (end is { } phase)
        {
            CountUntil(phase.EnrageAt);
            Settle(met: true);
        }
        else if (stage == Stage.Deciding) Settle(met: true);
        else if (finish is { } last)
        {
            finish = null;
            CountUntil(last.EnrageAt);
            Settle(met: true);
            last.Down();
        }
    }

    // The party keeps several bosses level, but for their leads.
    private static Foe? MostLeft(IEnumerable<Foe> among) => among.MaxBy(foe => foe.Left);

    private void Hit(Foe foe, double damage, SimCharacter? by, bool isPlayer)
    {
        if (by is not null) foe.Enemy.Enmity?.AddDamage(by, damage);
        dealt += damage;
        if (isPlayer) own += damage;
        spare += foe.Take(damage);
    }

    // The player's own number over the boss. The boss's HP goes down by the plain average: a lucky pull beats no enrage.
    private void Show(Foe foe, double damage, uint actionId)
    {
        if (world.Party.Player is { } player && Show(foe.Enemy, damage, actionId, player, PartyProcHandler.CertainCritical(player, actionId)) is { } critical)
            NumberRolls.Showed(actionId, critical);
    }

    // A bot's, for show like the attack itself: what the bots do to the HP goes by the check's rates.
    internal void ShowBotHit(SimCharacter bot, SimEnemy enemy, uint actionId)
    {
        if (bot is ISimPartyMember member && ActionDamage.Of(member.ClassJob, world.DutyLevel)?.Actions.TryGetValue(actionId, out var hit) == true)
            Show(enemy, hit.Damage * Strength(bot), actionId, bot);
    }

    // By whom: the client shows the player's own and the party's each their way.
    private static bool? Show(SimEnemy enemy, double damage, uint actionId, SimCharacter? by, bool certain = false)
    {
        if (damage < 1) return null;
        var (factor, critical, direct) = NumberRolls.Dealt(certain);
        if (enemy.Proxy is { Exists: true } chara) chara.ShowHit(actionId, (int)(damage * factor), by?.Proxy, critical, direct);
        return critical;
    }

    // Most of what a bot's Damage Down and Weakness cost the check is made up for: with the 3 to 8% an average party has to spare, one
    // mistake of a bot's in Phase 2 was the enrage, whatever the player did. Only where a bot's mistake is raised.
    private const float BotsMakeUp = 0.7f;

    private float Pace(SimCharacter member)
    {
        var strength = Strength(member);
        return member is SimPartyNpc && strength > 0f && Plugin.Config.BotRaises && world.Health.Active ? strength + (1f - strength) * BotsMakeUp : strength;
    }

    private static float Strength(SimCharacter member)
    {
        if (!member.IsAlive() || member.HasStatus(TemporalPrison)) return 0f;
        var strength = member.HasStatus(BrinkOfDeath) ? 0.44f : member.HasStatus(Weakness) ? 0.70f : 1f;
        return member.HasStatus(DamageDown) ? strength * 0.09f : strength;
    }

    // With real HP, the player at their own buttons: what a bot would do for them (stance, swaps) is theirs to do.
    internal bool PlayedByHand(SimCharacter who)
        => counts && Plugin.Config.RealHealth && ReferenceEquals(who, world.Party.Player) && Pressing is not null;

    // What the player's own buttons do, or null when they count as an average player of their seat.
    private JobDamage? Pressing
        => world.Party.Player is { } player && Natives.UserActions.Enabled && !world.Party.IsBotDriven(player) ? ActionDamage.Of(player.ClassJob, world.DutyLevel) : null;

    // The client itself refuses a press on a boss that is out of range.
    private void OnActed(PlayerAction acted)
    {
        if (check is null || !engaged || stage == Stage.Missed) return;
        if (acted is not { Step: PlayerActionStep.Resolved, ActionType: ActionType.Action }) return;
        if (Pressing is not { } job || world.Party.Player is not { } player || !player.IsAlive()) return;
        if (acted.ActionId == Helpers.QueenOverdrive && !Plugin.Game.Held) Overdrive();
        if (!job.Actions.TryGetValue(acted.ActionId, out var hit)) return;
        // The player's own buttons go on through a pause, the fight doesn't.
        if (Plugin.Game.Held)
        {
            Combos(job, acted.ActionId, hit);
            return;
        }
        if (job.Enhanced.TryGetValue(acted.ActionId, out var enhanced) && enhanced.Statuses.Any(player.HasStatus)) hit = enhanced.Hit;

        var row = Natives.Data.Action(acted.ActionId);
        var struck = Struck(hit, row, player, acted.TargetId);
        var strength = Strength(player) * (Combos(job, acted.ActionId, hit) ? 1f : hit.Uncomboed);
        var buffed = job.Buff != 0 && player.HasStatus(job.Buff);
        if (Helpers.CalledBy(acted.ActionId, world.DutyLevel) is { } helper)
        {
            var whole = job.Amount(hit, buffed) * strength * Helpers.Strength(acted.ActionId, Helpers.Battery());
            helpers.RemoveAll(h => h.CalledBy == acted.ActionId);
            helpers.AddRange(helper.Hits.Select(h => (acted.ActionId, h.ActionId, h.At, (double)(whole * h.Share))));
            return;
        }
        for (var i = 0; i < struck.Count; i++)
        {
            var damage = job.Amount(hit, buffed) * strength * (i == 0 ? 1f : hit.Splash);
            Hit(struck[i], damage, player, isPlayer: true);
            Show(struck[i], damage, AutoAttackHandler.IsAutoAttack(acted.ActionId) ? 0 : acted.ActionId);
            if (hit.Dot is not { } dot) continue;
            var foe = struck[i];
            ticking.RemoveAll(t => t.Foe == foe && (t.ActionId == acted.ActionId || dot.Ends?.Contains(t.ActionId) == true));
            ticking.Add(new Ticking(foe, acted.ActionId, dot, strength * (buffed ? job.BuffFactor : 1f)));
        }
    }

    // One with nobody to hit is lost, as for the real ones while the boss is away.
    private void HelpersHit(float deltaSeconds)
    {
        if (helpers.Count == 0) return;
        if (!world.Party.Player.IsAlive())
        {
            helpers.Clear();
            return;
        }
        for (var i = 0; i < helpers.Count; i++) helpers[i] = helpers[i] with { In = helpers[i].In - deltaSeconds };
        foreach (var due in helpers.Where(h => h.In <= 0f).ToList())
        {
            helpers.Remove(due);
            if (MostLeft(foes.Where(foe => foe.CanBeHit)) is not { } foe) continue;
            Hit(foe, due.Damage, world.Party.Player, isPlayer: true);
            Show(foe, due.Damage, due.ActionId);
        }
    }

    // Her punches are left out, and the finish comes at once.
    private void Overdrive()
    {
        var hers = helpers.Where(h => h.CalledBy == Helpers.AutomatonQueen).ToList();
        if (hers.Count == 0) return;
        helpers.RemoveAll(h => h.CalledBy == Helpers.AutomatonQueen);
        foreach (var hit in Helpers.Finish(world.DutyLevel))
            if (hers.Any(h => h.ActionId == hit.ActionId))
                helpers.Add(hers.First(h => h.ActionId == hit.ActionId) with { In = hit.At });
    }

    // The boss it was aimed at first, or the nearest for one that goes off around the player.
    private List<Foe> Struck(ActionHit hit, ActionRow? row, SimCharacter player, ulong targetId)
    {
        var there = foes.Where(foe => foe.CanBeHit).ToList();
        if (hit.Placed) return MostLeft(there) is { } any ? [any] : [];
        var around = row is { CanTargetSelf: true };
        if (around) there.RemoveAll(foe => !Reaches(player.Position, foe, row!.EffectRange));
        var first = there.FirstOrDefault(foe => (ulong)foe.Enemy.GameObjectId == targetId)
                    ?? (around ? there.MinBy(foe => Vector3.Distance(player.Position, foe.Enemy.Position)) : null);
        if (first is null) return [];
        if (hit.Splash <= 0f || row is null) return [first];
        return [first, .. there.Where(foe => foe != first && (around || Reaches(first.Enemy.Position, foe, row.EffectRange)))];
    }

    private static bool Reaches(Vector3 from, Foe foe, float range)
    {
        var way = foe.Enemy.Position - from;
        return new Vector2(way.X, way.Z).Length() <= range + foe.Enemy.HitboxRadius;
    }

    private bool Combos(JobDamage job, uint actionId, ActionHit hit)
    {
        var now = world.Events.Elapsed;
        var follows = hit.ComboFrom == 0 || comboAction == hit.ComboFrom && now <= comboUntil;
        if (!job.ComboActions.Contains(actionId)) return follows;
        comboAction = follows ? actionId : 0;
        comboUntil = now + ComboSeconds;
        return follows;
    }
}
