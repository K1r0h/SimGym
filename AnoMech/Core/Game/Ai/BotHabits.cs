using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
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
// While nothing is due, a bot fidgets: small steps around its spot, on a rhythm of its own. Not the one tanking.
//
// Draws from streams of its own, so the mechanic's rolls for a seed are the same at every level.
public sealed class BotHabits(SimWorld world)
{
    private sealed record Style
    {
        // Seconds before a bot follows an order: what they all take when the fight has just shown
        // something and when it hasn't, how much each one differs (standard deviation), and how much
        // each step does: mostly ReactNoise, but StrayChance of the steps are off by StrayNoise. No
        // order made in a rush waits longer than RushReact.
        public required float React { get; init; }
        public required float KnownReact { get; init; }
        public required float ReactLean { get; init; }
        public required float ReactNoise { get; init; }
        public required float StrayChance { get; init; }
        public required float StrayNoise { get; init; }
        public required float RushReact { get; init; }

        // Yalms off the spot while nothing is due, per axis, and radians off the straight line and
        // off the facing asked for. Standard deviations, up to MaxSpot.
        public required float SpotLean { get; init; }
        public required float SpotNoise { get; init; }
        public required float MaxSpot { get; init; }
        public required float Veer { get; init; }
        public required float Turn { get; init; }

        // Yalms behind the shadow that are fine on the way when something is due: something that may
        // be harmless, a known hit, an order made in a rush, a strict one, a strat steering its bot
        // itself.
        public required float Trail { get; init; }
        public required float HitTrail { get; init; }
        public required float RushTrail { get; init; }
        public required float StrictTrail { get; init; }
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

        // Seconds between bouts of fidgeting for a bot of average restlessness, how much bots differ
        // (standard deviation of the logarithm), the yalms of a middling step, and how far off its
        // spot it strays.
        public required float FidgetEvery { get; init; }
        public required float Restlessness { get; init; }
        public required float FidgetStep { get; init; }
        public required float Roam { get; init; }

        // Per order: leaves far too late or goes to the wrong spot, whatever is due.
        public required float MistakeChance { get; init; }
    }

    // Reactions, spots, paths and fidgets are measured from 485 real Futures Rewritten pulls; the
    // tolerances are what the bots survive in headless runs of every scenario.
    private static readonly Style Human = new()
    {
        React = 0.4f, KnownReact = 0.2f, ReactLean = 0.11f, ReactNoise = 0.25f, StrayChance = 0.25f, StrayNoise = 0.85f, RushReact = 1.6f,
        SpotLean = 0.3f, SpotNoise = 0.5f, MaxSpot = 1.5f, Veer = 0.13f, Turn = 0.06f,
        Trail = 1.5f, HitTrail = 1f, RushTrail = 3f, StrictTrail = 0.3f, SteerTrail = 1f,
        Late = 0.4f, HitLate = 0.2f,
        Scatter = 1f, SteerSettle = 0.1f, GroundSettle = 0.15f,
        FidgetEvery = 7f, Restlessness = 0.5f, FidgetStep = 0.7f, Roam = 1.5f,
        MistakeChance = 0f,
    };

    private static readonly Style Messy = new()
    {
        React = 0.6f, KnownReact = 0.35f, ReactLean = 0.2f, ReactNoise = 0.35f, StrayChance = 0.35f, StrayNoise = 1f, RushReact = 2f,
        SpotLean = 0.6f, SpotNoise = 0.9f, MaxSpot = 3f, Veer = 0.2f, Turn = 0.12f,
        Trail = 2f, HitTrail = 1f, RushTrail = 3f, StrictTrail = 0.3f, SteerTrail = 1f,
        Late = 0.6f, HitLate = 0.3f,
        Scatter = 1.15f, SteerSettle = 0.1f, GroundSettle = 0.15f,
        FidgetEvery = 6f, Restlessness = 0.6f, FidgetStep = 0.9f, Roam = 2.2f,
        MistakeChance = 0.002f,
    };

    private const float QuickestReaction = 0.15f;

    // The slowest anybody leaves on a strict order, or with something on the ground nearby.
    private const float StrictReact = 0.6f;

    // What was shown this long ago is no longer news.
    private const float NewsLasts = 1.2f;

    // An order can be foreseen this long ahead, but not acted on sooner than Noticing after the last
    // thing the fight has shown.
    private const float Foresight = 1.5f;
    private const float Noticing = 0.5f;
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

    // The most a bot is back on its spot ahead of that.
    private const float LatestReturn = 1f;

    private const float SmallestStep = 0.25f;
    private const float StepSpread = 0.7f;
    private const float AnotherStep = 0.45f;
    private const float BossReach = 12f;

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

    // The share of the usual mistakes to make. A strat of very many orders, any of which can cost the
    // run, asks for less than all of them.
    public float MistakeShare { get; set; } = 1f;

    // Bots with nothing else to do turn to the boss. Off for a fight whose strats count on them still
    // facing the way they came.
    public bool FaceBoss { get; set; }

    // While on, bots do just what they are told, when they are told: for a mechanic that asks whether they move at all.
    public bool ToTheLetter { get; set; }

    // For tests: whether a bot does without its habits for now.
    internal Func<PartyRole, bool>? Spares { get; set; }

    private Style? style;
    private readonly Bot?[] bots = new Bot?[8];

    // When each seat's walk that was put off (SetOff) starts, as far as is known; past ones stay.
    private readonly float[] walksAt = new float[8];

    private sealed class Bot(Rng rng, Rng fidgets, PartyRole role, Style style)
    {
        public readonly Rng Rng = rng;
        public readonly float Lean = style.ReactLean * Gauss(rng);
        public readonly Vector2 Spot = new Vector2(Gauss(rng), Gauss(rng)) * style.SpotLean;
        // Somebody who leaves early does so all run long.
        public readonly float Eagerness = rng.NextSingle();
        public Vector3 Asked;
        public Vector3 GoingTo;
        public float AskedAt = float.NegativeInfinity;
        public Func<bool>? LeaveWhen;
        public Shadow? Shadow;
        public (float Deadline, Action<float> Walk)? Early;
        public float SetsOffAt = float.NegativeInfinity;

        // Rolled ahead for the order due then; negative leaves before it. Ahead: it did.
        public (float OrderAt, float React)? Foreseen;
        public bool Ahead;

        // Its last order's slip took it somewhere else.
        public bool Astray;

        // Null while the strat hasn't settled where it wants the bot.
        public Home? Home;
        public Vector3 Stand;
        public readonly Rng Fidgets = fidgets;
        public readonly bool Circles = role is PartyRole.MainTank or PartyRole.OffTank or PartyRole.MeleeDpsA or PartyRole.MeleeDpsB;
        public readonly float FidgetEvery = style.FidgetEvery * RoleCalm(role) * MathF.Exp(style.Restlessness * Gauss(fidgets));
        public float FidgetAt;

        // The order it is being given is its own.
        public bool Musing;

        // People who cast stand still more.
        private static float RoleCalm(PartyRole role) => role switch
        {
            PartyRole.RegenHealer or PartyRole.ShieldHealer => 1.3f,
            PartyRole.PhysRangedDps or PartyRole.CasterDps => 1.7f,
            _ => 1f,
        };
    }

    // Where the strat wants a bot for now, and how far off it is fine when something is due.
    private readonly record struct Home(Vector3 Spot, float Late, float HitLate, float Speed);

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

    internal bool Active => style is not null;

    // Whether a bot went to the wrong spot on its last order, not just late or loosely to the right one.
    internal bool HeadsAstray(PartyRole role) => bots[(int)role] is { Astray: true };

    internal void StartRun(BotMovement level)
    {
        MistakeShare = 1f;
        FaceBoss = false;
        ToTheLetter = false;
        Array.Fill(walksAt, float.NegativeInfinity);
        style = level switch { BotMovement.Human => Human, BotMovement.Messy => Messy, _ => null };
        for (var i = 0; i < bots.Length; i++)
            bots[i] = style is null ? null : new Bot(world.Rng.Fork($"bot-habits-{i}"), world.Rng.Fork($"bot-fidgets-{i}"), (PartyRole)i, style);
    }

    // No order counts any more: everybody is where they want to be until the next one.
    internal void LetGo()
    {
        ToTheLetter = false;
        Array.Fill(walksAt, float.NegativeInfinity);
        if (style is null) return;
        for (var i = 0; i < bots.Length; i++)
        {
            if (bots[i] is not { } bot || world.Party.Get(i) is not SimPartyNpc member) continue;
            bot.Asked = bot.GoingTo = bot.Stand = member.Position;
            bot.LeaveWhen = null;
            bot.Shadow = null;
            bot.Early = null;
            bot.Foreseen = null;
            bot.Ahead = false;
            bot.SetsOffAt = float.NegativeInfinity;
            bot.Home = new Home(member.Position, style.Late, style.HitLate, AiManager.RunSpeed);
            bot.FidgetAt = world.Events.Elapsed + Pause(bot);
        }
    }

    internal WalkOrder Follow(SimPartyNpc member, WalkOrder order)
    {
        if (style is null || bots[(int)member.Role] is not { } bot) return order;

        // Its own idea, not the strat's.
        if (bot.Musing) return order;
        world.StratWalks.Order(member, member.SpeedFactor, order);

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
        bot.Astray = false;
        bot.LeaveWhen = null;
        bot.Shadow = null;
        bot.Home = null;
        bot.SetsOffAt = float.NegativeInfinity;
        if (speed <= 0f) return order;
        var shadow = new Shadow(shadowFrom, order.To, MathF.Max(now, order.LeaveBy ?? now), speed);
        bot.Shadow = shadow;
        if (steering || ToTheLetter) return order;

        var react = Reaction(bot, order, now);
        var offset = Shorten(bot.Spot + new Vector2(Gauss(bot.Rng), Gauss(bot.Rng)) * style.SpotNoise, style.MaxSpot);
        var veer = style.Veer * Gauss(bot.Rng);
        var turn = style.Turn * Gauss(bot.Rng);
        var hurry = bot.Rng.NextSingle();
        var slip = bot.Rng.NextSingle();
        var lateSlip = bot.Rng.NextBool();
        var slipSize = bot.Rng.NextSingle();
        var tanks = Tanks(member);
        if (tanks) (offset, veer) = (Vector2.Zero, 0f);

        if (Spares?.Invoke(member.Role) == true) return order;
        var tight = LiesOnTheGround(shadowFrom, order.To);
        if (order.Rush) react = order.Sprint ? 0f : MathF.Min(react, tight || order.Strict ? StrictReact : style.RushReact);
        var leaveAt = now + react;
        // A perfect bot ends up facing the way it came.
        var way = order.To - shadowFrom;
        var facing = order.FinalRotation ?? (way.X * way.X + way.Z * way.Z > 1e-6f ? MathF.Atan2(way.X, way.Z) : null);
        order = order with { Dawdles = true, FinalRotation = facing is { } rotation ? MathUtil.NormalizeRotation(rotation + turn) : null };
        if (slip < style.MistakeChance * MistakeShare)
        {
            if (lateSlip) return order with { LeaveWhen = () => world.Events.Elapsed >= leaveAt + 0.7f + slipSize };
            var astray = Flat(Vector2.Normalize(offset + new Vector2(1e-3f, 0f)) * (1.5f + 2f * slipSize));
            var wrong = LeavesArena(order.To + astray) ? order.To - astray : order.To + astray;
            bot.GoingTo = wrong;
            bot.Astray = true;
            return order with { To = wrong, LeaveWhen = () => world.Events.Elapsed >= leaveAt };
        }

        var (spot, scatter) = order.Scatter ?? (order.To, 0f);
        var (late, hitLate) = scatter > 0f && !order.Strict ? (style.Late, style.HitLate) : (Inch, Inch);
        var stand = bot.Spot + new Vector2(Gauss(bot.Rng), Gauss(bot.Rng)) * style.SpotNoise;
        if (tanks) stand = Vector2.Zero;
        var steered = order.Scatter is null;
        var exact = steered ? order.To + Flat(Shorten(stand, style.SteerSettle))
            : tight ? order.To + Flat(Shorten(stand, style.GroundSettle))
            : spot + Flat(Shorten(stand, scatter * style.Scatter));
        if (LeavesArena(exact)) exact = order.To;
        order = order with { To = exact };
        bot.GoingTo = exact;
        bot.Stand = exact;
        bot.Home = new Home(exact, late, hitLate, speed);
        bot.FidgetAt = MathF.Max(leaveAt, shadow.ArrivesAt) + Pause(bot);
        if (tight) order = order with { LineFrom = shadowFrom };
        else if (!steered)
        {
            var maxVeer = MathF.Min(MaxVeer, MaxStray / (StrayPerVeer * MathF.Max(FlatDistance(from, exact), 0.1f)));
            order = order with { Veer = order.Rush ? 0f : Math.Clamp(veer, -maxVeer, maxVeer) };
            var loose = exact + Flat(offset);
            var arrival = MathF.Max(leaveAt, shadow.LeavesAt) + FlatDistance(from, loose) / speed;
            if (offset != Vector2.Zero && !LeavesArena(loose) && (NextToMind(offset.Length(), late, hitLate, shadow.ArrivesAt) ?? float.PositiveInfinity) > arrival + ShortestStop + offset.Length() / speed)
            {
                order = order with { To = loose, Then = Return(member, bot, order.Speed, hurry * ShortestStop) };
                bot.Stand = loose;
            }
        }
        var to = order.To;
        var stretch = 1f / MathF.Cos(order.Veer);
        var rushTrail = order.Strict ? style.StrictTrail
            : !order.Rush ? float.PositiveInfinity
            : steered ? style.SteerTrail
            : tight ? style.StrictTrail
            : style.RushTrail;
        bot.LeaveWhen = () => ToTheLetter || world.Events.Elapsed >= leaveAt || FallsBehind(FlatDistance(member.Position, to) * stretch, shadow, late, hitLate, rushTrail);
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
                (Judging.Hit or Judging.Push, true) => style!.HitTrail,
                (Judging.Hit or Judging.Push, false) => hitLate,
                (Judging.Order, true) => rushTrail,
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

    // The sidestep back to its spot, left for the last moment but `early`.
    private WalkOrder Return(SimPartyNpc member, Bot bot, float speed, float early)
    {
        var home = bot.Home!.Value;
        return new WalkOrder(home.Spot, speed)
        {
            Sidesteps = true,
            LeaveWhen = () =>
            {
                if (ToTheLetter) return true;
                var off = FlatDistance(member.Position, home.Spot);
                return BackBy(bot, home, off) - world.Events.Elapsed < off / home.Speed + CorrectionMargin + early;
            },
        };
    }

    // When a bot this far off its spot has to be back on it; infinity for never.
    private float BackBy(Bot bot, Home home, float off)
    {
        var now = world.Events.Elapsed;
        var due = NextToMind(off, home.Late, home.HitLate, now) ?? float.PositiveInfinity;
        return bot.SetsOffAt > now && off > home.HitLate ? MathF.Min(due, bot.SetsOffAt) : due;
    }

    // When something is next due that a bot this far off its spot has to be back for.
    private float? NextToMind(float off, float late, float hitLate, float after)
    {
        foreach (var (due, judging) in world.Events.Judgings)
            if (due > after && off > (judging == Judging.Unknown ? late : hitLate)) return due;
        return null;
    }

    // Runs `walk`, which a perfect bot does `latest` seconds from now, or sooner for a bot that
    // doesn't wait for the last moment, unless leaving early is as bad as leaving late (`onTime`). What a cast will do is only known once it starts, so leaving
    // early is checked again at the time.
    internal void SetOff(SimCharacter member, Vector3 to, float latest, Action<float> walk, bool onTime = false, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var deadline = world.Events.Elapsed + latest;
        if (style is null || member is not SimPartyNpc { Role: var role } || bots[(int)role] is not { } bot)
        {
            if (member is SimPartyNpc perfect) walksAt[(int)perfect.Role] = deadline;
            world.Events.Add(latest, () => walk(deadline), file, line);
            return;
        }
        // `latest` counts from where it is, but it may still have a walk elsewhere to finish.
        var detour = FlatDistance(member.MoveDestination ?? member.Position, to) - FlatDistance(member.Position, to);
        latest = MathF.Max(0f, latest - MathF.Max(0f, detour) / AiManager.RunSpeed);
        bot.SetsOffAt = world.Events.Elapsed + latest;
        var patience = Math.Clamp(1f - bot.Eagerness + 0.25f * Gauss(bot.Rng), 0f, 1f);
        if (onTime || Spares?.Invoke(role) == true) patience = 1f;
        Wait(MathF.Min(latest, MathF.Max(QuickestReaction, latest * patience)));

        void Wait(float seconds)
        {
            walksAt[(int)role] = world.Events.Elapsed + seconds;
            world.Events.Add(Judging.None, seconds, Leave, file, line);
        }

        void Leave()
        {
            var left = deadline - world.Events.Elapsed;
            var busyUntil = LiesOnTheGround(member.Position, to) ? deadline : world.Events.LastHitBefore(deadline) ?? 0f;
            if (left <= 0f || busyUntil <= world.Events.Elapsed)
            {
                walk(deadline);
                bot.Early = (deadline, walk);
            }
            else Wait(MathF.Min(left, busyUntil - world.Events.Elapsed + LookAhead));
        }
    }

    // How long a bot will stay where it stands, as far as can be told: until the strat's next order, whoever that is for,
    // a push, or a step of its own.
    internal float StandsUntil(SimPartyNpc member)
    {
        var now = world.Events.Elapsed;
        if (!member.AtEase) return now;
        var until = float.PositiveInfinity;
        foreach (var (due, judging) in world.Events.Judgings)
        {
            if (judging is not (Judging.Order or Judging.Push) || due <= now) continue;
            until = due;
            break;
        }
        var slot = (int)member.Role;
        if (walksAt[slot] > now) until = MathF.Min(until, walksAt[slot]);
        if (bots[slot] is not { } bot) return until;
        if (bot.Foreseen is { React: < 0f } ahead && ahead.OrderAt > now) until = MathF.Min(until, ahead.OrderAt + ahead.React);
        if (bot.Home is not { } home) return until;
        if (bot.FidgetAt > now) until = MathF.Min(until, bot.FidgetAt);
        var off = FlatDistance(member.Position, home.Spot);
        if (member.MoveDestination is not null) until = MathF.Min(until, BackBy(bot, home, off) - off / home.Speed - CorrectionMargin - LatestReturn);
        return until;
    }

    // Seconds from an order to setting off. Nothing is counted for one given ahead of time, which was
    // waited for.
    private float Reaction(Bot bot, WalkOrder order, float now)
    {
        var foreseen = bot.Foreseen is { } f && MathF.Abs(f.OrderAt - now) < SteeringInterval ? f.React : (float?)null;
        var ahead = bot.Ahead;
        bot.Foreseen = null;
        bot.Ahead = false;
        var drift = Drift(bot);
        var startled = QuickestReaction * (1f + MathF.Abs(Gauss(bot.Rng)));
        if (ahead) return 0f;
        if (order.LeaveBy is not null) return Math.Clamp(drift, 0f, StrictReact);
        var isNews = now - world.Events.LastNews < NewsLasts;
        var react = (foreseen ?? style!.KnownReact + drift) + (isNews ? style!.React - style.KnownReact : 0f);
        return react < QuickestReaction ? startled : react;
    }

    private float Drift(Bot bot)
        => bot.Lean + (bot.Rng.NextSingle() < style!.StrayChance ? style.StrayNoise : style.ReactNoise) * Gauss(bot.Rng);

    // An order comes `seconds` from now. A bot that turns out to be quicker than the order leaves
    // ahead of it, unless the fight still has something to show or to judge until then.
    internal void Foresee(float seconds, Func<IAiMove> positions, string file, int line)
    {
        if (style is null || seconds <= 0f) return;
        var orderAt = world.Events.Elapsed + seconds;
        world.Events.Add(Judging.None, seconds - Foresight, () =>
        {
            for (var i = 0; i < bots.Length; i++)
            {
                if (bots[i] is not { } bot) continue;
                var react = style.KnownReact + Drift(bot);
                bot.Foreseen = (orderAt, react);
                var slot = i;
                if (react < 0f) world.Events.Add(Judging.None, orderAt + react - world.Events.Elapsed, () => LeaveAhead(slot, orderAt, positions), file, line);
            }
        }, file, line);
    }

    private void LeaveAhead(int slot, float orderAt, Func<IAiMove> positions)
    {
        var now = world.Events.Elapsed;
        if (world.Party.Get(slot) is not SimPartyNpc { AtEase: true } member || !member.IsAlive() || bots[slot] is not { } bot || Spares?.Invoke(member.Role) == true) return;
        if (now - world.Events.LastNews < Noticing || bot.SetsOffAt > now) return;
        foreach (var (due, _) in world.Events.Judgings)
        {
            if (due < orderAt - LookAhead) return;
            break;
        }
        if (positions()[slot] is not { } spot) return;
        var to = Flat(spot);
        if (LiesOnTheGround(member.Position, to) || LeavesArena(to)) return;
        bot.Shadow ??= new Shadow(member.Position, member.Position, now, AiManager.RunSpeed);
        bot.Home = null;
        bot.Ahead = true;
        Muse(member, bot, new WalkOrder(to, AiManager.RunSpeed) { Dawdles = true });
    }

    // Every frame: a step to the side now and then while there is time to be back.
    internal void Fidget(SimPartyNpc member)
    {
        if (style is null || ToTheLetter || bots[(int)member.Role] is not { Home: { } home } bot || Spares?.Invoke(member.Role) == true) return;
        var now = world.Events.Elapsed;
        if (now < bot.FidgetAt) return;
        if (!member.AtEase || !member.IsAlive() || Tanks(member))
        {
            bot.FidgetAt = now + Pause(bot);
            return;
        }
        var from = member.Position;
        if (FlatDistance(from, bot.Stand) > Displaced && FlatDistance(from, home.Spot) > Displaced) return;

        var size = Math.Clamp(style.FidgetStep * MathF.Exp(StepSpread * Gauss(bot.Fidgets)), SmallestStep, 2f * style.Roam);
        var to = home.Spot + Flat(Shorten(ToFlat(from + Sideways(member, bot, home.Spot) * size - home.Spot), style.Roam));
        var walk = FlatDistance(from, to) / home.Speed;
        var early = bot.Fidgets.NextSingle();
        var next = bot.Fidgets.NextSingle();
        var shortly = 0.1f + 0.7f * bot.Fidgets.NextSingle();
        var off = FlatDistance(to, home.Spot);
        if (AwaitsPush() || world.Obstacles.All.Count > 0 || LeavesArena(to) || LiesOnTheGround(from, to)
            || BackBy(bot, home, off) < now + walk + ShortestStop + off / home.Speed + CorrectionMargin)
        {
            bot.FidgetAt = now + shortly;
            return;
        }
        bot.Stand = to;
        bot.FidgetAt = now + walk + (next < AnotherStep ? shortly : Pause(bot));
        Muse(member, bot, new WalkOrder(to, AiManager.RunSpeed) { Sidesteps = true, Then = Return(member, bot, AiManager.RunSpeed, early) });
    }

    // Whoever a boss is on stands still, right on the spot: it turns with every step they take.
    private bool Tanks(SimPartyNpc member)
    {
        foreach (var child in world.Children)
            if (child is SimEnemy { IsActive: true, Targetable: true, Dead: false } enemy && ReferenceEquals(enemy.Target, member)) return true;
        return false;
    }

    private bool AwaitsPush()
    {
        foreach (var (_, judging) in world.Events.Judgings)
            if (judging == Judging.Push) return true;
        return false;
    }

    private static float Pause(Bot bot) => 0.3f - bot.FidgetEvery * MathF.Log(1f - bot.Fidgets.NextSingle());

    // Whoever fights up close slides around the boss, everybody else steps to either side; more
    // likely back toward the spot the further off it is.
    private Vector3 Sideways(SimPartyNpc member, Bot bot, Vector3 home)
    {
        var heading = member.Rotation;
        if (bot.Circles && NearestBoss(member.Position) is { } boss && FlatDistance(boss, member.Position) > 0.5f)
            heading = MathF.Atan2(boss.X - member.Position.X, boss.Z - member.Position.Z);
        var angle = heading + MathF.PI / 2f + (bot.Circles ? 0.25f : 0.6f) * Gauss(bot.Fidgets);
        var way = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
        var back = home - member.Position;
        var homeward = Vector3.Dot(back, way) >= 0f;
        var turnsBack = bot.Fidgets.NextSingle() < 0.5f + 0.5f * MathF.Min(1f, back.Length() / style!.Roam);
        return homeward == turnsBack ? way : -way;
    }

    // Who a bot with nothing else to do looks at.
    internal Vector3? BossFor(SimPartyNpc member)
        => FaceBoss && NearestBoss(member.Position, float.PositiveInfinity) is { } boss && FlatDistance(boss, member.Position) > 0.5f ? boss : null;

    private Vector3? NearestBoss(Vector3 from, float reach = BossReach)
    {
        Vector3? nearest = null;
        foreach (var child in world.Children)
            if (child is SimEnemy { Targetable: true, IsActive: true } enemy && FlatDistance(enemy.Position, from) < (nearest is { } best ? FlatDistance(best, from) : reach))
                nearest = enemy.Position;
        return nearest;
    }

    // A walk no strat gave: the strat's own spot for the bot stays what it was.
    internal void OnItsOwn(SimPartyNpc member, WalkOrder order)
    {
        if (style is null || bots[(int)member.Role] is not { } bot)
        {
            member.MoveTo(order);
            return;
        }
        bot.Home = null;
        Muse(member, bot, order);
    }

    private static void Muse(SimPartyNpc member, Bot bot, WalkOrder order)
    {
        bot.Musing = true;
        member.MoveTo(order);
        bot.Musing = false;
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
    private static Vector2 ToFlat(Vector3 v) => new(v.X, v.Z);
    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private static float Gauss(Rng rng)
        => MathF.Sqrt(-2f * MathF.Log(1f - rng.NextSingle())) * MathF.Cos(MathF.Tau * rng.NextSingle());
}
