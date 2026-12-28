using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Tea;

// Bots in a limit cut stand on the strat's fixed spots, which are only clear of Cruise Chaser while the number
// he goes at stands on its own. When a human holds that number and stands or faces another way, whoever would be
// hit steps out: of Alpha Sword ahead of the odd number, then of the charge toward the even one. A human on the
// strat's spot, and a pair of bots, change nothing. All times count from the moment given to Start.
internal sealed class LimitCutRoom(SimWorld world, Func<SimEnemy?> cruiseChaser, IReadOnlyList<PartyRole> numbers, LimitCutRoom.Plan plan)
{
    // One odd number and the even one after it.
    public readonly record struct Pair(float Warp, float Slash, float Charge);

    // What else a number has to be clear of at one moment: how many yalms outside it a place is, negative inside.
    public readonly record struct Other(float At, Func<int, Vector2, float> Outside)
    {
        public static Other Circle(float at, Vector2 spot, float radius) => new(at, (_, from) => Vector2.Distance(from, spot) - radius);
    }

    public sealed record Plan(IReadOnlyList<Pair> Pairs, IReadOnlyList<Other> Others)
    {
        // Where the strat has an odd number stand for its hit, and which way it faces.
        public required Func<int, (Vector2 Spot, Vector2 Facing)> Odd { get; init; }

        // Where the strat has an even number stand for its hit.
        public required Func<int, Vector2> Even { get; init; }

        // Even numbers are sent behind Cruise Chaser wherever he is, off their path.
        public bool EvenFollows { get; init; }

        // Where a number walks at a time, for a strat that steers its bots all along; null for one that sends them
        // from spot to spot.
        public Func<int, float, Vector2>? Path { get; init; }
    }

    private const float Every = 0.1f;
    private const float WatchedBefore = 1f;
    private const float WarpBehind = 2f;
    private const float ChargeHalfWidth = 5f;
    private const float ArenaEdge = 18.3f;

    // He turns to whom he charges this long before it.
    private const float TurnLead = 0.13f;
    private const float StaysFor = 0.8f;

    private const float OnSpot = 0.75f;
    private static readonly float OnSpotFacingCos = MathF.Cos(float.DegreesToRadians(8f));

    // A human still walking isn't where they will stand; this long before the charge there is no waiting any more.
    private const float Settled = 0.15f;
    private const float WaitsNoLonger = 0.8f;

    // Yalms clear of a hit: to keep a bot where it was sent, and to leave it to the strat or send it somewhere new.
    private const float Clear = 0.3f;
    private const float WellClear = 0.8f;

    private const float Trailing = 0.3f;
    private const float Horizon = 2.2f;
    private const float OffPath = 1.5f;

    private readonly Bot[] bots = Enumerable.Range(0, 8).Select(_ => new Bot()).ToArray();
    private readonly Vector2?[] lastSeen = new Vector2?[8];
    private float startedAt;
    // Once anybody was led off the strat's spots, the bots after them may be late to theirs, and count like a human.
    private bool disturbed;
    private int pairOff = -1;
    private int facingOff = -1;

    private sealed class Bot
    {
        public Vector2 Wants;
        public Vector2? SentTo;
        public bool HasSprinted;
    }

    private readonly record struct Danger(float At, Func<Vector2, float> Outside, float Weight);

    private float Clock => world.Events.Elapsed - startedAt;

    public void Start(float startsAt)
    {
        startedAt = startsAt;
        world.Events.Add(Judging.None, startsAt - world.Events.Elapsed + plan.Pairs[0].Warp - WatchedBefore, Watch);
    }

    // Whether this number is out of the strat's hands for now.
    public bool Leads(int number) => bots[number - 1].SentTo is not null;

    private void Watch()
    {
        var now = Clock;
        if (now < plan.Pairs[^1].Charge + Horizon) world.Events.Add(Judging.None, Every, Watch);
        var others = plan.Others.Where(o => o.At > now - 0.02f && o.At < now + Horizon).ToList();
        var hit = NextHit(now, out var target);
        for (var number = 1; number <= 8; number++) lastSeen[number - 1] = Member(number) is { } seen ? Flat(seen.Position) : null;
        for (var number = 1; number <= 8; number++)
        {
            var n = number;
            if (Member(n) is { } member && member.IsAlive() && world.Party.IsBotDriven(member))
                Lead(n, member, now, n == target ? null : hit, others.Select(o => new Danger(o.At, at => o.Outside(n, at), 10f)).ToList());
            else bots[n - 1].SentTo = null;
        }
    }

    // The slash or the charge that comes next, while a human has it land another way than the strat means it to.
    private Danger? NextHit(float now, out int target)
    {
        target = 0;
        var k = 0;
        while (k < plan.Pairs.Count && plan.Pairs[k].Charge <= now) k++;
        if (k == plan.Pairs.Count || now < plan.Pairs[k].Warp - WatchedBefore) return null;
        var pair = plan.Pairs[k];
        var (odd, even) = (2 * k + 1, 2 * k + 2);
        if (cruiseChaser() is not { } boss) return null;
        if (now < pair.Slash)
        {
            target = odd;
            if (Member(odd) is not { } baiter || !baiter.IsAlive()) return null;
            var isBot = world.Party.IsBotDriven(baiter);
            if (isBot && !disturbed) return null;
            var (spot, way) = plan.Odd(odd);
            var warped = now >= pair.Warp;
            if (isBot && !warped && baiter.MoveDestination is null && Vector2.Dot(Forward(baiter.Rotation), way) < OnSpotFacingCos)
                baiter.Face(baiter.Position + new Vector3(way.X, 0f, way.Y));
            var at = Flat(isBot && baiter.MoveDestination is { } goal ? goal : baiter.Position);
            var facing = isBot && !warped ? way : Forward(baiter.Rotation);
            // Only how they face as he comes counts.
            if (!warped)
            {
                facingOff = Vector2.Dot(facing, way) < OnSpotFacingCos ? k : -1;
                if (!isBot && !StandsStill(odd, at)) return null;
            }
            pairOff = facingOff == k || Vector2.Distance(at, spot) > OnSpot ? k : -1;
            if (pairOff != k) return null;
            var from = warped ? Flat(boss.Position) : at - facing * WarpBehind;
            var toward = warped && Vector2.DistanceSquared(at, from) > 0.01f ? Vector2.Normalize(at - from) : facing;
            return new Danger(pair.Slash, spotAt => OutsideQuarter(spotAt - from, toward), 1f);
        }
        target = even;
        if (Member(even) is not { } charged || !charged.IsAlive()) return null;
        var stands = Flat(charged.Position);
        var line = stands;
        if (world.Party.IsBotDriven(charged))
        {
            if (pairOff != k) return null;
            if (charged.MoveDestination is { } to) line = On(stands, Flat(to), AiManager.RunSpeed, pair.Charge - TurnLead - now);
        }
        else if (pairOff != k)
        {
            if (Vector2.Distance(stands, plan.Even(even)) <= OnSpot) return null;
            if (!StandsStill(even, stands) && pair.Charge - now > WaitsNoLonger) return null;
        }
        var origin = Flat(boss.Position);
        if (Vector2.DistanceSquared(line, origin) < 0.01f) return null;
        var along = Vector2.Normalize(line - origin);
        return new Danger(pair.Charge, spotAt => OutsideCharge(spotAt - origin, along), 1f);
    }

    private void Lead(int number, SimCharacter member, float now, Danger? hit, List<Danger> others)
    {
        var bot = bots[number - 1];
        var at = Flat(member.Position);
        var sprinting = member.HasStatus(JobActions.SprintStatus);
        bot.HasSprinted |= sprinting;
        var top = sprinting ? AiManager.SprintSpeed : AiManager.RunSpeed;

        var heading = member.MoveDestination is { } to ? Flat(to) : (Vector2?)null;
        var ordered = heading is { } h && (bot.SentTo is not { } mine || Vector2.Distance(h, mine) > 0.2f);
        if (ordered) bot.Wants = heading!.Value;
        else if (bot.SentTo is null) bot.Wants = at;

        // The strat sees to everything else itself, for whoever is where it thinks they are: not an even number that
        // follows Cruise Chaser to a displaced odd one, nor anybody still catching up.
        var baits = pairOff >= 0 && number == 2 * pairOff + 2 && now < plan.Pairs[pairOff].Charge;
        var astray = baits || disturbed && plan.Path is { } walk && Vector2.Distance(at, walk(number, now)) > OffPath;
        if (bot.SentTo is null && !astray && (hit is not { } only || StratClears(number, bot, at, now, only, AiManager.RunSpeed))) return;
        var dangers = hit is { } next ? others.Append(next).ToList() : others;

        // Whoever the charge goes at stays put for it, so the others know where it runs.
        var stays = baits && bot.SentTo is not null && plan.Pairs[pairOff].Charge - now < StaysFor;
        if (!stays && dangers.All(d => StratClears(number, bot, at, now, d, top)))
        {
            if (bot.SentTo is null) return;
            bot.SentTo = null;
            if (plan.Path is null && !ordered) Send(member, bot.Wants, AiManager.RunSpeed, number);
            return;
        }
        if (bot.SentTo is { } still && dangers.All(d => d.Outside(On(at, still, top, d.At - now)) >= Clear) && (stays || dangers.Count > 0))
        {
            if (ordered) Send(member, still, top, number);
            return;
        }

        var wants = plan.Path is { } path ? path(number, dangers.Count > 0 ? dangers.Max(d => d.At) : now + 1f) : bot.Wants;
        var (best, clears) = Best(at, wants, now, top, dangers);
        if (!clears && !sprinting && !bot.HasSprinted)
        {
            var (faster, _) = Best(at, wants, now, AiManager.SprintSpeed, dangers);
            (best, top) = (faster, AiManager.SprintSpeed);
            bot.HasSprinted = true;
            (member as ISimPartyMember)?.UseAction(JobActions.Sprint);
        }
        bot.SentTo = best;
        disturbed = true;
        Send(member, best, top, number);
    }

    // A bot steered along a path trails it a little.
    private bool StratClears(int number, Bot bot, Vector2 at, float now, Danger danger, float speed)
    {
        var follows = plan.EvenFollows && pairOff >= 0 && number == 2 * pairOff + 2 && now >= plan.Pairs[pairOff].Warp;
        if (plan.Path is not { } path || follows) return danger.Outside(On(at, bot.Wants, speed, danger.At - now)) >= WellClear;
        var there = path(number, danger.At);
        return danger.Outside(there) >= WellClear && danger.Outside(path(number, danger.At - Trailing)) >= WellClear
               && danger.Outside(On(at, there, speed, danger.At - now)) >= WellClear;
    }

    // The nearest place to where the strat wants it that it can get to clear of everything on the way.
    private static (Vector2 Spot, bool Clears) Best(Vector2 at, Vector2 wants, float now, float speed, List<Danger> dangers)
    {
        var best = (Spot: at, Cost: float.PositiveInfinity, Clears: false);
        Weigh(at);
        Weigh(wants.Length() > ArenaEdge ? Vector2.Normalize(wants) * ArenaEdge : wants);
        for (var radius = 1.3f; radius <= ArenaEdge + 0.01f; radius += 1f)
        {
            var around = Math.Max(8, (int)(MathF.Tau * radius));
            for (var k = 0; k < around; k++)
            {
                var (sin, cos) = MathF.SinCos(MathF.Tau * k / around);
                Weigh(new Vector2(sin, cos) * radius);
            }
        }
        return (best.Spot, best.Clears);

        void Weigh(Vector2 spot)
        {
            var cost = Vector2.Distance(spot, wants) + 0.5f * Vector2.Distance(spot, at);
            var clears = true;
            foreach (var danger in dangers)
            {
                var outside = danger.Outside(On(at, spot, speed, danger.At - now));
                if (outside >= WellClear) continue;
                clears = false;
                cost += outside >= Clear ? 5f : (100f + 10f * (Clear - outside)) * danger.Weight;
            }
            if (cost < best.Cost) best = (spot, cost, clears || cost < 60f);
        }
    }

    private void Send(SimCharacter member, Vector2 to, float speed, int number)
    {
        float? facing = number % 2 == 0 && cruiseChaser() is { } boss && NextEven(Clock) == number
            ? MathF.Atan2(boss.Position.X - to.X, boss.Position.Z - to.Y) : null;
        member.MoveTo(new WalkOrder(new Vector3(to.X, 0f, to.Y), speed, facing) { Rush = true, Strict = true, Sprint = speed > AiManager.RunSpeed });
        if (bots[number - 1].SentTo is not null && member.MoveDestination is { } taken) bots[number - 1].SentTo = Flat(taken);
    }

    private int NextEven(float now)
    {
        for (var k = 0; k < plan.Pairs.Count; k++)
            if (plan.Pairs[k].Charge > now) return 2 * k + 2;
        return 0;
    }

    private bool StandsStill(int number, Vector2 at) => lastSeen[number - 1] is { } before && Vector2.Distance(before, at) < Settled;

    private SimCharacter? Member(int number) => world.Party.Get(numbers[number - 1]);

    // Yalms outside a quarter circle toward `way`; negative inside.
    public static float OutsideQuarter(Vector2 from, Vector2 way)
    {
        const float half = MathF.PI / 4f;
        var length = from.Length();
        if (length < 0.01f) return 0f;
        var off = MathF.Acos(Math.Clamp(Vector2.Dot(from / length, way), -1f, 1f)) - half;
        return off >= MathF.PI / 2f ? length : length * MathF.Sin(off);
    }

    private static float OutsideCharge(Vector2 from, Vector2 way)
    {
        var ahead = Vector2.Dot(from, way);
        var side = MathF.Abs(from.X * way.Y - from.Y * way.X);
        return MathF.Max(-ahead, side - ChargeHalfWidth);
    }

    private static Vector2 On(Vector2 from, Vector2 to, float speed, float seconds)
    {
        var length = Vector2.Distance(from, to);
        var gone = speed * MathF.Max(0f, seconds);
        return gone >= length ? to : Vector2.Lerp(from, to, gone / length);
    }

    private static Vector2 Forward(float rotation) => new(MathF.Sin(rotation), MathF.Cos(rotation));

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);
}
