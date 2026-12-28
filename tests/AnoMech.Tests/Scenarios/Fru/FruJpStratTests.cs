using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2MirrorMirror;
using AnoMech.Scenarios.Fru.P2Usurper;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// Messy bots are left out where a run has to clear: they make real mistakes on any strat.
public class FruJpStratTests
{
    private static readonly PartyRole[] Priority = [RegenHealer, ShieldHealer, MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static IEnumerable<Type> Scenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is FruZone).Select(s => s.GetType());

    private static int StratOf(Type scenario)
    {
        var strats = ((IScenario)Activator.CreateInstance(scenario)!).AiStrats;
        return Enumerable.Range(0, strats.Count).First(i => strats[i].Group == "JP");
    }

    private static Dictionary<PartyRole, Vector2> Spots<TScenario, TOverrides>(float at, int seed, Action<TOverrides> overrides) where TScenario : IScenario
        => BotSpots.At<TScenario>(seed, [at], StratOf(typeof(TScenario)), o => overrides((TOverrides)o))[at];

    private static Vector2 Octant(float octant, float radius)
        => new(MathF.Sin(octant * MathF.PI / 4) * radius, -MathF.Cos(octant * MathF.PI / 4) * radius);

    private static void Stands(Dictionary<PartyRole, Vector2> spots, PartyRole role, Vector2 at, float within = 1f)
        => Assert.That(Vector2.Distance(spots[role], at), Is.LessThan(within), $"{role} is at {spots[role]}, not {at}");

    private static void Clears(Type scenario, int seed, BotMovement level, Action<object>? overrides = null, PartyRole? player = null)
    {
        var options = new ScenarioRunOptions { WriteArtifactsOnFailure = false, Configure = c => c.BotMovement = level, PlayerRole = player };
        if (overrides is not null) options = options with { Overrides = overrides };
        var run = ScenarioRun.Execute(scenario, StratOf(scenario), seed, options);
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void ClearsFromEverySeat([ValueSource(nameof(Scenarios))] Type scenario, [Values] PartyRole player)
        => Clears(scenario, 6200 + (int)player, BotMovement.Perfect, player: player);

    [Test]
    public void EveryOpenerAndSafeLineClears([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level, [Values] bool openerPairs, [Values] bool imagePairs, [Range(0, 3)] int line)
    {
        foreach (var stacks in new[] { true, false })
            Clears(typeof(FruP1FatebreakerScenario), 40 + line, level, o =>
            {
                var overrides = (FruP1FatebreakerStateOverrides)o;
                (overrides.OpenerPairs, overrides.ImagePairs, overrides.SafeLine, overrides.UtopianStacks) = (openerPairs, imagePairs, line, stacks);
            });
    }

    [Test]
    public void EveryTowerPatternClears([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level, [Range(0, 9)] int pattern, [Values] bool east)
        => Clears(typeof(FruP1TowersScenario), 60 + pattern, level, o =>
        {
            var overrides = (FruP1FatebreakerStateOverrides)o;
            (overrides.SoakPattern, overrides.TowersEast, overrides.TowersKnockback) = (pattern, east, pattern % 2 == 0);
        });

    [Test]
    public void EveryOrderOfFaithElementsClears([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level, [Range(0, 15)] int fires)
        => Clears(typeof(FruP1FallOfFaithScenario), 80 + fires, level, o =>
        {
            var overrides = (FruP1FatebreakerStateOverrides)o;
            (overrides.FaithFire1, overrides.FaithFire2, overrides.FaithFire3, overrides.FaithFire4) = ((fires & 1) > 0, (fires & 2) > 0, (fires & 4) > 0, (fires & 8) > 0);
        });

    [Test]
    public void EveryRedMirrorClears([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level, [Range(0, 3)] int pattern, [Values] bool pairs)
    {
        for (var blue = 0; blue < 8; blue++)
            Clears(typeof(FruP2MirrorMirrorScenario), 100 + blue, level, o =>
            {
                var overrides = (FruP2MirrorMirrorStateOverrides)o;
                (overrides.BlueOctant, overrides.RedPattern, overrides.Pairs) = (blue, pattern, pairs);
            });
    }

    [Test]
    public void TheIntermissionClears([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level, [Range(1, 5)] int seed) => Clears(typeof(FruP2IntermissionScenario), seed, level);

    [Test]
    public void TheClockIsTheMainTankNorthTheOffTankSouthAndHealersOnTheSides()
    {
        var spots = Spots<FruP1FatebreakerScenario, FruP1FatebreakerStateOverrides>(12f, 1, o => o.OpenerPairs = true);
        PartyRole[] clockwise = [MainTank, CasterDps, ShieldHealer, MeleeDpsB, OffTank, MeleeDpsA, RegenHealer, PhysRangedDps];
        Assert.Multiple(() =>
        {
            for (var octant = 0; octant < clockwise.Length; octant++)
                Stands(spots, clockwise[octant], Octant(octant, spots[clockwise[octant]].Length()), 0.6f);
        });
    }

    [Test]
    public void TheFullPullOpensOnTheSameClock()
    {
        var jp = StratOf(typeof(FruFullPullScenario));
        var pull = new FruFullPullScenario();
        Assert.That(pull.AiStrats[jp].Group, Is.EqualTo("JP"));
        var opened = new Dictionary<PartyRole, Vector2>();
        ScenarioRun.Execute(typeof(FruFullPullScenario), jp, 1, new ScenarioRunOptions
        {
            StopAt = 1f,
            WriteArtifactsOnFailure = false,
            Configure = c => c.PullCountdownSeconds = 16,
            Probe = p => { if (p.Crossed(0.4f)) opened = PerRole.All.ToDictionary(r => r, r => new Vector2(p.Member(r)!.Position.X, p.Member(r)!.Position.Z)); },
        });
        Assert.Multiple(() =>
        {
            Assert.That(opened[OffTank].Y, Is.GreaterThan(4f), "the off tank south");
            Assert.That(opened[ShieldHealer].X, Is.GreaterThan(4f), "H2 east");
        });
    }

    [Test]
    public void UtopianSkySendsTheMainTanksGroupFromNorthToSouthwest([Range(0, 3)] int line)
    {
        var spots = Spots<FruP1FatebreakerScenario, FruP1FatebreakerStateOverrides>(45f, 1, o => { o.SafeLine = line; o.UtopianStacks = true; });
        var end = line == 0 ? 0 : line + 4;
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
                Stands(spots, role, Octant(role is MainTank or RegenHealer or MeleeDpsA or PhysRangedDps ? end : end + 4, 13.5f));
        });
    }

    private static (PartyRole[] Bound, Dictionary<float, Dictionary<PartyRole, Vector2>> At) Turn(int seed, params float[] times)
    {
        PartyRole[] bound = [];
        var at = new Dictionary<float, Dictionary<PartyRole, Vector2>>();
        ScenarioRun.Execute(typeof(FruP1TurnOfTheHeavensScenario), StratOf(typeof(FruP1TurnOfTheHeavensScenario)), seed, new ScenarioRunOptions
        {
            StopAt = times.Max() + 0.1f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (p.Crossed(21f)) bound = Priority.Where(r => p.Member(r)!.HasStatus(StatusId.Prey)).ToArray();
                foreach (var time in times.Where(t => p.Crossed(t)))
                    at[time] = PerRole.All.ToDictionary(r => r, r => new Vector2(p.Member(r)!.Position.X, p.Member(r)!.Position.Z));
            },
        });
        Assert.That(bound, Has.Length.EqualTo(2));
        return (bound, at);
    }

    [Test]
    public void TanksAndHealersStackNorthAndThePriorityEvensOutTheTethers([Range(1, 40)] int seed)
    {
        var (bound, at) = Turn(seed, 24f, 33f);
        var north = new HashSet<PartyRole> { MainTank, OffTank, RegenHealer, ShieldHealer };
        if (bound.All(r => r.IsDps()))
        {
            north.Remove(MainTank);
            north.Add(bound[0]);
        }
        else if (!bound.Any(r => r.IsDps()))
        {
            north.Remove(bound[1]);
            north.Add(MeleeDpsA);
        }
        Assert.Multiple(() =>
        {
            foreach (var (time, spots) in at)
                Assert.That(spots.Where(s => s.Value.Y < 0).Select(s => s.Key), Is.EquivalentTo(north), $"at {time}, {bound[0]} and {bound[1]} tethered");
        });
    }

    // R2 went north for the lines and came back for the stacks.
    [Test]
    public void R2StaysSouthFromTheLinesToTheStacksUnlessTethered([Range(1, 40)] int seed)
    {
        var (bound, at) = Turn(seed, 19.2f, 20.8f, 24f, 28f, 33f);
        if (bound.Contains(CasterDps)) Assert.Ignore("tethered");
        Assert.That(at.Values.Select(spots => spots[CasterDps].Y), Is.All.GreaterThan(4f));
    }

    [Test]
    public void EveryPairOfTethersClears([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level)
    {
        var scenario = typeof(FruP1TurnOfTheHeavensScenario);
        var left = Priority.SelectMany((a, i) => Priority.Skip(i + 1).Select(b => (a, b))).ToHashSet();
        for (var seed = 1; left.Count > 0; seed++)
        {
            Assert.That(seed, Is.LessThan(400), "some pair never came up");
            PartyRole[] bound = [];
            var run = ScenarioRun.Execute(scenario, StratOf(scenario), seed, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false,
                Configure = c => c.BotMovement = level,
                Probe = p => { if (p.Crossed(21f)) bound = Priority.Where(r => p.Member(r)!.HasStatus(StatusId.Prey)).ToArray(); },
            });
            Assert.That(run.Passed, run.ToString);
            left.Remove((bound[0], bound[1]));
        }
    }

    [Test]
    public void FallOfFaithLinesUpHealersTanksDpsFromTheWest()
    {
        var spots = Spots<FruP1FallOfFaithScenario, FruP1FatebreakerStateOverrides>(12.5f, 1, _ => { });
        Assert.Multiple(() =>
        {
            Assert.That(spots.OrderBy(s => s.Value.X).Select(s => s.Key), Is.EqualTo(Priority));
            Assert.That(spots.Values.Select(v => v.Y), Is.All.GreaterThan(3f), "south of him");
        });
    }

    [Test]
    public void TheTwoFreeInTheWestBaitWestAndLightningGoesNorthToSouth([Range(1, 10)] int seed)
    {
        var tethered = new HashSet<PartyRole>();
        var spots = new Dictionary<PartyRole, Vector2>();
        ScenarioRun.Execute(typeof(FruP1FallOfFaithScenario), StratOf(typeof(FruP1FallOfFaithScenario)), seed, new ScenarioRunOptions
        {
            StopAt = 25.6f,
            Overrides = o =>
            {
                var overrides = (FruP1FatebreakerStateOverrides)o;
                overrides.FaithFire1 = overrides.FaithFire2 = overrides.FaithFire3 = overrides.FaithFire4 = false;
            },
            Probe = p =>
            {
                foreach (var tether in p.World.Children.OfType<SimTether>())
                    tethered.UnionWith(PerRole.All.Where(r => p.Member(r) == tether.A || p.Member(r) == tether.B));
                if (p.Crossed(25.4f)) spots = PerRole.All.ToDictionary(r => r, r => new Vector2(p.Member(r)!.Position.X, p.Member(r)!.Position.Z));
            },
        });
        var free = Priority.Where(r => !tethered.Contains(r)).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(free, Has.Length.EqualTo(4));
            Assert.That(free.Take(2).Select(r => spots[r].X), Is.All.LessThan(-4f));
            Assert.That(free.Skip(2).Select(r => spots[r].X), Is.All.GreaterThan(4f));
            Assert.That(spots[free[0]].Y, Is.LessThan(spots[free[1]].Y));
            Assert.That(spots[free[2]].Y, Is.LessThan(spots[free[3]].Y));
        });
    }

    // H1 north, H2 in the middle, D4 south; D1 D2 D3 fill up from the north.
    [TestCase(9, MeleeDpsA, -1)]
    [TestCase(9, MeleeDpsB, 0)]
    [TestCase(9, PhysRangedDps, 1)]
    [TestCase(0, MeleeDpsA, 1)]
    [TestCase(2, PhysRangedDps, -1)]
    [TestCase(3, MeleeDpsA, 0)]
    [TestCase(3, RegenHealer, -1)]
    [TestCase(3, ShieldHealer, 0)]
    [TestCase(3, CasterDps, 1)]
    public void TowersFillFromTheNorth(int pattern, PartyRole role, int south)
    {
        var spots = Spots<FruP1TowersScenario, FruP1FatebreakerStateOverrides>(23.5f, 1, o => o.SoakPattern = pattern);
        Assert.That(MathF.Sign(MathF.Round(spots[role].Y / 5f)), Is.EqualTo(south), $"{role} is at {spots[role]}");
    }

    // The blue mirror west, the reds southwest and southeast: the guide's own picture.
    [Test]
    public void MirrorMirrorMatchesTheGuide([Values] bool pairs)
    {
        var spots = BotSpots.At<FruP2MirrorMirrorScenario>(1, [20.4f, 30.9f, 37.8f], StratOf(typeof(FruP2MirrorMirrorScenario)), o =>
        {
            var mirrors = (FruP2MirrorMirrorStateOverrides)o;
            (mirrors.BlueOctant, mirrors.RedPattern, mirrors.Pairs) = (6, 3, pairs);
        });
        var (blue, red, banish) = (spots[20.4f], spots[30.9f], spots[37.8f]);
        PartyRole[] melee = [MainTank, OffTank, MeleeDpsA, MeleeDpsB];
        Assert.Multiple(() =>
        {
            Assert.That(PerRole.All.Except(melee).OrderBy(r => blue[r].Y), Is.EqualTo(new[] { RegenHealer, PhysRangedDps, CasterDps, ShieldHealer }), "north to south");
            Assert.That(melee.OrderBy(r => blue[r].Y), Is.EqualTo(new[] { MainTank, MeleeDpsA, MeleeDpsB, OffTank }), "north to south");
            Assert.That(melee.Select(r => red[r].X), Is.All.GreaterThan(5f), "melee at the southeast mirror");
            Assert.That(PerRole.All.Except(melee).Select(r => red[r].X), Is.All.LessThan(-5f), "ranged at the southwest one");
            (PartyRole, PartyRole)[] partners = [(MainTank, MeleeDpsA), (OffTank, MeleeDpsB), (RegenHealer, PhysRangedDps), (ShieldHealer, CasterDps)];
            foreach (var (a, b) in partners)
                Assert.That(Vector2.Distance(banish[a], banish[b]), pairs ? Is.LessThan(2f) : Is.GreaterThan(5f), $"{a} and {b}");
            Assert.That(banish[RegenHealer].Y, Is.LessThan(banish[ShieldHealer].Y));
            Assert.That(banish[MainTank].Y, Is.LessThan(banish[OffTank].Y));
        });
    }

    [Test]
    public void TheIntermissionPutsEveryoneOnTheirOwnCrystal()
    {
        var spots = BotSpots.At<FruP2IntermissionScenario>(1, [45f], StratOf(typeof(FruP2IntermissionScenario)))[45f];
        PartyRole[] clockwise = [MainTank, ShieldHealer, MeleeDpsB, CasterDps, OffTank, RegenHealer, MeleeDpsA, PhysRangedDps];
        Assert.Multiple(() =>
        {
            for (var octant = 0; octant < 8; octant++) Stands(spots, clockwise[octant], Octant(octant, spots[clockwise[octant]].Length()), 4.5f);
        });
    }

    [Test]
    public void TheTanksShareBlackHalo()
    {
        var spots = BotSpots.At<FruP3FullScenario>(1, [86.5f], StratOf(typeof(FruP3FullScenario)))[86.5f];
        Assert.That(Vector2.Distance(spots[MainTank], spots[OffTank]), Is.LessThan(2f));
    }

    [Test]
    public void AkhMornIsOneTankAloneAndSevenTogether([Values(typeof(FruP4DarklitDragonsongScenario), typeof(FruP4CrystallizeTimeScenario))] Type scenario)
    {
        var (at, solo) = scenario == typeof(FruP4DarklitDragonsongScenario) ? (58f, MainTank) : (68.8f, OffTank);
        var spots = new Dictionary<PartyRole, Vector3>();
        ScenarioRun.Execute(scenario, StratOf(scenario), 1, new ScenarioRunOptions
        {
            StopAt = at + 0.5f,
            Probe = p => { if (p.Crossed(at)) spots = PerRole.All.ToDictionary(r => r, r => p.Member(r)!.Position); },
        });
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All.Where(r => r != solo)) Assert.That(spots[role].Length(), Is.LessThan(1.5f), role.ToString());
            Assert.That(spots[solo].Length(), Is.GreaterThan(6f));
        });
    }

    [Test]
    public void AkhMornSettingStillPicksTheOtherWays([Values] bool sixTwo, [Range(1, 5)] int seed)
        => Clears(typeof(FruP4FullScenario), seed, BotMovement.Perfect, o => ((FruP4StateOverrides)o).SixTwoAkhMorn = sixTwo);

    [Test]
    public void TheMainTankWaitsForAkhRhaiOnTheOtherMarker()
    {
        var spots = BotSpots.At<FruP4DarklitDragonsongScenario>(1, [6.6f], StratOf(typeof(FruP4DarklitDragonsongScenario)))[6.6f];
        Assert.Multiple(() =>
        {
            Assert.That(spots[MainTank].X, Is.LessThan(-5f));
            Assert.That(PerRole.All.Where(r => r != MainTank).Select(r => spots[r].X), Is.All.GreaterThan(5f));
        });
    }
}
