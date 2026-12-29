using System;
using System.Numerics;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Ai;

// Where the strat has each seat by now: a perfect bot's walk through its orders. Kept for the humans
// too, who get the same orders and don't have to follow them.
public sealed class StratWalks(EventScheduler events)
{
    private readonly record struct Walk(Vector3 From, Vector3 To, float LeavesAt, float Speed);

    private readonly Walk?[] walks = new Walk?[8];

    // Null while it can't be told: before a seat's first order, and once something other than an order
    // has moved it, until the next one.
    public Vector3? SpotOf(PartyRole role)
    {
        if (walks[(int)role] is not { } walk) return null;
        var length = Distance(walk.From, walk.To);
        var walked = walk.Speed * MathF.Max(0f, events.Elapsed - walk.LeavesAt);
        return walked >= length ? walk.To : Vector3.Lerp(walk.From, walk.To, walked / length);
    }

    public Vector3? GoalOf(PartyRole role) => walks[(int)role]?.To;

    // Yalms off the way the last order takes, wherever on it: people set off early.
    public float? OffTheWay(PartyRole role, Vector3 position)
    {
        if (walks[(int)role] is not { } walk) return null;
        var way = walk.To - walk.From;
        var length = way.LengthSquared();
        var along = length < 1e-6f ? 1f : Math.Clamp(Vector3.Dot(Flat(position) - walk.From, way) / length, 0f, 1f);
        return Distance(position, walk.From + way * along);
    }

    internal void Order(ISimPartyMember member, float speedFactor, WalkOrder order)
    {
        var start = Flat(SpotOf(member.Role) ?? member.Position);
        var speed = order.Speed * speedFactor;
        walks[(int)member.Role] = speed <= 0f ? null : new Walk(start, Flat(order.To), MathF.Max(events.Elapsed, order.LeaveBy ?? 0f), speed);
    }

    internal void Lose(PartyRole role) => walks[(int)role] = null;

    internal void Clear() => Array.Clear(walks);

    internal static float Distance(Vector3 a, Vector3 b) => Vector3.Distance(Flat(a), Flat(b));

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };
}
