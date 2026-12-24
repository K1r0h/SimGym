using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Core.Game.Ai;

// Makes the bots move like people instead of like the strat's drawing: each order they get is
// followed late, a little off the spot and along a bent path. Who is slow and who stands wide is
// rolled once per run, with a smaller roll on top for every step.
//
// Nothing here knows what a mechanic needs, so an error is capped by what the run can tell:
// everything a scenario or a cast is about to do sits in the EventScheduler, so a bot that still
// reaches its spot before the first event after a perfect bot would, and leaves no earlier than the
// last event before a perfect bot does, was in the right place whenever anything could have hit it.
// On the way it may trail a perfect bot by only a little whenever something is due. How far off the
// spot it may stand is how far the strat scatters its own bots there, which the strat is known to
// survive; a spot the strat gives exactly is taken exactly.
//
// Draws from streams of its own, so the mechanic's rolls for a seed are the same at every level.
public sealed class BotHabits(SimWorld world)
{
    // Offsets are per axis, in yalms.
    private sealed record Style(
        float React, float ReactLean, float ReactNoise, float SpotLean, float SpotNoise, float Veer, float Turn,
        float Trail, float SpotStretch, float SpotSlack, float Overrun, float MistakeChance);

    private static readonly Style Human = new(
        React: 0.6f, ReactLean: 0.12f, ReactNoise: 0.25f, SpotLean: 0.2f, SpotNoise: 0.4f, Veer: 0.13f, Turn: 0.06f,
        Trail: 1f, SpotStretch: 1f, SpotSlack: 0f, Overrun: 0f, MistakeChance: 0f);

    private static readonly Style Messy = new(
        React: 0.8f, ReactLean: 0.25f, ReactNoise: 0.4f, SpotLean: 0.35f, SpotNoise: 0.7f, Veer: 0.2f, Turn: 0.12f,
        Trail: 2f, SpotStretch: 2f, SpotSlack: 0.2f, Overrun: 0.15f, MistakeChance: 0.01f);

    private const float QuickestReaction = 0.15f;
    private const float ArrivalMargin = 0.05f;
    private const float MaxVeer = 0.35f;

    // A walk that keeps `veer` off the line all the way in strays this share of veer * length.
    private const float StrayPerVeer = 0.37f;
    private const float MaxStray = 0.5f;
    private const float ArenaEdgeMargin = 0.4f;

    // An order for the same place, or one on the heels of the last, is a strat steering its bot
    // every few frames, not something new to react to.
    private const float SamePlace = 0.1f;
    private const float SteeringInterval = 0.3f;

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
        public Vector2 Offset;
        public float AskedAt = float.NegativeInfinity;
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
        var sameOrder = Vector3.Distance(order.To, bot.Asked) < SamePlace;
        var steering = now - bot.AskedAt < SteeringInterval;
        bot.Asked = order.To;
        bot.AskedAt = now;
        var spot = order.Spot ?? order.To;
        if (steering || (sameOrder && member.MoveDestination is not null))
            return bot.Offset == Vector2.Zero ? order : order with { To = spot + Flat(bot.Offset) };

        var react = MathF.Max(QuickestReaction, bot.React + style.ReactNoise * Gauss(bot.Rng));
        var offset = bot.Spot + new Vector2(Gauss(bot.Rng), Gauss(bot.Rng)) * style.SpotNoise;
        var veer = style.Veer * Gauss(bot.Rng);
        var turn = style.Turn * Gauss(bot.Rng);
        var slip = bot.Rng.NextSingle();
        var lateSlip = bot.Rng.NextBool();
        var slipSize = bot.Rng.NextSingle();

        var from = member.Position;
        var speed = order.Speed * member.SpeedFactor;
        var distance = FlatDistance(from, order.To);
        var mistaken = slip < style.MistakeChance;

        var maxVeer = MathF.Min(MaxVeer, MaxStray / (StrayPerVeer * MathF.Max(distance, 0.1f)));
        veer = Math.Clamp(veer, -maxVeer, maxVeer);
        offset = Shorten(offset, order.Scatter * style.SpotStretch + style.SpotSlack);
        if (mistaken && !lateSlip) offset = Vector2.Normalize(offset + new Vector2(1e-3f, 0f)) * (1.5f + 2f * slipSize);
        var to = offset == Vector2.Zero || LeavesArena(spot + Flat(offset)) ? order.To : spot + Flat(offset);

        if (speed > 0f && !mistaken)
        {
            var spare = Spare(now, now + distance / speed);
            if (Travel(to, veer) > distance / speed + spare) (to, veer) = (order.To, 0f);
            react = Math.Clamp(distance / speed + spare + style.Overrun - Travel(to, veer), 0f, react);
            react = MathF.Min(react, LongestTrail(now, distance / speed, react, style.Trail / speed));
        }
        else if (mistaken && lateSlip) react += 0.7f + slipSize;

        bot.Offset = to == order.To ? Vector2.Zero : offset;
        return order with
        {
            To = to, ReactSeconds = react, Veer = veer,
            FinalRotation = order.FinalRotation is { } rotation ? MathUtil.NormalizeRotation(rotation + turn) : null,
        };

        float Travel(Vector3 end, float bend) => FlatDistance(from, end) / MathF.Cos(bend) / speed;
    }

    // `react`, or `trail` if anything is due while the bot would be further behind than that.
    private float LongestTrail(float now, float walk, float react, float trail)
    {
        foreach (var due in world.Events.DueTimes)
        {
            if (due > now + walk + react) break;
            if (due > now + trail) return MathF.Min(react, trail);
        }
        return react;
    }

    // Seconds after a perfect arrival before anything can happen.
    private float Spare(float now, float arrival)
        => world.Events.NextFrom(MathF.Max(arrival, now + 1e-3f)) is { } next ? MathF.Max(0f, next - arrival - ArrivalMargin) : float.PositiveInfinity;

    // Runs `walk` `latest` seconds from now, or sooner for a bot that doesn't wait for the last
    // moment. What a cast will do is only known once it starts, so leaving early is checked again
    // at the time.
    internal void SetOff(SimCharacter member, float latest, Action walk, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (style is null || member is not SimPartyNpc { Role: var role } || bots[(int)role] is not { } bot)
        {
            world.Events.Add(latest, walk, file, line);
            return;
        }
        var deadline = world.Events.Elapsed + latest;
        var patience = Math.Clamp(1f - bot.Eagerness + 0.25f * Gauss(bot.Rng), 0f, 1f);
        Wait(MathF.Min(latest, MathF.Max(QuickestReaction, latest * patience)));

        void Wait(float seconds) => world.Events.Add(seconds, () =>
        {
            var left = deadline - world.Events.Elapsed;
            if (left <= 0f || world.Events.LastBefore(deadline) is not { } busyUntil) walk();
            else Wait(MathF.Min(left, busyUntil - world.Events.Elapsed + ArrivalMargin));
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
