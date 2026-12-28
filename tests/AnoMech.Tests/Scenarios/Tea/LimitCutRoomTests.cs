using System.Numerics;
using AnoMech.Scenarios;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Tea.I1LimitCut;
using AnoMech.Scenarios.Tea.P3Wormhole;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// A human in a limit cut who stands a little off the strat's spot, or faces another way: the bots make room.
public class LimitCutRoomTests
{
    private const PartyRole Human = OffTank;

    private static readonly float[] Warps = [12.55f, 17.16f, 21.80f, 26.50f];
    private static readonly float[] Hits = [13.64f, 15.14f, 18.31f, 19.80f, 22.95f, 24.42f, 27.58f, 29.05f];
    private static readonly float[] WormholeWarps = [25.62f, 29.85f, 34.10f, 38.33f];
    private static readonly float[] WormholeHits = [26.70f, 28.17f, 30.93f, 32.40f, 35.18f, 36.65f, 39.41f, 40.88f];

    private readonly record struct Walked(float Fastest, float FurthestOut);

    // `turn` degrees round the arena from the strat's spot, `facing` degrees clockwise of straight out; null keeps the
    // facing the strat gives. The human steps there half a second before Cruise Chaser comes, stays for the hit, and
    // goes on with the strat.
    private static (ScenarioRun Run, Walked Bots) Stand(bool wormhole, int strat, int number, int axis, float turn, float? facing, float? radius = null)
    {
        var at = number % 2 == 1 ? (wormhole ? WormholeWarps : Warps)[number / 2] - 0.5f : (wormhole ? WormholeHits : Hits)[number - 1] - 1.3f;
        var hit = (wormhole ? WormholeHits : Hits)[number - 1];
        var walked = new Walked();
        var last = new Dictionary<PartyRole, Vector2>();
        var run = ScenarioRun.Execute(wormhole ? typeof(TeaP3WormholeScenario) : typeof(TeaI1LimitCutScenario), strat, 7 + axis, new ScenarioRunOptions
        {
            PlayerRole = Human,
            WriteArtifactsOnFailure = false,
            StopAt = wormhole ? 43f : 32f,
            Overrides = o =>
            {
                if (o is TeaI1LimitCutStateOverrides i1) (i1.FirstBlasterAxis, i1.Number[Human]) = (axis, number);
                if (o is TeaP3WormholeStateOverrides p3) (p3.BruteJusticeNorthWest, p3.PuddlesMirrored, p3.Number[Human]) = (axis % 2 == 0, axis > 1, number);
            },
            Probe = p =>
            {
                foreach (var role in PerRole.All.Where(r => r != Human))
                {
                    var now = Flat(p.Member(role)!.Position);
                    if (p.Time > at && p.Time < hit && last.TryGetValue(role, out var before))
                        walked = new(MathF.Max(walked.Fastest, Vector2.Distance(before, now) / ScenarioRun.FrameSeconds), MathF.Max(walked.FurthestOut, now.Length()));
                    last[role] = now;
                }
                if (p.Crossed(hit + 0.35f)) DebugBotControl.Enabled = true;
                if (!p.Crossed(at)) return;
                DebugBotControl.Enabled = false;
                var human = p.Member(Human)!;
                human.StopMoving();
                var spot = Vector2.Transform(Flat(human.Position), Matrix3x2.CreateRotation(turn * MathF.PI / 180f));
                if (radius is { } r) spot = Vector2.Normalize(spot) * r;
                human.SetPosition(new Vector3(spot.X, 0f, spot.Y));
                if (facing is not { } degrees) return;
                var way = Vector2.Transform(spot, Matrix3x2.CreateRotation(degrees * MathF.PI / 180f));
                human.SetRotation(MathF.Atan2(way.X, way.Y));
            },
        });
        return (run, walked);
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static void NoBotDies(bool wormhole, int strat, int number, params (float Turn, float? Facing, float? Radius)[] stances)
    {
        var judged = 0;
        Assert.Multiple(() =>
        {
            foreach (var axis in new[] { 0, 1, 2, 3 })
            foreach (var (turn, facing, radius) in stances)
            {
                var (run, bots) = Stand(wormhole, strat, number, axis, turn, facing, radius);
                var where = $"axis {axis}, turned {turn}, facing {facing}, at {radius}y";
                Assert.That(run.Failure, Is.Null, where);
                // Some of these spots are inside Hawk Blaster: the hit then goes to anybody.
                if (run.Deaths.Any(d => d.Role == Human && d.Time < (wormhole ? WormholeHits : Hits)[number - 1])) continue;
                judged++;
                Assert.That(run.Deaths.Where(d => d.Role != Human), Is.Empty, () => $"{where}: {run}");
                Assert.That(bots.Fastest, Is.LessThanOrEqualTo(AiManager.SprintSpeed + 0.05f), $"{where}: nobody outruns a sprint");
                Assert.That(bots.FurthestOut, Is.LessThan(19f), $"{where}: nobody walks at the wall");
            }
        });
        Assert.That(judged, Is.GreaterThanOrEqualTo(8));
    }

    // Clockwise and out, a little to either side of the spot.
    [Test]
    public void TheyStepOutOfAnOddNumbersSlash([Values(0, 1, 2)] int strat, [Values(1, 3, 5, 7)] int number)
        => NoBotDies(false, strat, number, (-10f, 90f, null), (10f, 90f, null), (10f, 0f, null), (0f, 60f, null), (0f, 90f, 14f));

    // The way Cruise Chaser faces doesn't matter to an even number, but the line to them does.
    [Test]
    public void TheyStepOutOfAnEvenNumbersCharge([Values(0, 1, 2)] int strat, [Values(2, 4, 6, 8)] int number)
        => NoBotDies(false, strat, number, (-15f, null, null), (15f, null, null), (0f, null, 14f));

    [Test]
    public void TheyMakeRoomInWormholeToo([Values(5, 7)] int number)
        => NoBotDies(true, 0, number, (-10f, 0f, null), (10f, 0f, null), (0f, 30f, null), (0f, 90f, null));

    // Nobody's step differs, whether the human stands there or a bot does.
    [Test]
    public void AHumanOnTheStratsSpotChangesNothing([Values(0, 1, 2)] int strat, [Values(1, 2, 3, 4, 5, 6, 7, 8)] int number)
    {
        Assert.That(Steps(takesOver: true), Is.EqualTo(Steps(takesOver: false)));

        List<Vector2> Steps(bool takesOver)
        {
            var steps = new List<Vector2>();
            var from = Hits[number - 1] - 0.4f;
            ScenarioRun.Execute(typeof(TeaI1LimitCutScenario), strat, 7, new ScenarioRunOptions
            {
                PlayerRole = Human,
                WriteArtifactsOnFailure = false,
                StopAt = 32f,
                Overrides = o => ((TeaI1LimitCutStateOverrides)o).Number[Human] = number,
                Probe = p =>
                {
                    if (takesOver && p.Crossed(from)) DebugBotControl.Enabled = false;
                    if (takesOver && p.Crossed(Hits[number - 1] + 0.1f)) DebugBotControl.Enabled = true;
                    steps.AddRange(PerRole.All.Where(r => r != Human).Select(r => Flat(p.Member(r)!.Position)));
                },
            });
            return steps;
        }
    }
}
