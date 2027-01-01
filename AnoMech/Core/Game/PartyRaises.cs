using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;
using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game;

// Whoever dies through no fault of a human's is raised by a bot healer, and the run goes on. A player is asked first. From the raises in FRU logs:
// up beside whoever raised them, at a fifth of their HP, with Weakness and a few seconds in which nothing hurts them.
public sealed class PartyRaises(SimWorld world)
{
    private const uint Swiftcast = 7561;
    private const ushort Raise = 148, Weakness = 43, BrinkOfDeath = 44;
    internal const ushort Transcendent = 418;
    private const float RaiseLasts = 60f, WeaknessLasts = 100f, TranscendentLasts = 5f;
    private const float SwiftcastRecast = 40f, HardCast = 8f;
    // How long a healer takes to see it, to follow Swiftcast up, and a bot to accept.
    private const float Notices = 1.5f, AfterSwiftcast = 0.7f, Accepts = 2f, LooksAgain = 1f;
    // The glow on the body, then up beside the raiser.
    private const float Glows = 1.5f;
    // With fewer than this standing the pull is lost.
    private const int Enough = 5;

    private readonly Dictionary<SimCharacter, float> swiftAgainAt = [];
    private readonly HashSet<SimCharacter> weakened = [];
    private readonly HashSet<SimCharacter> waiting = [];
    // Where the strat sent them while they lay there.
    private readonly Dictionary<SimCharacter, WalkOrder> missed = [];
    private bool plays;

    // Nobody is left to raise with.
    internal event Action? GaveUp;
    internal event Action<SimCharacter>? Raised;

    // The raise the player is asked about: who offers it, and when it is gone.
    public sealed record RaiseOffer(string From, float Until)
    {
        internal System.Numerics.Vector3 Beside { get; init; }
    }

    public RaiseOffer? Offer { get; private set; }
    public float OfferLeft => Offer is { } offer ? MathF.Max(0f, offer.Until - world.Events.Elapsed) : 0f;

    public float OfferAge => Offer is null ? 0f : RaiseLasts - OfferLeft;

    public void Accept()
    {
        if (Offer is not { } offer || world.Party.Player is not { } player) return;
        Offer = null;
        StandUp(player, offer.Beside);
    }

    // Lying there for good ends the run.
    public void Decline()
    {
        if (Offer is null) return;
        Offer = null;
        waiting.Clear();
        GaveUp?.Invoke();
    }

    // -- failing without dropping dead --

    internal const ushort DamageDown = 2911;
    private const float DamageDownLasts = 180f, LeftWithShare = 0.3f, BeyondTheWall = 2f, SameFailure = 0.5f;
    // Bots dying for a raise at once: each healer has one Swiftcast.
    private const int WalkAtOnce = 2;

    // The quiet stretches of the phase, long enough to die, be raised and be back in place.
    private readonly List<float> gaps = [];
    private readonly HashSet<SimPartyNpc> failed = [];
    private readonly Dictionary<SimPartyNpc, float> failedAt = [];
    private readonly HashSet<SimPartyNpc> walkingOff = [];

    // seconds: from now. Passed ones are skipped.
    internal void Gap(float seconds, float arenaRadius)
    {
        if (seconds < 0f) return;
        gaps.Add(world.Events.Elapsed + seconds);
        world.Events.AddLasting(Judging.None, seconds, () => WalkOff(arenaRadius));
    }

    internal bool WalksOff(SimCharacter who) => who is SimPartyNpc bot && walkingOff.Contains(bot);

    // A bot that a failed mechanic would kill gets Damage Down instead and plays on: the mechanics to come still need it.
    // In the next gap it walks into the wall and is raised. Only once: the next failure kills, as does running out of HP.
    internal bool Reprieves(SimCharacter who, uint? actionId)
    {
        if (!Active || actionId is null or SimCharacterDeathExtensions.Environment || who is not SimPartyNpc bot || failed.Contains(bot)) return false;
        if (bot.Health is not { Hp: > 0 } state || world.BotFaults.HumanCaused(bot)) return false;
        // An enrage is the end for everyone.
        if (world.Damage.Missed || !gaps.Any(at => at > world.Events.Elapsed)) return false;
        failed.Add(bot);
        failedAt[bot] = world.Events.Elapsed;
        var left = Math.Min(state.Hp, (uint)(state.MaxHp * LeftWithShare));
        var lost = (int)(state.Hp - left);
        state.SetHp(left);
        bot.HealthChanged();
        bot.AddStatus(DamageDown, DamageDownLasts);
        // Once everybody the same hit caught has been told apart, the next failure is judged afresh.
        After(LooksAgain, world.BotFaults.StartOver);
        DamageModel.NotifyDamaged(bot, lost);
        DiagnosticLog.Info($"[PartyRaises] {bot.Role} gets Damage Down and plays on.");
        return true;
    }

    // The rest of what hit them in the same moment (a second stack, its partner's spread) belongs to the one failure.
    internal bool StillTheSameFailure(SimCharacter who)
    {
        if (who is not SimPartyNpc bot || !failed.Contains(bot) || world.Events.Elapsed - failedAt.GetValueOrDefault(bot) > SameFailure) return false;
        if (bot.Health is { } state && state.Hp < (uint)(state.MaxHp * LeftWithShare))
        {
            state.SetHp((uint)(state.MaxHp * LeftWithShare));
            bot.HealthChanged();
        }
        return true;
    }

    // A tank goes only when the other one has the boss then, or it would turn on the party.
    private bool CanLeave(SimPartyNpc bot)
        => !bot.Role.IsTank() || world.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Dead: false }).Select(e => e.Enmity).OfType<EnmityList>()
            .All(list => list.Ranked.FirstOrDefault(who => who != bot && !WalksOff(who)) is ISimPartyMember { Role: PartyRole.MainTank or PartyRole.OffTank });

    private void WalkOff(float arenaRadius)
    {
        if (!Active) return;
        failed.RemoveWhere(b => b.Dead || !b.HasStatus(DamageDown));
        var standing = world.Party.ActiveMembers().Count();
        foreach (var bot in failed.Where(CanLeave).OrderBy(b => b.Role.IsTank()).ThenBy(b => b.Role).ToList())
        {
            if (walkingOff.Count >= WalkAtOnce || standing - 1 < Enough) return;
            if (!Healers().Any(h => h != bot && !walkingOff.Contains(h))) continue;
            standing--;
            walkingOff.Add(bot);
            var outward = bot.Position with { Y = 0f };
            var way = outward.LengthSquared() > 1f ? System.Numerics.Vector3.Normalize(outward) : new System.Numerics.Vector3(0f, 0f, 1f);
            DiagnosticLog.Info($"[PartyRaises] {bot.Role} walks into the wall.");
            world.BotHabits.OnItsOwn(bot, new WalkOrder(way * (arenaRadius + BeyondTheWall), AiManager.RunSpeed));
        }
    }

    // Someone is down and will be up again.
    public bool Waiting => waiting.Count > 0;

    private bool Active => plays && Plugin.Config.BotRaises && world.Health.Active;

    internal void StartRun(bool plays)
    {
        Reset();
        this.plays = plays;
    }

    internal void Reset()
    {
        plays = false;
        swiftAgainAt.Clear();
        weakened.Clear();
        waiting.Clear();
        missed.Clear();
        gaps.Clear();
        failed.Clear();
        failedAt.Clear();
        walkingOff.Clear();
        Offer = null;
    }

    internal void Missed(SimCharacter who, WalkOrder order)
    {
        if (waiting.Contains(who)) missed[who] = order;
    }

    // Before the death takes their statuses.
    internal void NoteDeath(SimCharacter who)
    {
        if (who.HasStatus(Weakness) || who.HasStatus(BrinkOfDeath)) weakened.Add(who);
        else weakened.Remove(who);
    }

    // True when somebody will raise them, so the death doesn't end the run.
    internal bool Takes(SimCharacter who, bool byEnvironment)
    {
        if (!Active || who is not (SimPartyNpc or SimPlayer)) return false;
        // A player who left the arena did that themselves.
        if (who is SimPlayer && byEnvironment || !RaiseDrill.Armed && world.BotFaults.HumanCaused(who)) return false;
        if (world.Party.ActiveMembers().Count() < Enough || !Healers().Any()) return false;
        waiting.Add(who);
        After(Notices, () => Begin(who));
        return true;
    }

    private void Begin(SimCharacter who)
    {
        if (!waiting.Contains(who) || !who.Dead) return;
        if (!Healers().Any())
        {
            Offer = null;
            waiting.Clear();
            GaveUp?.Invoke();
            return;
        }
        var now = world.Events.Elapsed;
        var free = Healers().Where(h => h.CanAttack).OrderBy(h => (h.Position - who.Position).LengthSquared()).ToList();
        if (free.Count == 0)
        {
            After(LooksAgain, () => Begin(who));
            return;
        }
        if (free.FirstOrDefault(h => now >= swiftAgainAt.GetValueOrDefault(h)) is { } swift)
        {
            swiftAgainAt[swift] = now + SwiftcastRecast;
            swift.PlayAction(Swiftcast);
            After(AfterSwiftcast, () => Land(swift, who));
        }
        else After(HardCast, () => Land(free[0], who));
    }

    private void Land(SimPartyNpc healer, SimCharacter who)
    {
        if (!waiting.Contains(who) || !who.Dead) return;
        if (!healer.CanAttack)
        {
            Begin(who);
            return;
        }
        healer.PlayAction(RaiseOf((JobId)healer.ClassJob), target: who);
        who.AddStatus(Raise, RaiseLasts);
        var beside = healer.Position;
        if (who is SimPlayer && !world.Party.IsBotDriven(who))
        {
            var offer = Offer = new RaiseOffer(healer.DisplayName, world.Events.Elapsed + RaiseLasts) { Beside = beside };
            After(RaiseLasts, () => { if (ReferenceEquals(Offer, offer)) Decline(); });
        }
        else After(Accepts, () => StandUp(who, beside));
    }

    // From FRU logs: they are beside the raiser a second or two after the Raise is gone.
    private void StandUp(SimCharacter who, System.Numerics.Vector3 at)
    {
        if (!waiting.Contains(who) || !who.Dead) return;
        who.RemoveStatus(Raise);
        if (who is SimPartyNpc) who.ActorControl.VanishForRaise();
        else who.ActorControl.GlowForRaise();
        After(Glows, () => Appear(who, at));
    }

    private void Appear(SimCharacter who, System.Numerics.Vector3 at)
    {
        if (!waiting.Remove(who) || !who.Dead) return;
        who.GetUp(at);
        who.AddStatus(weakened.Contains(who) ? BrinkOfDeath : Weakness, WeaknessLasts);
        who.AddStatus(Transcendent, TranscendentLasts);
        var walkedOff = who is SimPartyNpc bot && walkingOff.Remove(bot) | failed.Remove(bot);
        if (missed.Remove(who, out var order)) who.MoveTo(order);
        // Nothing was ordered meanwhile: back to where the strat still has them.
        else if (walkedOff && world.StratWalks.GoalOf(((ISimPartyMember)who).Role) is { } spot) who.MoveTo(new WalkOrder(spot, AiManager.RunSpeed));
        world.BotFaults.StartOver();
        DiagnosticLog.Info($"[PartyRaises] {(who as ISimPartyMember)?.Role} is up again.");
        Raised?.Invoke(who);
        // For the healers to see how low they are.
        DamageModel.NotifyDamaged(who, 1);
    }

    private IEnumerable<SimPartyNpc> Healers() => world.Party.ActiveMembers().OfType<SimPartyNpc>().Where(h => RaiseOf((JobId)h.ClassJob) != 0);

    private static uint RaiseOf(JobId job) => job switch
    {
        JobId.WhiteMage => 125,
        JobId.Scholar => 173,
        JobId.Astrologian => 3603,
        JobId.Sage => 24287,
        _ => 0,
    };

    private void After(float seconds, Action then) => world.Events.AddLasting(Judging.None, seconds, then);
}
