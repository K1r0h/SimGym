using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Core.Game.Ai;

// Makes the bots move like people instead of like the strat's drawing: each order they get is
// followed late or early, along a bent path, to roughly the right spot, which they correct when it
// starts to matter. Who is slow and who stands wide is rolled once per run, with a smaller roll on
// top for every step.
//
// Nothing here knows what a mechanic needs, so an error is capped by what the run can tell.
// Everything a scenario or a cast is about to do sits in the EventScheduler, and each bot is
// compared with its shadow, where a perfect bot would be: whenever something is due, the bot may
// trail its shadow by only a little and has to stand where the strat put it, give or take the
// strat's own scatter. In between it is free. A strat that scatters nobody means the spot to the
// inch, and one that moves a bot itself, past AiManager, is steering it onto something.
//
// Draws from streams of its own, so the mechanic's rolls for a seed are the same at every level.
public sealed class BotHabits(SimWorld world)
{
    private sealed record Style
    {
        // Seconds before a bot follows an order: what they all take, how much each one differs
        // (standard deviation), and how much each step does. No order made in a rush waits longer
        // than RushReact.
        public required float React { get; init; }
        public required float ReactLean { get; init; }
        public required float ReactNoise { get; init; }
        public required float RushReact { get; init; }

        // Yalms off the spot while nothing is due, per axis, and radians off the straight line and
        // off the facing asked for. Standard deviations, up to MaxSpot.
        public required float SpotLean { get; init; }
        public required float SpotNoise { get; init; }
        public required float MaxSpot { get; init; }
        public required float Veer { get; init; }
        public required float Turn { get; init; }

        // Yalms behind the shadow that are fine on the way when something is due: something that may
        // be harmless, a known hit, an order made in a rush, a strat steering its bot itself.
        public required float Trail { get; init; }
        public required float HitTrail { get; init; }
        public required float RushTrail { get; init; }
        public required float SteerTrail { get; init; }

        // Yalms off the spot that are fine once the shadow stands on it. Late is for something that
        // may be harmless, HitLate for a known hit. A spot meant to the inch allows neither (Inch).
        public required float Late { get; init; }
        public required float HitLate { get; init; }

        // Where a bot settles: within this share of the strat's own scatter, or this many yalms off
        // where a perfect bot stands when steered there or with something on the ground nearby.
        public required float Scatter { get; init; }
        public required float SteerSettle { get; init; }
        public required float GroundSettle { get; init; }

        // Per order: leaves far too late or goes to the wrong spot, whatever is due.
        public required float MistakeChance { get; init; }
    }

    // Reactions, spots and paths are measured from 485 real Futures Rewritten pulls; the
    // tolerances are what the bots survive in headless runs of every scenario.
    private static readonly Style Human = new()
    {
        React = 0.6f, ReactLean = 0.12f, ReactNoise = 0.25f, RushReact = 0.6f,
        SpotLean = 0.3f, SpotNoise = 0.5f, MaxSpot = 1.5f, Veer = 0.13f, Turn = 0.06f,
        Trail = 1.5f, HitTrail = 1f, RushTrail = 0.3f, SteerTrail = 1f,
        Late = 0.4f, HitLate = 0.2f,
        Scatter = 1f, SteerSettle = 0.1f, GroundSettle = 0.15f,
        MistakeChance = 0f,
    };

    private static readonly Style Messy = new()
    {
        React = 0.85f, ReactLean = 0.25f, ReactNoise = 0.4f, RushReact = 0.8f,
        SpotLean = 0.6f, SpotNoise = 0.9f, MaxSpot = 3f, Veer = 0.2f, Turn = 0.12f,
        Trail = 2f, HitTrail = 1f, RushTrail = 0.3f, SteerTrail = 1f,
        Late = 0.6f, HitLate = 0.3f,
        Scatter = 1.15f, SteerSettle = 0.1f, GroundSettle = 0.15f,
        MistakeChance = 0.003f,
    };

    private const float QuickestReaction = 0.15f;
    private const float ArenaEdgeMargin = 0.4f;
    private const float Inch = 0.05f;
    private const float MaxVeer = 0.35f;

    // A walk that keeps `veer` off the line all the way in strays this share of veer * length.
    private const float StrayPerVeer = 0.37f;
    private const float MaxStray = 0.5f;

    // A bot stands loosely only where it gets to for at least this long, and is back on its spot
    // this long before something is due.
    private const float ShortestStop = 0.5f;
    private const float CorrectionMargin = 0.15f;

    // The largest puddles are about this wide, with a little room around them.
    private const float GroundReach = 8f;

    // Looks this far past a frame, so an event between two frames isn't missed.
    private const float LookAhead = 0.03f;

    // An order for the same place, or one on the heels of the last, is a strat steering its bot
    // every few frames, not something new to react to.
    private const float SamePlace = 0.1f;
    private const float SteeringInterval = 0.3f;

    // How far from where its last order ended a bot can be before something else has moved it.
    private const float Displaced = 0.5f;

    private Style? style;
    private readonly Bot?[] bots = new Bot?[8];

    private sealed class Bot(Rng rng, Style style)
    {
        public readonly Rng Rng = rng;
        public readonly float React = style.React + style.ReactLean * Gauss(rng);
        public readonly Vector2 Spot = new Vector2(Gauss(rng), Gauss(rng)) * style.SpotLean;
        // Somebody who leaves early does so all run long.
        public readonly float Eagerness = rng.NextSingle();
        public Vector3 Asked;
        public Vector3 GoingTo;
        public float AskedAt = float.NegativeInfinity;
        public Func<bool>? LeaveWhen;
        public Shadow? Shadow;
        public (float Deadline, Action<float> Walk)? Early;
    }

    // A perfect bot's walk.
    private readonly record struct Shadow(Vector3 From, Vector3 To, float LeavesAt, float Speed)
    {
        public float ArrivesAt => LeavesAt + FlatDistance(From, To) / Speed;
        public float Remaining(float time) => MathF.Max(0f, FlatDistance(From, To) - Speed * MathF.Max(0f, time - LeavesAt));

        public Vector3 At(float time)
        {
            var length = FlatDistance(From, To);
            return length < 1e-3f ? To : Vector3.Lerp(To, From, Remaining(time) / length);
        }
    }

    internal void StartRun(BotMovement level)
    {
        style = level switch { BotMovement.Human => Human, BotMovement.Messy => Messy, _ => null };
        for (var i = 0; i < bots.Length; i++)
            bots[i] = style is null ? null : new Bot(world.Rng.Fork($"bot-habits-{i}"), style);
    }

    internal WalkOrder Follow(SimPartyNpc member, WalkOrder order)
    {
        if (style is null || bots[(int)member.Role] is not { } bot) return order;

        var now = world.Events.Elapsed;
        // A walk the bot started early was meant to follow this order.
        if (bot.Early is { } early && early.Deadline > now) world.Events.Add(Judging.None, early.Deadline - now, () => early.Walk(early.Deadline));
        bot.Early = null;
        var sameOrder = Vector3.Distance(order.To, bot.Asked) < SamePlace && member.MoveDestination is not null;
        var steering = now - bot.AskedAt < SteeringInterval;
        var from = member.Position;
        var speed = order.Speed * member.SpeedFactor;
        var shadowFrom = bot.Shadow is { } last && (member.MoveDestination is not null || FlatDistance(from, bot.GoingTo) < Displaced)
            ? last.At(now)
            : from;
        bot.Asked = order.To;
        bot.AskedAt = now;
        if (sameOrder) return order with { To = bot.GoingTo, LeaveWhen = bot.LeaveWhen };
        bot.GoingTo = order.To;
        bot.LeaveWhen = null;
        bot.Shadow = null;
        if (speed <= 0f) return order;
        var shadow = new Shadow(shadowFrom, order.To, MathF.Max(now, order.LeaveBy ?? now), speed);
        bot.Shadow = shadow;
        if (steering) return order;

        var react = MathF.Max(QuickestReaction, bot.React + style.ReactNoise * Gauss(bot.Rng));
        var offset = Shorten(bot.Spot + new Vector2(Gauss(bot.Rng), Gauss(bot.Rng)) * style.SpotNoise, style.MaxSpot);
        var veer = style.Veer * Gauss(bot.Rng);
        var turn = style.Turn * Gauss(bot.Rng);
        var hurry = bot.Rng.NextSingle();
        var slip = bot.Rng.NextSingle();
        var lateSlip = bot.Rng.NextBool();
        var slipSize = bot.Rng.NextSingle();

        if (order.Rush) react = order.Sprint ? 0f : MathF.Min(react, style.RushReact);
        var leaveAt = now + react;
        // A perfect bot ends up facing the way it came.
        var way = order.To - shadowFrom;
        var facing = order.FinalRotation ?? (way.X * way.X + way.Z * way.Z > 1e-6f ? MathF.Atan2(way.X, way.Z) : null);
        order = order with { Dawdles = true, FinalRotation = facing is { } rotation ? MathUtil.NormalizeRotation(rotation + turn) : null };
        if (slip < style.MistakeChance)
        {
            if (lateSlip) return order with { LeaveWhen = () => world.Events.Elapsed >= leaveAt + 0.7f + slipSize };
            var astray = Flat(Vector2.Normalize(offset + new Vector2(1e-3f, 0f)) * (1.5f + 2f * slipSize));
            var wrong = LeavesArena(order.To + astray) ? order.To - astray : order.To + astray;
            bot.GoingTo = wrong;
            return order with { To = wrong, LeaveWhen = () => world.Events.Elapsed >= leaveAt };
        }

        var (spot, scatter) = order.Scatter ?? (order.To, 0f);
        var (late, hitLate) = scatter > 0f ? (style.Late, style.HitLate) : (Inch, Inch);
        var stand = bot.Spot + new Vector2(Gauss(bot.Rng), Gauss(bot.Rng)) * style.SpotNoise;
        var steered = order.Scatter is null;
        var tight = LiesOnTheGround(shadowFrom, order.To);
        var exact = steered ? order.To + Flat(Shorten(stand, style.SteerSettle))
            : tight ? order.To + Flat(Shorten(stand, style.GroundSettle))
            : spot + Flat(Shorten(stand, scatter * style.Scatter));
        if (LeavesArena(exact)) exact = order.To;
        order = order with { To = exact };
        bot.GoingTo = exact;
        if (tight) order = order with { LineFrom = shadowFrom };
        else if (!steered)
        {
            var maxVeer = MathF.Min(MaxVeer, MaxStray / (StrayPerVeer * MathF.Max(FlatDistance(from, exact), 0.1f)));
            order = order with { Veer = order.Rush ? 0f : Math.Clamp(veer, -maxVeer, maxVeer) };
            var loose = exact + Flat(offset);
            var arrival = MathF.Max(leaveAt, shadow.LeavesAt) + FlatDistance(from, loose) / speed;
            if (offset != Vector2.Zero && !LeavesArena(loose) && (NextToMind(offset.Length(), late, hitLate, shadow.ArrivesAt) ?? float.PositiveInfinity) > arrival + ShortestStop + offset.Length() / speed)
                order = order with
                {
                    To = loose,
                    Then = new WalkOrder(exact, order.Speed)
                    {
                        Sidesteps = true,
                        LeaveWhen = () => NextToMind(FlatDistance(member.Position, exact), late, hitLate, world.Events.Elapsed) is { } due
                                          && due - world.Events.Elapsed < FlatDistance(member.Position, exact) / speed + CorrectionMargin + hurry * ShortestStop,
                    },
                };
        }
        var to = order.To;
        var stretch = 1f / MathF.Cos(order.Veer);
        var rushTrail = !order.Rush ? float.PositiveInfinity : steered ? style.SteerTrail : style.RushTrail;
        bot.LeaveWhen = () => world.Events.Elapsed >= leaveAt || FallsBehind(FlatDistance(member.Position, to) * stretch, shadow, late, hitLate, rushTrail);
        return order with { LeaveWhen = bot.LeaveWhen };
    }

    // Whether a bot with `distance` to go is too far behind its shadow when something is due, unless
    // it leaves now.
    private bool FallsBehind(float distance, Shadow shadow, float late, float hitLate, float rushTrail)
    {
        var now = world.Events.Elapsed + LookAhead;
        var arrives = MathF.Max(now + distance / shadow.Speed, shadow.ArrivesAt);
        foreach (var (due, judging) in world.Events.Judgings)
        {
            if (due <= world.Events.Elapsed) continue;
            if (due > arrives) break;
            if (judging == Judging.Order && float.IsPositiveInfinity(rushTrail)) continue;
            var ahead = shadow.Remaining(due);
            if (judging == Judging.Order && ahead == 0f) continue;
            var left = MathF.Max(0f, distance - shadow.Speed * MathF.Max(0f, due - now));
            var allowed = (judging, ahead > 0f) switch
            {
                (Judging.Hit, true) => style!.HitTrail,
                (Judging.Hit, false) => hitLate,
                (_, true) => style!.Trail,
                _ => late,
            };
            if (ahead > 0f) allowed = MathF.Min(allowed, rushTrail);
            if (left - ahead > allowed) return true;
        }
        return false;
    }

    // Whether the scenario has put anything down near the way: a puddle has to be passed the way the
    // strat passes it.
    private bool LiesOnTheGround(Vector3 from, Vector3 to)
    {
        var way = new Vector2(to.X - from.X, to.Z - from.Z);
        foreach (var child in world.Children)
        {
            if (child is not SimEventObject { IsActive: true } thing) continue;
            var there = new Vector2(thing.Position.X - from.X, thing.Position.Z - from.Z);
            var along = way.LengthSquared() > 1e-6f ? Math.Clamp(Vector2.Dot(there, way) / way.LengthSquared(), 0f, 1f) : 0f;
            if (Vector2.Distance(there, way * along) < GroundReach) return true;
        }
        return false;
    }

    // When something is next due that a bot this far off its spot has to be back for.
    private float? NextToMind(float off, float late, float hitLate, float after)
    {
        foreach (var (due, judging) in world.Events.Judgings)
            if (due > after && off > (judging == Judging.Unknown ? late : hitLate)) return due;
        return null;
    }

    // Runs `walk`, which a perfect bot does `latest` seconds from now, or sooner for a bot that
    // doesn't wait for the last moment. What a cast will do is only known once it starts, so leaving
    // early is checked again at the time.
    internal void SetOff(SimCharacter member, Vector3 to, float latest, Action<float> walk, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var deadline = world.Events.Elapsed + latest;
        if (style is null || member is not SimPartyNpc { Role: var role } || bots[(int)role] is not { } bot)
        {
            world.Events.Add(latest, () => walk(deadline), file, line);
            return;
        }
        var patience = Math.Clamp(1f - bot.Eagerness + 0.25f * Gauss(bot.Rng), 0f, 1f);
        Wait(MathF.Min(latest, MathF.Max(QuickestReaction, latest * patience)));

        void Wait(float seconds) => world.Events.Add(Judging.None, seconds, () =>
        {
            var left = deadline - world.Events.Elapsed;
            var busyUntil = LiesOnTheGround(member.Position, to) ? deadline : world.Events.LastHitBefore(deadline) ?? 0f;
            if (left <= 0f || busyUntil <= world.Events.Elapsed)
            {
                walk(deadline);
                bot.Early = (deadline, walk);
            }
            else Wait(MathF.Min(left, busyUntil - world.Events.Elapsed + LookAhead));
        }, file, line);
    }

    internal Vector3 Aim(SimPartyNpc member, Vector3 target)
    {
        if (style is null || bots[(int)member.Role] is not { } bot) return target;
        var angle = style.Turn * Gauss(bot.Rng);
        var (sin, cos) = MathF.SinCos(angle);
        var away = target - member.Position;
        return member.Position + new Vector3(away.X * cos - away.Z * sin, away.Y, away.X * sin + away.Z * cos);
    }

    private bool LeavesArena(Vector3 spot)
        => world.IsOutsideArena(spot + Vector3.Normalize(spot with { Y = 0f } + new Vector3(1e-3f, 0f, 0f)) * ArenaEdgeMargin);

    private static Vector2 Shorten(Vector2 v, float max) => v.Length() is var length && length > max ? v * (max / length) : v;
    private static Vector3 Flat(Vector2 v) => new(v.X, 0f, v.Y);
    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private static float Gauss(Rng rng)
        => MathF.Sqrt(-2f * MathF.Log(1f - rng.NextSingle())) * MathF.Cos(MathF.Tau * rng.NextSingle());
}
