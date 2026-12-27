using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2MirrorMirror;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

public class FruLpduStratTests
{
    private const string Eu = "EU";
    private static readonly PartyRole[] GroupOne = [MainTank, RegenHealer, MeleeDpsA, PhysRangedDps];

    private static IEnumerable<Type> Scenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is FruZone).Select(s => s.GetType());

    private static int StratOf(Type scenario)
    {
        var strats = ((IScenario)Activator.CreateInstance(scenario)!).AiStrats;
        return Enumerable.Range(0, strats.Count).Single(i => strats[i].Name == Eu);
    }

    private static Dictionary<PartyRole, Vector2> Spots<TScenario, TOverrides>(float at, int seed, Action<TOverrides> overrides) where TScenario : IScenario
        => BotSpots.At<TScenario>(seed, [at], StratOf(typeof(TScenario)), o => overrides((TOverrides)o))[at];

    private static Vector2 Octant(float octant, float radius)
        => new(MathF.Sin(octant * MathF.PI / 4) * radius, -MathF.Cos(octant * MathF.PI / 4) * radius);

    private static void Stands(Dictionary<PartyRole, Vector2> spots, PartyRole role, Vector2 at, float within = 1f)
        => Assert.That(Vector2.Distance(spots[role], at), Is.LessThan(within), $"{role} is at {spots[role]}, not {at}");

    [TestCaseSource(nameof(Scenarios))]
    public void EveryScenarioHasEuAndStillStartsOnNa(Type scenario)
    {
        var strats = ((IScenario)Activator.CreateInstance(scenario)!).AiStrats;
        Assert.Multiple(() =>
        {
            Assert.That(strats[0].Group, Is.EqualTo("NA"));
            Assert.That(strats[StratOf(scenario)].Group, Is.EqualTo(Eu));
            Assert.That(strats.First(s => s.Group == Eu).Name, Is.EqualTo(Eu), "what a full pull takes");
            Assert.That(strats.Where(s => s.Name.Contains("LPDU")), Is.Empty);
        });
    }

    [Test]
    public void EuClearsFromEverySeat([ValueSource(nameof(Scenarios))] Type scenario, [Values] PartyRole player)
    {
        var run = ScenarioRun.Execute(scenario, StratOf(scenario), 5200 + (int)player, new ScenarioRunOptions { PlayerRole = player });
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void UtopianSkySpreadsWithTheHealersCloseAndTheTanksAtTheEnds([Range(0, 3)] int line)
    {
        var spots = Spots<FruP1FatebreakerScenario, FruP1FatebreakerStateOverrides>(45f, 1, o => { o.SafeLine = line; o.UtopianStacks = false; });
        var groupOneEnd = line == 0 ? 0 : line + 4;
        Assert.Multiple(() =>
        {
            Stands(spots, RegenHealer, Octant(groupOneEnd, 13f));
            Stands(spots, MainTank, Octant(groupOneEnd, 19.4f));
            Stands(spots, ShieldHealer, Octant(groupOneEnd + 4, 13f));
            Stands(spots, OffTank, Octant(groupOneEnd + 4, 19.4f));
        });
    }

    [Test]
    public void FallOfFaithLinesUpFromNorthToSouth()
    {
        var spots = Spots<FruP1FallOfFaithScenario, FruP1FatebreakerStateOverrides>(12.5f, 1, _ => { });
        Assert.That(spots.OrderBy(s => s.Value.Y).Select(s => s.Key),
            Is.EqualTo(new[] { RegenHealer, ShieldHealer, MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps }));
    }

    // Home towers: H1 with M1, R2 with R1, H2 with M2. A lone one's flex goes to the biggest.
    [TestCase(9, MeleeDpsA, -1)]
    [TestCase(9, PhysRangedDps, 0)]
    [TestCase(9, MeleeDpsB, 1)]
    [TestCase(0, MeleeDpsA, 1)]
    [TestCase(0, PhysRangedDps, 1)]
    [TestCase(3, MeleeDpsA, 1)]
    [TestCase(6, MeleeDpsB, 0)]
    public void TowersAreFilledFromTheHomeSpots(int pattern, PartyRole role, int south)
    {
        var spots = Spots<FruP1TowersScenario, FruP1FatebreakerStateOverrides>(23.5f, 1, o => o.SoakPattern = pattern);
        Assert.That(MathF.Sign(MathF.Round(spots[role].Y / 5f)), Is.EqualTo(south), $"{role} is at {spots[role]}");
    }

    [Test]
    public void TurnOfTheHeavensKeepsTheGroupsUnlessBothTethersAreInOne([Range(1, 8)] int seed)
    {
        FruP1FatebreakerStateOverrides overrides = new();
        var spots = Spots<FruP1TurnOfTheHeavensScenario, FruP1FatebreakerStateOverrides>(24f, seed, o => overrides = o);
        var north = spots.Where(s => s.Value.Y < 0).Select(s => s.Key).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(north, Has.Length.EqualTo(4));
            var swapped = north.Except(GroupOne).ToArray();
            Assert.That(swapped.Length, Is.LessThanOrEqualTo(1));
            Assert.That(swapped.Length == 0 || swapped.Append(GroupOne.Except(north).Single()).Any(r => r.IsTank()), Is.True, "a tank fills in");
        });
    }

    [Test]
    public void DiamondDustKeepsEachRoleOnItsClockSpotOrTheOneBeside([Range(0, 3)] int icicle, [Values] bool supports)
    {
        var spots = Spots<FruP2DiamondDustScenario, FruP2DiamondDustStateOverrides>(20.6f, 1, o => { o.FirstIcicle = icicle; o.SupportsMarked = supports; o.Axe = true; });
        int[] clocks = [0, 2, 6, 4, 5, 3, 7, 1];
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
            {
                var marked = role.IsDps() != supports;
                var own = clocks[(int)role];
                var stays = (own + icicle) % 2 == (marked ? 1 : 0);
                Stands(spots, role, Octant(stays ? own : role.IsDps() ? own + 1 : own + 7, marked ? 19f : 17f), 1.2f);
            }
        });
    }

    [Test]
    public void DiamondDustSendsGroupOneToTheRedAndPurpleMarkers([Range(0, 3)] int icicle)
    {
        var spots = Spots<FruP2DiamondDustScenario, FruP2DiamondDustStateOverrides>(31.4f, 1, o => o.FirstIcicle = icicle);
        var one = icicle == 0 ? 0 : icicle + 4;
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All) Stands(spots, role, Octant(GroupOne.Contains(role) ? one : one + 4, 18f), 1.5f);
        });
    }

    // The blue mirror south, the reds northeast and southeast: the guide's own picture.
    [Test]
    public void MirrorMirrorMatchesTheGuide([Values] bool pairs)
    {
        var spots = BotSpots.At<FruP2MirrorMirrorScenario>(1, [20.4f, 37.8f], StratOf(typeof(FruP2MirrorMirrorScenario)), o =>
        {
            var mirrors = (FruP2MirrorMirrorStateOverrides)o;
            mirrors.BlueOctant = 4;
            mirrors.RedPattern = 3;
            mirrors.Pairs = pairs;
        });
        var blue = spots[20.4f];
        var banish = spots[37.8f];
        Assert.Multiple(() =>
        {
            Assert.That(new[] { PhysRangedDps, RegenHealer, ShieldHealer, CasterDps }.OrderBy(r => blue[r].X),
                Is.EqualTo(new[] { PhysRangedDps, RegenHealer, ShieldHealer, CasterDps }), "at the blue mirror, west to east");
            (PartyRole, PartyRole)[] partners = [(MainTank, MeleeDpsB), (OffTank, MeleeDpsA), (RegenHealer, PhysRangedDps), (ShieldHealer, CasterDps)];
            foreach (var (a, b) in partners)
                Assert.That(Vector2.Distance(banish[a], banish[b]), pairs ? Is.LessThan(2f) : Is.GreaterThan(5f), $"{a} and {b}");
        });
    }

    [TestCase(MainTank, OffTank, MainTank)]
    [TestCase(RegenHealer, OffTank, RegenHealer)]
    [TestCase(PhysRangedDps, MeleeDpsB, PhysRangedDps)]
    [TestCase(CasterDps, MeleeDpsA, CasterDps)]
    [TestCase(OffTank, PhysRangedDps, OffTank)]
    public void LightRampantBaiterFromTheNorth(PartyRole a, PartyRole b, PartyRole north)
    {
        var spots = BotSpots.At<FruP2LightRampantScenario>(1, [15.6f, 23.9f], StratOf(typeof(FruP2LightRampantScenario)), o => BaitedBy((FruP2LightRampantStateOverrides)o, a, b));
        var south = north == a ? b : a;
        Assert.Multiple(() =>
        {
            Assert.That(spots[15.6f][north].Y, Is.LessThan(-6f));
            Assert.That(spots[15.6f][south].Y, Is.GreaterThan(6f));
            Assert.That(spots[23.9f][north].Y, Is.GreaterThan(spots[23.9f][south].Y), "each has gone round to the other side's party");
        });
    }

    // Both tanks bait, so R1 fills the northwest: the guide's own picture.
    [Test]
    public void LightRampantTowersMatchTheGuide()
    {
        var spots = Spots<FruP2LightRampantScenario, FruP2LightRampantStateOverrides>(18.5f, 1, o => BaitedBy(o, MainTank, OffTank));
        Vector2 At(float x, float z) => Vector2.Normalize(new(x, z)) * 18.5f;
        Assert.Multiple(() =>
        {
            Stands(spots, ShieldHealer, At(-13.9f, -8f));
            Stands(spots, MeleeDpsA, At(0, -16f));
            Stands(spots, PhysRangedDps, At(13.9f, -8f));
            Stands(spots, MeleeDpsB, At(13.9f, 8f));
            Stands(spots, RegenHealer, At(0, 16f));
            Stands(spots, CasterDps, At(-13.9f, 8f));
        });
    }

    private static void BaitedBy(FruP2LightRampantStateOverrides overrides, params PartyRole[] baiters)
    {
        foreach (var role in PerRole.All) overrides.Duty.Set(role, baiters.Contains(role) ? LightRampantDuty.Bait : LightRampantDuty.Tether);
    }

    // Short DPS: R1 M1 M2 R2 from the west. Long supports: H1 MT OT H2.
    [TestCase(PhysRangedDps, CasterDps, RegenHealer, MainTank)]
    [TestCase(MeleeDpsB, CasterDps, OffTank, ShieldHealer)]
    [TestCase(PhysRangedDps, MeleeDpsA, MainTank, ShieldHealer)]
    public void RelativityPriorities(PartyRole westDps, PartyRole eastDps, PartyRole westSupport, PartyRole eastSupport)
    {
        var otherDps = PerRole.All.Where(r => r.IsDps() && r != westDps && r != eastDps).ToArray();
        var otherSupports = PerRole.All.Where(r => !r.IsDps() && r != westSupport && r != eastSupport).ToArray();
        var fires = BotSpots.At<FruP3UltimateRelativityScenario>(1, [22.7f, 42.7f], StratOf(typeof(FruP3UltimateRelativityScenario)), o =>
        {
            var overrides = (FruP3UltimateRelativityStateOverrides)o;
            overrides.North = 0;
            overrides.Debuffs = new Dictionary<PartyRole, RelativityDebuff>
            {
                [westDps] = RelativityDebuff.ShortDps, [eastDps] = RelativityDebuff.ShortDps,
                [otherDps[0]] = RelativityDebuff.MediumDps, [otherDps[1]] = RelativityDebuff.LongDps,
                [westSupport] = RelativityDebuff.LongSupport, [eastSupport] = RelativityDebuff.LongSupport,
                [otherSupports[0]] = RelativityDebuff.ShortSupport, [otherSupports[1]] = RelativityDebuff.MediumSupport,
            };
        });
        Assert.Multiple(() =>
        {
            var toSouth = Vector2.Normalize(fires[22.7f][westDps] + fires[22.7f][eastDps]);
            Assert.That(WestFacingNorth(fires[22.7f][westDps], toSouth), Is.True, "short DPS");
            Assert.That(WestFacingNorth(fires[42.7f][westSupport], toSouth), Is.True, "long supports");
            Assert.That(WestFacingNorth(fires[42.7f][eastSupport], toSouth), Is.False, "long supports");
        });
    }

    private static bool WestFacingNorth(Vector2 spot, Vector2 south) => spot.X * south.Y - spot.Y * south.X < 0;

    [Test]
    public void ApocalypseBoxesStandNorthwestAndSoutheast()
    {
        var spots = Spots<FruP3ApocalypseScenario, FruP3ApocalypseStateOverrides>(12.3f, 1, _ => { });
        Assert.Multiple(() =>
        {
            Stands(spots, MainTank, new(-3.5f, -7.1f));
            Stands(spots, OffTank, new(-7.1f, -3.5f));
            Stands(spots, RegenHealer, new(-7.1f, -10.6f));
            Stands(spots, ShieldHealer, new(-10.6f, -7.1f));
            Stands(spots, MeleeDpsA, new(3.5f, 7.1f));
            Stands(spots, MeleeDpsB, new(7.1f, 3.5f));
        });
    }

    // MT and OT share a duration, and so do M1 and R2: the first of each pair trades places.
    [Test]
    public void ApocalypseSwapsTheHigherPriorityOfTwoWithTheSameWater()
    {
        var spots = Spots<FruP3ApocalypseScenario, FruP3ApocalypseStateOverrides>(20.1f, 1, o => o.WaterDurations = [2, 2, 3, 1, 0, 1, 3, 0]);
        Assert.Multiple(() =>
        {
            Stands(spots, MainTank, new(3.5f, 7.1f));
            Stands(spots, MeleeDpsA, new(-3.5f, -7.1f));
        });
    }

    // Lights from A and C counterclockwise: supports to 4, DPS to 2, as the guide spells out.
    [Test]
    public void ApocalypseSafeSpotsGoByTheMarkerColors()
    {
        var spots = Spots<FruP3ApocalypseScenario, FruP3ApocalypseStateOverrides>(33.2f, 1, o =>
        {
            o.Rotation = 0;
            o.Clockwise = false;
            o.WaterDurations = [0, 1, 2, 3, 0, 1, 2, 3];
        });
        Assert.Multiple(() =>
        {
            foreach (var role in new[] { RegenHealer, ShieldHealer }) Stands(spots, role, Octant(5, 18.5f), 5f);
            foreach (var role in new[] { PhysRangedDps, CasterDps }) Stands(spots, role, Octant(1, 18.5f), 5f);
        });
    }

    [Test]
    public void TheMainTankBaitsDarkestDanceOnTheFarFreeSpoke([Range(0, 3)] int rotation, [Values] bool clockwise)
    {
        var spots = Spots<FruP3ApocalypseScenario, FruP3ApocalypseStateOverrides>(43.9f, 1, o => { o.Rotation = rotation; o.Clockwise = clockwise; });
        Assert.Multiple(() =>
        {
            Assert.That(spots[MainTank].Length(), Is.GreaterThan(14f));
            Assert.That(spots.Where(s => s.Key != MainTank).Select(s => Vector2.Distance(s.Value, spots[MainTank])), Is.All.GreaterThan(9f), "clear of the party");
            Assert.That(spots.Where(s => s.Key != MainTank).Select(s => s.Value.Length()), Is.All.LessThan(5f));
            var spoke = MathF.Atan2(spots[MainTank].X, -spots[MainTank].Y) / (MathF.PI / 4);
            Assert.That(MathF.Abs(MathF.IEEERemainder(spoke - rotation - 2, 4)), Is.LessThan(0.25f), "90 degrees from the first lights");
        });
    }

    [Test]
    public void TheTanksShareBlackHaloNorth()
    {
        var spots = BotSpots.At<FruP3FullScenario>(1, [86.5f], StratOf(typeof(FruP3FullScenario)))[86.5f];
        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(spots[MainTank], spots[OffTank]), Is.LessThan(2f));
            Assert.That(spots[OffTank].Y, Is.LessThan(-5f));
            Assert.That(spots.Where(s => !s.Key.IsTank()).Select(s => s.Value.Y), Is.All.GreaterThan(0f));
        });
    }

    [Test]
    public void DarklitPutsTheChainedHealerNorthAndTheFreeSupportsWest([Range(0, 2)] int shape, [Values(MainTank, OffTank)] PartyRole tank, [Values(RegenHealer, ShieldHealer)] PartyRole healer)
    {
        var freeTank = tank == MainTank ? OffTank : MainTank;
        var freeHealer = healer == RegenHealer ? ShieldHealer : RegenHealer;
        var spots = Spots<FruP4DarklitDragonsongScenario, FruP4DarklitDragonsongStateOverrides>(32.1f, 1, o =>
        {
            o.Shape = shape;
            o.ChainedTank = tank;
            o.ChainedHealer = healer;
            o.DpsOrder = [MeleeDpsA, CasterDps, MeleeDpsB, PhysRangedDps];
        });
        Assert.Multiple(() =>
        {
            Assert.That(spots[healer].Y, Is.LessThan(-6f), "chained healer north");
            foreach (var role in new[] { freeTank, freeHealer }) Assert.That(spots[role].X, Is.LessThan(-4f), $"{role} west");
            foreach (var role in new[] { MeleeDpsB, PhysRangedDps }) Assert.That(spots[role].X, Is.GreaterThan(4f), $"{role} east");
        });
    }

    [Test]
    public void AkhMornsAreTakenAsLightParties([Values(typeof(FruP4DarklitDragonsongScenario), typeof(FruP4CrystallizeTimeScenario))] Type scenario)
    {
        var at = scenario == typeof(FruP4DarklitDragonsongScenario) ? 58f : 69.2f;
        var west = new List<PartyRole>();
        var run = ScenarioRun.Execute(scenario, StratOf(scenario), 1, new ScenarioRunOptions
        {
            Probe = p => { if (p.Crossed(at)) west = PerRole.All.Where(r => p.Member(r)!.Position.X < -3f).ToList(); },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(west, Is.EquivalentTo(GroupOne));
        });
    }

    [Test]
    public void AkhMornSettingStillPicksTheOtherWays([Values] bool sixTwo, [Range(1, 5)] int seed)
    {
        var run = ScenarioRun.Execute(typeof(FruP4FullScenario), StratOf(typeof(FruP4FullScenario)), seed, new ScenarioRunOptions
        {
            Overrides = o => ((FruP4StateOverrides)o).SixTwoAkhMorn = sixTwo,
        });
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void TanksSpreadToTheWallForSpiritTakerAfterTheRewind([Values] CrystallizeCorner corner)
    {
        var spots = Spots<FruP4CrystallizeTimeScenario, FruP4CrystallizeTimeStateOverrides>(48.2f, 1, o => o.Corner = corner);
        Assert.Multiple(() =>
        {
            Assert.That(Math.Min(spots[MainTank].Length(), spots[OffTank].Length()), Is.GreaterThan(17f));
            Assert.That(spots.Where(s => s.Key.IsDps()).Select(s => s.Value.Length()), Is.All.LessThan(9f));
        });
    }

    [Test]
    public void ParadiseRegainedMatchesTheGuide([Values] bool darkFirst)
    {
        var spots = BotSpots.At<FruP5ParadiseRegainedScenario>(1, [15.6f, 19.1f], StratOf(typeof(FruP5ParadiseRegainedScenario)), o =>
        {
            var overrides = (FruP5ParadiseRegainedStateOverrides)o;
            overrides.Rotation = 0;
            overrides.DarkFirst = darkFirst;
        });
        var side = darkFirst ? -1f : 1f;
        Assert.Multiple(() =>
        {
            Stands(spots[15.6f], MainTank, new(side * 6.1f, -3.5f));
            Stands(spots[15.6f], OffTank, darkFirst ? new(0, 1.5f) : new(8f, 8f));
            Stands(spots[15.6f], MeleeDpsA, darkFirst ? new(3.8f, 6.2f) : new(-0.4f, 2.6f));
            Stands(spots[19.1f], MainTank, new(0, darkFirst ? -10.5f : -1.5f));
            Stands(spots[19.1f], OffTank, new(side * 6.1f, 3.5f));
            Stands(spots[19.1f], RegenHealer, new(-1f, darkFirst ? -3.5f : -7.8f));
            Stands(spots[19.1f], MeleeDpsA, new(-4.7f, -5.2f));
            Stands(spots[19.1f], CasterDps, new(5.7f, -5.2f));
        });
    }
}
