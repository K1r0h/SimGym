using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Ai;

public enum Misstep
{
    WrongSpot,
    TooLate,
    TooEarly,
    OffSpot,
}

// The bot whose misstep made the run's first deadly hit deadly. Excuses: no human had a part in it,
// whoever it killed.
public sealed record BotFault(SimPartyNpc Bot, Misstep Misstep, bool Excuses)
{
    public override string ToString() => $"{Bot.DisplayName} (bot) {Misstep switch
    {
        Misstep.WrongSpot => "went to the wrong spot",
        Misstep.TooLate => "moved too late",
        Misstep.TooEarly => "moved too early",
        _ => "stood off its spot",
    }}.{(Excuses ? " Not your fault!" : "")}";
}

// Tells whether a bot is to blame for the run's first death: takes the hit that dealt it and asks who
// it would have caught with the bots where the strat has them by then. The deaths after the first
// follow from it and are never judged.
//
// Only looks, and draws nothing: a run plays out the same with or without it. Where it can't tell, it
// names nobody, since players learn from what it says.
public sealed class BotFaults(SimWorld world)
{
    // Yalms. A bot nearer its spot than this did as it was told.
    private const float WorthNaming = 0.5f;

    // A human this far off the strat's way may have changed anything, for a while. Closer than that they
    // may still have baited the hit as far aside as they were off themselves, and a little more.
    private const float HumanStrays = 3f;
    private const float StrayingCounts = 10f;
    private const float BaitSlack = 0.2f;
    private const float BaitReach = 2f;
    private const float SampleEvery = 0.1f;

    // As long as a debuff somebody shouldn't have may last.
    private const float MeddlingCounts = 60f;

    private const float Behind = 0.5f;

    private bool judged;
    private BotFault? fault;
    // Which action's hit killed each victim, for the one judged before the death is reported.
    private readonly Dictionary<SimCharacter, HashSet<uint>> victims = [];

    // The last StrayingCounts seconds of the humans: how far off the strat's way at each hit, and where they stood.
    private readonly List<(float Time, float Off)> humansOff = [];
    private readonly List<(float Time, Vector3 Position)> humansStood = [];

    // When a human's place last changed who a hit caught.
    private float meddledAt;

    // Whom a hit killed that would have caught other people with the humans in their places.
    private readonly HashSet<SimCharacter> humanCaused = [];

    internal bool HumanCaused(SimCharacter victim) => humanCaused.Contains(victim);

    // Whoever died is up again: the next death is judged like a first one.
    internal void StartOver()
    {
        judged = false;
        fault = null;
        victims.Clear();
        humanCaused.Clear();
    }

    internal void Clear()
    {
        humanCaused.Clear();
        judged = false;
        fault = null;
        victims.Clear();
        humansOff.Clear();
        humansStood.Clear();
        meddledAt = float.NegativeInfinity;
    }

    // A victim who was spared did not die: forget that hit, so a later first death is judged on its own.
    internal void Forgive(SimCharacter victim, uint actionId)
    {
        if (!victims.TryGetValue(victim, out var actions) || !actions.Remove(actionId)) return;
        if (actions.Count == 0) victims.Remove(victim);
        if (victims.Count > 0) return;
        fault = null;
        judged = false;
        // The blind window recorded nothing of what the humans did; nobody can be excused for it.
        meddledAt = world.Events.Elapsed;
    }

    // Whose fault the run's first death is; null for nobody's that can be told.
    internal BotFault? OfFirstDeath(SimCharacter victim, uint? actionId)
    {
        judged = true;
        var said = actionId is { } id && victims.TryGetValue(victim, out var actions) && actions.Contains(id) ? fault : null;
        fault = null;
        return said;
    }

    // Every hit as it is decided, before the deaths it deals. area: what it covers from an origin; null
    // for one that only ever hits its target.
    internal void Judge(EnemyActionContext hit, Func<Placement, AoeQuery>? area, Func<Func<SimCharacter, Vector3>, Placement> origin)
    {
        if (!world.BotHabits.Active) return;
        NoteHumanCaused(hit, area, origin);
        if (judged && fault is null) return;
        var now = world.Events.Elapsed;
        var party = world.Party.ActiveMembers().ToList();
        var humans = party.Where(m => m is not SimPartyNpc).ToList();
        SampleOff(humans, now);

        HashSet<SimCharacter> Caught(Func<SimCharacter, bool> inPlace)
        {
            Vector3 At(SimCharacter who) => inPlace(who) ? SpotOf(who) ?? who.Position : who.Position;
            var query = area!(origin(At));
            return party.Where(m => m != hit.Caster && query.SignedDistance(At(m)) <= 0f).ToHashSet();
        }

        var caught = area is null ? [] : Caught(_ => false);
        if (area is not null && !Caught(humans.Contains).SetEquals(caught)) meddledAt = now;

        var killed = hit.Outcomes.Where(o => o.Killed).ToList();
        if (killed.Count == 0) return;
        var found = area is null ? null : Culprit();
        if (judged)
        {
            // Two hits at once: the player's own mistake comes first, and one nobody can explain excuses nobody.
            if (found is null && (meddledAt >= now || killed.Any(o => humans.Contains(o.Target)))) fault = null;
            else if (found is null || !found.Excuses || found.Bot != fault!.Bot) fault = fault! with { Excuses = false };
            if (found is not null && fault is not null && found.Bot == fault.Bot)
                Remember(killed.Select(o => o.Target), hit.Action.ActionId);
            return;
        }
        judged = true;
        fault = found;
        Remember(killed.Select(o => o.Target), hit.Action.ActionId);

        BotFault? Culprit()
        {
            if (meddledAt >= now) return null;
            // A target only AdjustTargets added, outside the area itself: nobody can be told for it.
            if (!killed.All(o => caught.Contains(o.Target))) return null;
            // Whom it catches with every bot in place, and which bots alone make the difference to that.
            var meant = Caught(m => m is SimPartyNpc);
            if (!killed.All(o => !meant.Contains(o.Target) || o.ByHeadcount && !meant.SetEquals(caught))) return null;
            var culprits = party.OfType<SimPartyNpc>().Where(b => OffBy(b) >= WorthNaming && !Caught(m => m == b).SetEquals(caught)).ToList();
            if (culprits.Count == 0 || !Caught(m => m is SimPartyNpc b && culprits.Contains(b)).SetEquals(meant)) return null;
            var excuses = now - meddledAt > MeddlingCounts && !HumansMayHaveBaited(meant)
                && !killed.Any(o => o.ShortOfMitigation && humans.Contains(o.Target) && meant.Contains(o.Target));
            var culprit = culprits.MaxBy(OffBy)!;
            return new BotFault(culprit, MisstepOf(culprit), excuses);
        }

        // Whether a hit aimed at where a human stood would have caught other people had they stood better.
        bool HumansMayHaveBaited(HashSet<SimCharacter> meant)
        {
            var off = humansOff.Count > 0 ? humansOff.Max(seen => seen.Off) + BaitSlack : 0f;
            if (off > HumanStrays) return true;
            var at = origin(who => who.Position);
            if (!humansStood.Any(stood => LiesAhead(at, stood.Position))) return false;
            var turn = MathF.Atan2(off, MathF.Max(1f, humansStood.Min(stood => StratWalks.Distance(stood.Position, at.Position))));
            var wrongly = party.Where(m => caught.Contains(m) != meant.Contains(m)).ToList();
            return Enumerable.Range(0, 8).Select(i => at with { Position = at.Position + new Placement(default, i * MathF.PI / 4f).MoveForward(off).Position })
                .Append(at.AddToRotation(turn)).Append(at.AddToRotation(-turn))
                .Select(aside => area!(aside))
                .Any(aside => wrongly.Any(m => aside.SignedDistance(m.Position) <= 0f != caught.Contains(m)));
        }
    }

    private void NoteHumanCaused(EnemyActionContext hit, Func<Placement, AoeQuery>? area, Func<Func<SimCharacter, Vector3>, Placement> origin)
    {
        if (area is null || !hit.Outcomes.Any(o => o.Killed)) return;
        var party = world.Party.ActiveMembers().ToList();
        HashSet<SimCharacter> Caught(bool humansInPlace)
        {
            Vector3 At(SimCharacter who) => humansInPlace && who is not SimPartyNpc ? SpotOf(who) ?? who.Position : who.Position;
            var query = area(origin(At));
            return party.Where(m => m != hit.Caster && query.SignedDistance(At(m)) <= 0f).ToHashSet();
        }
        if (!Caught(true).SetEquals(Caught(false))) humanCaused.UnionWith(hit.Outcomes.Where(o => o.Killed).Select(o => o.Target));
    }

    // On top of a hit's origin, or on the line it points along.
    private static bool LiesAhead(Placement hit, Vector3 position)
    {
        var ahead = MathF.Max(0f, Vector3.Dot(position - hit.Position, hit.MoveForward(1f).Position - hit.Position));
        return StratWalks.Distance(position, hit.MoveForward(ahead).Position) < BaitReach;
    }

    // Many a hit goes where somebody stood seconds before.
    internal void Tick()
    {
        if (!world.BotHabits.Active || judged) return;
        var now = world.Events.Elapsed;
        if (humansStood.Count > 0 && now - humansStood[^1].Time < SampleEvery) return;
        humansStood.RemoveAll(stood => stood.Time < now - StrayingCounts);
        var humans = world.Party.ActiveMembers().Where(m => m is not SimPartyNpc).ToList();
        humansStood.AddRange(humans.Select(m => (now, m.Position)));
        SampleOff(humans, now, knownOnly: true);
    }

    private void SampleOff(IReadOnlyList<SimCharacter> humans, float now, bool knownOnly = false)
    {
        humansOff.RemoveAll(seen => seen.Time < now - StrayingCounts);
        if (humans.Count == 0) return;
        // Between hits only the distance aside matters: falling behind on the way is a normal reaction time.
        var off = knownOnly ? humans.Max(h => Sideways(h) ?? float.PositiveInfinity) : humans.Max(HumanOffBy);
        // Without a walk order the distance off the way is unknown, not a stray by the human.
        if (knownOnly && !float.IsFinite(off)) return;
        humansOff.Add((now, off));
    }

    private void Remember(IEnumerable<SimCharacter> killed, uint actionId)
    {
        foreach (var who in killed)
        {
            if (!victims.TryGetValue(who, out var actions)) victims[who] = actions = [];
            actions.Add(actionId);
        }
    }

    private Misstep MisstepOf(SimPartyNpc bot)
    {
        if (world.BotHabits.HeadsAstray(bot.Role)) return Misstep.WrongSpot;
        var behind = BehindBy(bot);
        return behind > Behind ? Misstep.TooLate : behind < -Behind ? Misstep.TooEarly : Misstep.OffSpot;
    }

    // Yalms off the way, or behind on it once that is further than a late start explains.
    private float HumanOffBy(SimCharacter human)
    {
        if (Sideways(human) is not { } aside) return float.PositiveInfinity;
        var behind = BehindBy(human);
        return behind > HumanStrays ? behind : aside;
    }

    private float? Sideways(SimCharacter human) => world.StratWalks.OffTheWay(RoleOf(human), human.Position);

    private float BehindBy(SimCharacter who)
    {
        var goal = world.StratWalks.GoalOf(RoleOf(who))!.Value;
        return StratWalks.Distance(who.Position, goal) - StratWalks.Distance(SpotOf(who)!.Value, goal);
    }

    private float OffBy(SimPartyNpc bot) => SpotOf(bot) is { } spot ? StratWalks.Distance(bot.Position, spot) : 0f;

    private Vector3? SpotOf(SimCharacter who) => who is ISimPartyMember ? world.StratWalks.SpotOf(RoleOf(who)) : null;

    private static PartyRole RoleOf(SimCharacter who) => ((ISimPartyMember)who).Role;
}
