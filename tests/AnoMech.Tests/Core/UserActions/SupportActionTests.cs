using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// What every defensive, healing and utility button gives, to whom and for how long, on one party that stands still. The
// expected ids, receivers and seconds are those of level 100 pulls; a row from the sheets alone says so.
public class SupportActionTests
{
    private const float Frame = ScenarioRun.FrameSeconds;
    private static readonly DamageType Magic = new(5, 7);
    private static readonly DamageType Physical = new(1, 7);

    public enum To { Self, Target, Party, Others, Enemy }

    private FakeGame fake = null!;
    private Game game = null!;
    private readonly AuraHandler auras = new();
    private readonly HeldActionHandler held = new();

    private SimPlayer Player => game.World.Party.Player!;
    private SimCharacter Member(PartyRole role) => game.World.Party.Get(role)!;
    private SimCharacter Caster => Member(PartyRole.ShieldHealer);
    private SimCharacter Ally => Member(PartyRole.MainTank);
    private List<SimCharacter> Party => game.World.Party.ActiveMembers().ToList();
    private SimEnemy Boss => game.World.Children.OfType<SimEnemy>().First(e => e.IsActive);

    [OneTimeSetUp]
    public void Start()
    {
        fake = FakeGame.Install();
        DebugBotControl.Enabled = false;
        fake.UserActions.Enabled = true;
        fake.BattleCharas.Player.ClassJob = 19;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = PingSetting.Off });
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.GodMode = true;
        var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == typeof(FruP1FatebreakerScenario));
        game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, null, 0, 1));
        for (var i = 0; i < 400 && !game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive); i++) fake.Frame(Frame, game.Tick);
    }

    [OneTimeTearDown]
    public void Stop() => game.Dispose();

    // The run itself stands still: only the statuses and what the buttons left running go on.
    [SetUp]
    public void Clear()
    {
        auras.OnScenarioStart();
        held.OnScenarioStart();
        fake.PlayerInput.ActionLocation = null;
        fake.PlayerInput.MovementInputActive = false;
        foreach (var who in Party.Append(Boss))
        {
            foreach (var status in who.ActiveStatuses) status.Despawn();
            who.SetPosition(Vector3.Zero);
        }
        Wait(Frame);
    }

    private void Wait(float seconds)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame)
        {
            foreach (var who in Party.Append(Boss)) who.Tick(Frame);
            auras.OnTick(Frame);
            held.OnTick(Frame);
        }
    }

    private void Press(uint action, SimCharacter? target = null, SimCharacter? caster = null)
        => JobActions.ApplyEffects(caster ?? Caster, action, (ulong)(target ?? caster ?? Caster).GameObjectId, new Random(1));

    // The player's press as JobActionHandler takes it, without the gauges, which need the client.
    private void PlayerPress(uint action, SimCharacter? target = null)
    {
        var spent = JobActions.ClearStatuses(Player, action);
        Press(action, target, Player);
        JobActions.ApplySpent(Player, spent.Where(id => id != 742).ToList(), action, 0, new Random(1));
        held.OnAction(ActionType.Action, action);
    }

    private void Hit(SimCharacter who, uint action = 40000)
        => StatusReactions.Hit(who, who.ActiveStatuses, action);

    [TestCase(36986u, 36987u, (ushort)3871, (ushort)3872, TestName = "High Thunder II takes High Thunder's place")]
    [TestCase(24314u, 37032u, (ushort)2616, (ushort)3897, TestName = "Eukrasian Dyskrasia takes Eukrasian Dosis III's place")]
    public void TheNewerDotReplacesTheOlder(uint first, uint second, ushort older, ushort newer)
    {
        Press(first, Boss);
        Press(second, Boss);
        Assert.That(Left(Boss, older), Is.LessThan(0f));
        Assert.That(Left(Boss, newer), Is.GreaterThan(20f));
    }

    [Test]
    public void IronJawsRefreshesOnlyWhatIsThere()
    {
        Press(7406, Boss);
        Wait(10f);
        Press(3560, Boss);
        Assert.That(Left(Boss, 1200), Is.EqualTo(45f).Within(0.5f));
        Assert.That(Left(Boss, 1201), Is.LessThan(0f));
    }

    private static float Left(SimCharacter who, ushort status) => who.FindStatus(status)?.RemainingTime ?? -1f;

    private static object[] Row(string name, uint action, To to, params (ushort Status, float Seconds)[] gives) => [name, action, to, gives];

    private static readonly object[][] Buttons =
    [
        // Tanks
        Row("Rampart", 7531, To.Self, (1191, 20f)), Row("Reprisal", 7535, To.Enemy, (1193, 15f)),
        Row("Hallowed Ground", 30, To.Self, (82, 10f)), Row("Guardian", 36920, To.Self, (3829, 15f), (3830, 15f)), Row("Bulwark", 22, To.Self, (77, 10f)),
        Row("Holy Sheltron", 25746, To.Self, (2674, 8f), (2675, 4f), (2676, 12f)), Row("Divine Veil", 3540, To.Party, (1362, 30f)),
        Row("Intervention", 7382, To.Target, (1174, 8f), (2675, 4f), (2676, 12f)),
        Row("Holmgang", 43, To.Self, (409, 10f)), Row("Damnation", 36923, To.Self, (3832, 15f)), Row("Thrill of Battle", 40, To.Self, (87, 10f)),
        Row("Bloodwhetting", 25751, To.Self, (2678, 8f), (2679, 4f), (2680, 20f)), Row("Nascent Flash", 16464, To.Target, (1858, 8f), (2679, 4f), (2680, 20f)),
        Row("Shake It Off", 7388, To.Party, (1457, 30f), (2108, 15f)), Row("Equilibrium", 3552, To.Self, (2681, 15f)),
        Row("Living Dead", 3638, To.Self, (810, 10f)), Row("Shadowed Vigil", 36927, To.Self, (3835, 15f), (3902, 20f)), Row("Dark Mind", 3634, To.Self, (746, 10f)),
        Row("Oblation", 25754, To.Target, (2682, 10f)), Row("The Blackest Night", 7393, To.Target, (1178, 7f)), Row("Dark Missionary", 16471, To.Party, (1894, 15f)),
        Row("Superbolide", 16152, To.Self, (1836, 10f)), Row("Great Nebula", 36935, To.Self, (3838, 15f)), Row("Camouflage", 16140, To.Self, (1832, 20f)),
        Row("Heart of Corundum", 25758, To.Target, (2683, 8f), (2684, 4f), (2685, 20f)), Row("Heart of Light", 16160, To.Party, (1839, 15f)),
        Row("Aurora", 16151, To.Target, (1835, 18f)),
        Row("Salted Earth", 3639, To.Self, (749, 15f)), Row("Doton", 2270, To.Self, (501, 18f)), Row("Hell's Ingress", 24401, To.Self, (2595, 10f)),
        // Damage over time, which only Bard's showed on the boss (player ticket 275175)
        Row("Circle of Scorn", 23, To.Enemy, (248, 15f)), Row("Sonic Break", 16153, To.Enemy, (1837, 30f)), Row("Bow Shock", 16159, To.Enemy, (1838, 15f)),
        Row("Dia", 16532, To.Enemy, (1871, 30f)), Row("Biolysis", 16540, To.Enemy, (1895, 30f)), Row("Baneful Impaction", 37012, To.Enemy, (3883, 15f)),
        Row("Combust III", 16554, To.Enemy, (1881, 30f)), Row("Eukrasian Dosis III", 24314, To.Enemy, (2616, 30f)), Row("Eukrasian Dosis II", 24308, To.Enemy, (2615, 30f)),
        Row("Eukrasian Dyskrasia", 37032, To.Enemy, (3897, 30f)), Row("Higanbana", 7489, To.Enemy, (1228, 60f)), Row("Chaotic Spring", 25772, To.Enemy, (2719, 24f)),
        Row("Chaos Thrust", 88, To.Enemy, (118, 24f)), Row("Bioblaster", 16499, To.Enemy, (1866, 15f)), Row("High Thunder", 36986, To.Enemy, (3871, 30f)),
        Row("High Thunder II", 36987, To.Enemy, (3872, 24f)), Row("Thunder III", 153, To.Enemy, (163, 27f)), Row("Thunder IV", 7420, To.Enemy, (1210, 21f)),
        // White Mage
        Row("Plenary Indulgence", 7433, To.Party, (1219, 10f)), Row("Divine Benison", 7432, To.Target, (1218, 15f)), Row("Aquaveil", 25861, To.Target, (2708, 8f)),
        Row("Divine Caress", 37011, To.Party, (3903, 10f)), Row("Regen", 137, To.Target, (158, 18f)), Row("Medica III", 37010, To.Party, (3880, 15f)),
        Row("Temperance", 16536, To.Self, (1872, 20f), (3881, 30f)), Row("Asylum", 3569, To.Self, (1911, 24f)), Row("Liturgy of the Bell", 25862, To.Self, (2709, 20f)),
        Row("Thin Air", 7430, To.Self, (1217, 12f)), Row("Presence of Mind", 136, To.Self, (157, 15f), (3879, 30f)),
        // Scholar
        Row("Adloquium", 185, To.Target, (297, 30f)), Row("Concitation", 37013, To.Party, (297, 30f)), Row("Accession", 37016, To.Party, (297, 30f)),
        Row("Expedient", 25868, To.Party, (2711, 20f), (2712, 10f)), Row("Protraction", 25867, To.Target, (2710, 10f)), Row("Excogitation", 7434, To.Target, (1220, 45f)),
        Row("Emergency Tactics", 3586, To.Self, (792, 15f)), Row("Dissipation", 3587, To.Self, (791, 30f)), Row("Fey Illumination", 16538, To.Party, (317, 20f)),
        Row("Whispering Dawn", 16537, To.Party, (315, 21f)), Row("Consolation", 16546, To.Party, (1917, 30f)), Row("Sacred Soil", 188, To.Self, (1944, 15f)),
        Row("Seraphism", 37014, To.Self, (3884, 20f)), Row("Recitation", 16542, To.Self, (1896, 15f)), Row("Chain Stratagem", 7436, To.Enemy, (1221, 20f)),
        // Astrologian
        Row("Exaltation", 25873, To.Target, (2717, 8f)), Row("Sun Sign", 37031, To.Party, (3896, 15f)), Row("Collective Unconscious", 3613, To.Party, (849, 10f)),
        Row("Celestial Intersection", 16556, To.Target, (1889, 30f)), Row("Celestial Opposition", 16553, To.Party, (1879, 15f)), Row("Macrocosmos", 25874, To.Party, (2718, 15f)),
        Row("Horoscope", 16557, To.Party, (1890, 10f)), Row("Helios Conjunction", 37030, To.Party, (3894, 15f)), Row("Aspected Benefic", 3595, To.Target, (835, 15f)),
        Row("Neutral Sect", 16559, To.Self, (1892, 20f), (3895, 30f)), Row("Lightspeed", 3606, To.Self, (841, 15f)), Row("Earthly Star", 7439, To.Self, (1224, 10f)),
        Row("The Bole", 37027, To.Target, (3890, 15f)), Row("The Arrow", 37024, To.Target, (3888, 15f)), Row("The Spire", 37025, To.Target, (3892, 30f)),
        Row("The Ewer", 37028, To.Target, (3891, 15f)), Row("The Balance", 37023, To.Target, (3887, 15f)), Row("The Spear", 37026, To.Target, (3889, 15f)),
        Row("Divination", 16552, To.Party, (1878, 20f)),
        // Sage
        Row("Kerachole", 24298, To.Party, (2618, 15f), (2938, 15f)), Row("Taurochole", 24303, To.Target, (2619, 15f)), Row("Haima", 24305, To.Target, (2612, 15f), (2642, 15f)),
        Row("Panhaima", 24311, To.Party, (2613, 15f), (2643, 15f)), Row("Holos", 24310, To.Party, (3003, 20f), (3365, 30f)), Row("Krasis", 24317, To.Target, (2622, 10f)),
        Row("Physis II", 24302, To.Party, (2620, 15f), (2621, 15f)), Row("Eukrasian Diagnosis", 24291, To.Target, (2607, 30f)),
        Row("Eukrasian Prognosis II", 37034, To.Party, (2609, 30f)), Row("Soteria", 24294, To.Self, (2610, 15f)), Row("Zoe", 24300, To.Self, (2611, 30f)),
        Row("Philosophia", 37035, To.Party, (3899, 20f)),
        // Melee
        Row("Feint", 7549, To.Enemy, (1195, 15f)), Row("Bloodbath", 7542, To.Self, (84, 20f)), Row("True North", 7546, To.Self, (1250, 10f)),
        Row("Mantra", 65, To.Party, (102, 15f)), Row("Riddle of Earth", 7394, To.Self, (1179, 10f), (3841, 30f)), Row("Brotherhood", 7396, To.Party, (1185, 20f), (1182, 20f)),
        Row("Battle Litany", 3557, To.Party, (786, 20f)), Row("Shade Shift", 2241, To.Self, (488, 20f)), Row("Tengentsu", 36962, To.Self, (3853, 4f)),
        Row("Third Eye, by the sheets", 7498, To.Self, (1232, 4f)), Row("Arcane Crest", 24404, To.Self, (2597, 5f)), Row("Arcane Circle", 24405, To.Party, (2599, 20f), (2600, 5f)),
        // Physical ranged
        Row("Troubadour", 7405, To.Party, (1934, 15f)), Row("Nature's Minne", 7408, To.Party, (1202, 15f)), Row("Battle Voice", 118, To.Party, (141, 20f)),
        Row("Tactician", 16889, To.Party, (1951, 15f)), Row("Dismantle", 2887, To.Enemy, (860, 10f)), Row("Shield Samba", 16012, To.Party, (1826, 15f)),
        Row("Improvised Finish", 25789, To.Party, (2697, 30f)),
        // Casters
        Row("Addle", 7560, To.Enemy, (1203, 15f)), Row("Magick Barrier", 25857, To.Party, (2707, 10f)), Row("Embolden", 7520, To.Others, (1297, 20f)),
        Row("Manaward", 157, To.Self, (168, 20f)), Row("Radiant Aegis", 25799, To.Self, (2702, 30f)), Row("Rekindle", 25830, To.Target, (2704, 30f)),
        Row("Searing Light", 25801, To.Party, (2703, 20f)), Row("Tempera Coat", 34685, To.Self, (3686, 10f)), Row("Tempera Grassa", 34686, To.Party, (3687, 10f)),
        Row("Starry Muse", 34675, To.Party, (3685, 20f)), Row("Lucid Dreaming", 7562, To.Self, (1204, 21f)),
    ];

    [TestCaseSource(nameof(Buttons))]
    public void GivesItsStatusesToWhomItShould(string name, uint action, To to, (ushort Status, float Seconds)[] gives)
    {
        Press(action, to switch { To.Target => Ally, To.Enemy => Boss, _ => null });
        List<SimCharacter> expected = to switch
        {
            To.Self => [Caster],
            To.Target => [Ally],
            To.Party => Party,
            To.Others => Party.Where(m => m != Caster).ToList(),
            _ => [Boss],
        };
        Assert.Multiple(() =>
        {
            foreach (var (status, seconds) in gives)
            {
                Assert.That(Party.Append(Boss).Where(m => m.HasStatus(status)), Is.EquivalentTo(expected), $"{name}: who has {status}");
                Assert.That(Left(expected[0], status), Is.EqualTo(seconds).Within(0.01f), $"{name}: seconds of {status}");
            }
        });
    }

    // Goes by the game's own words for it, so a button added later can't be forgotten in Mitigation.cs.
    [Test]
    public void WhateverSaysItMitigatesDoes()
    {
        var says = new Regex("(damage taken (is|are|is further) reduced|taken are reduced|nullifying damage|preventing damage|damage dealt is reduced|magic damage are reduced|damage are reduced|magic defense)", RegexOptions.IgnoreCase);
        var given = new HashSet<ushort>();
        foreach (var action in DataminingGameData.PlayerActionIds().Where(JobActions.Knows))
        {
            if (Natives.Data.Action(action)!.ActionCategory == 9) continue;
            Press(action, Ally);
            Press(action, Boss);
            Wait(Frame);
            given.UnionWith(Party.Append(Boss).SelectMany(m => m.ActiveStatuses).Select(s => s.StatusId));
            foreach (var who in Party.Append(Boss)) foreach (var status in who.ActiveStatuses) status.Despawn();
        }
        Assert.Multiple(() =>
        {
            foreach (var id in given.Where(id => says.IsMatch(DataminingGameData.StatusDescription(id))))
                Assert.That(Mitigation.ByStatusId.ContainsKey(id), $"{id} {Natives.Data.StatusName(id)}: {DataminingGameData.StatusDescription(id)}");
            Assert.That(given.Count(Mitigation.ByStatusId.ContainsKey), Is.GreaterThan(60));
        });
    }

    [TestCase((ushort)1934, 0.15f, 0.15f)]   // Troubadour
    [TestCase((ushort)1951, 0.15f, 0.15f)]   // Tactician
    [TestCase((ushort)1826, 0.15f, 0.15f)]   // Shield Samba
    [TestCase((ushort)1195, 0.05f, 0.10f)]   // Feint
    [TestCase((ushort)1203, 0.10f, 0.05f)]   // Addle
    [TestCase((ushort)860, 0.10f, 0.10f)]    // Dismantled
    [TestCase((ushort)2707, 0.10f, 0f)]      // Magick Barrier
    [TestCase((ushort)317, 0.05f, 0f)]       // Fey Illumination
    [TestCase((ushort)2708, 0.15f, 0.15f)]   // Aquaveil
    [TestCase((ushort)2618, 0.10f, 0.10f)]   // Kerachole
    [TestCase((ushort)299, 0.10f, 0.10f)]    // Sacred Soil
    [TestCase((ushort)1179, 0.20f, 0.20f)]   // Riddle of Earth
    public void TakesOffWhatTheTooltipSays(ushort status, float magic, float physical)
    {
        Assert.That(Mitigation.Effective([status], Magic), Is.EqualTo(magic).Within(1e-5f));
        Assert.That(Mitigation.Effective([status], Physical), Is.EqualTo(physical).Within(1e-5f));
    }

    // A median 23.7k on 150k HP and on a tank's 233k, and Divine Veil's 23.3k on everybody.
    [Test]
    public void ABarrierOfAFixedSizeIsWorthMoreToTheSquishy()
    {
        Press(37034);
        Assert.That(Mitigation.ShieldFraction(Ally), Is.EqualTo(0.10f).Within(0.01f));
        Assert.That(Mitigation.ShieldFraction(Caster), Is.EqualTo(0.158f).Within(0.01f));
        Clear();
        Press(3540);
        Assert.That(Mitigation.ShieldFraction(Ally), Is.EqualTo(0.10f).Within(1e-4f));
        Assert.That(Mitigation.ShieldFraction(Caster), Is.EqualTo(0.155f).Within(1e-4f));
    }

    // -- areas --

    // The player's goes where it was placed, a bot's where it stands. Sacred Soil's gauge needs the client.
    [TestCase(188u, (ushort)299, 15f, 15f, false)]
    [TestCase(3569u, (ushort)1912, 24f, 15f, true)]
    public void AnAreaServesWhoeverStandsInItWhereItWasPlaced(uint action, ushort inside, float seconds, float radius, bool byPlayer)
    {
        var at = new Vector3(20f, 0f, 0f);
        Ally.SetPosition(at + new Vector3(radius - 1f, 0f, 0f));
        if (byPlayer)
        {
            fake.PlayerInput.ActionLocation = game.World.Coordinates.ToGlobal(at);
            PlayerPress(action);
        }
        else
        {
            Caster.SetPosition(at);
            Press(action);
            Caster.SetPosition(Vector3.Zero);
        }
        Wait(1f);
        Assert.That(Party.Where(m => m.HasStatus(inside)), Is.EquivalentTo(new[] { Ally }));
        Ally.SetPosition(Vector3.Zero);
        Wait(6f);
        Assert.That(Ally.HasStatus(inside), Is.False, "left it");
        Ally.SetPosition(at);
        Wait(seconds - 7.5f);
        Assert.That(Ally.HasStatus(inside), "came back");
        Wait(7f);
        Assert.That(Ally.HasStatus(inside), Is.False, "over");
    }

    [Test]
    public void TemperanceFollowsTheWhiteMageAndOutlivesItself()
    {
        Press(16536);
        Wait(21f);
        Assert.That(Party.All(m => m.HasStatus(1873)));
        Wait(4f);
        Assert.That(Party.Any(m => m.HasStatus(1873)), Is.False);
    }

    // -- held --

    [Test]
    public void CollectiveUnconsciousMitigatesOnceAndItsCircleHealsWhileHeld()
    {
        Ally.SetPosition(new Vector3(20f, 0f, 0f));
        PlayerPress(3613);
        Wait(5f);
        Assert.That(Ally.HasStatus(849));
        Assert.That(Ally.HasStatus(956), Is.False);
        Assert.That(Caster.HasStatus(956));
        fake.PlayerInput.MovementInputActive = true;
        Wait(Frame);
        Assert.That(Player.HasStatus(HeldActionHandler.CollectiveUnconscious), Is.False);
        Assert.That(Caster.HasStatus(849));
    }

    [TestCase(1f, 0.05f)]
    [TestCase(3.5f, 0.06f)]
    [TestCase(13f, 0.10f)]
    public void ImprovisationGrowsItsFinish(float seconds, float shield)
    {
        PlayerPress(16014);
        Wait(seconds);
        PlayerPress(25789);
        Assert.That(Player.HasStatus(1827), Is.False);
        Assert.That(Mitigation.ShieldFraction(Ally), Is.EqualTo(shield).Within(1e-4f));
    }

    // -- what follows a hit --

    [Test]
    public void HaimaComesBackFiveTimes()
    {
        Press(24305, Ally);
        for (var i = 4; i >= 0; i--)
        {
            Hit(Ally);
            Assert.That(Ally.HasStatus(2612), $"{i} left");
            Assert.That(Ally.FindStatus(2642)?.Stacks ?? 0, Is.EqualTo(i));
        }
        Hit(Ally);
        Assert.That(Ally.HasStatus(2612), Is.False);
    }

    [Test]
    public void AHitTurnsCrestTengentsuRiddleDamnationAndCaressIntoTheirSecondHalf()
    {
        foreach (var (action, first, second, stays) in new[]
                 {
                     (24404u, (ushort)2597, (ushort)2598, false), (36962u, (ushort)3853, (ushort)3854, false), (7394u, (ushort)1179, (ushort)1180, true),
                     (36923u, (ushort)3832, (ushort)3900, true), (37011u, (ushort)3903, (ushort)3904, false),
                 })
        {
            Press(action);
            Assert.That(Caster.HasStatus(second), Is.False, $"{action} before");
            Hit(Caster);
            Assert.That(Caster.HasStatus(second), $"{action} after");
            Assert.That(Caster.HasStatus(first), Is.EqualTo(stays), $"{action}");
        }
    }

    [Test]
    public void AutoAttacksDontUseUpABarrier()
    {
        Press(24404);
        Hit(Caster, 7);
        Assert.That(Caster.HasStatus(2597));
    }

    [Test]
    public void EarthlyStarDivineCaressAndDamnationGoOnOnTheirOwn()
    {
        Press(7439);
        Press(37011);
        Wait(10.1f);
        Assert.That(Left(Caster, 1248), Is.EqualTo(10f).Within(0.2f));
        Assert.That(Party.All(m => m.HasStatus(3904)));
        Press(36923);
        Wait(15.1f);
        Assert.That(Caster.HasStatus(3900));
    }

    [Test]
    public void TheBellRingsOnceASecond()
    {
        Press(25862);
        Hit(Caster);
        Hit(Caster);
        Assert.That(Caster.FindStatus(2709)!.Stacks, Is.EqualTo(4));
        Wait(1.1f);
        Hit(Caster);
        Assert.That(Caster.FindStatus(2709)!.Stacks, Is.EqualTo(3));
    }

    [Test]
    public void LivingDeadWalksOnlyWhenItWasNeeded()
    {
        Press(3638, caster: Ally);
        LivingDead.Hold(Ally, Magic, 0f);
        Assert.That(Ally.HasStatus(810));
        LivingDead.Hold(Ally, Magic, 0.5f);
        Assert.That(Ally.HasStatus(810), Is.False);
        Assert.That(Left(Ally, 811), Is.EqualTo(10f).Within(0.01f));
        Assert.That(Mitigation.Effective(Ally, Magic), Is.EqualTo(1f));
    }

    // -- one button changing another --

    [Test]
    public void EmergencyTacticsTakesTheNextBarrierAway()
    {
        Press(3586);
        Press(37013);
        Assert.That(Party.Any(m => m.HasStatus(297)), Is.False);
        Assert.That(Caster.HasStatus(792), Is.False);
        Press(37013);
        Assert.That(Party.All(m => m.HasStatus(297)));
    }

    [Test]
    public void DeploymentTacticsSpreadsTheBigBarrierForTheTimeLeft()
    {
        Press(16542);
        Press(185, Ally);
        Assert.That(Ally.HasStatus(1918), "Catalyze under Recitation");
        Wait(3f);
        Press(3585, Ally);
        Assert.That(Left(Caster, 297), Is.EqualTo(27f).Within(0.1f));
        Assert.That(Mitigation.Of(Caster.FindStatus(297)!), Is.EqualTo(Mitigation.Of(Ally.FindStatus(297)!)));
        Assert.That(Caster.HasStatus(1918), Is.False);
    }

    // The press order is ClearStatuses first, then the action's own effects: Recitation must
    // survive the clear so the spell's own row still sees it and grants the critical barrier.
    // Only a critical Adloquium grants Catalyze (1918); a critical Succor or Concitation is one
    // larger Galvanize, with no Catalyze.
    [TestCase(185u, "Adloquium", 540f, true)]
    [TestCase(186u, "Succor", 320f, false)]
    [TestCase(37013u, "Concitation", 360f, false)]
    public void RecitationSurvivesTheClearAndMakesTheBarrierCritical(uint action, string name, float potency, bool catalyze)
    {
        Player.AddStatus(1896, 15f);
        var spent = JobActions.ClearStatuses(Player, action);
        Assert.That(spent, Does.Not.Contain((ushort)1896), $"{name} leaves Recitation for its own row");
        Assert.That(Player.HasStatus(1896), Is.True, $"{name} still has Recitation up");
        Press(action, Ally, Player);
        Assert.That(Player.HasStatus(1896), Is.False, $"{name} spends Recitation");
        Assert.That(Ally.HasStatus(297), $"{name} grants Galvanize");
        Assert.That(Ally.HasStatus(1918), Is.EqualTo(catalyze), $"{name}: Catalyze only from a critical Adloquium");
        Assert.That(Mitigation.Of(Ally.FindStatus(297)!).HealerPotency, Is.EqualTo(potency * (catalyze ? 1f : 1.4f)),
            $"{name}: the critical barrier's size");
    }

    // A critical Succor or Concitation's Galvanize is 1.4x its normal barrier, with no Catalyze.
    [TestCase(186u, "Succor", 320f)]
    [TestCase(37013u, "Concitation", 360f)]
    public void CriticalSuccorGivesOneBiggerGalvanizeAndNoCatalyze(uint action, string name, float potency)
    {
        Press(action, Ally);
        Assert.That(Mitigation.Of(Ally.FindStatus(297)!).HealerPotency, Is.EqualTo(potency));
        Assert.That(Ally.HasStatus(1918), Is.False);
        Clear();
        Player.AddStatus(1896, 15f);
        Press(action, Ally, Player);
        Assert.That(Party.All(m => m.HasStatus(297)), $"{name} gives Galvanize to the party");
        Assert.That(Party.Any(m => m.HasStatus(1918)), Is.False, $"{name}: no Catalyze under Recitation");
        Assert.That(Mitigation.Of(Ally.FindStatus(297)!).HealerPotency, Is.EqualTo(potency * 1.4f).Within(1e-4f));
    }

    // Finding 2: Manifestation and Accession are the Seraphism buttons and are not under Recitation:
    // Galvanize only, and Recitation stays up.
    [TestCase(37015u, "Manifestation")]
    [TestCase(37016u, "Accession")]
    public void ManifestationAndAccessionIgnoreRecitation(uint action, string name)
    {
        Player.AddStatus(1896, 15f);
        var spent = JobActions.ClearStatuses(Player, action);
        Assert.That(spent, Does.Not.Contain((ushort)1896), $"{name} does not take Recitation in the clear");
        Press(action, Ally, Player);
        Assert.That(Player.HasStatus(1896), Is.True, $"{name} leaves Recitation up");
        Assert.That(Ally.HasStatus(297), $"{name} grants Galvanize");
        Assert.That(Ally.HasStatus(1918), Is.False, $"{name} grants no Catalyze");
    }

    [Test]
    public void ShieldHealersBarriersDontStack()
    {
        Press(37034);
        Press(37013);
        Assert.That(Party.All(m => m.HasStatus(297) && !m.HasStatus(2609)));
    }

    [Test]
    public void NeutralSectAddsABarrierAndHoroscopeTurnsWithHelios()
    {
        Press(16557);
        Press(37030);
        Assert.That(Party.Any(m => m.HasStatus(1921)), Is.False);
        Assert.That(Party.All(m => m.HasStatus(1891) && !m.HasStatus(1890)));
        Press(16558);
        Assert.That(Party.Any(m => m.HasStatus(1891)), Is.False);
        Press(16559);
        Press(37030);
        Assert.That(Party.All(m => m.HasStatus(1921)));
    }

    [Test]
    public void ShakeItOffTradesTheWarriorsOwnForABiggerBarrier()
    {
        Press(40);
        Press(25751);
        Press(7388);
        Assert.That(Caster.HasStatus(87) || Caster.HasStatus(2678), Is.False);
        Assert.That(Mitigation.Of(Ally.FindStatus(1457)!).ShieldHp, Is.EqualTo(0.19f).Within(1e-5f));
    }

    [Test]
    public void InterventionIsWeakerThanSheltronUnlessRampartIsUp()
    {
        Press(7382, Ally);
        Assert.That(Mitigation.Effective(Ally, Magic), Is.EqualTo(1f - 0.9f * 0.9f).Within(1e-5f));
        Press(7531);
        Press(7382, Ally);
        Assert.That(Mitigation.Effective(Ally, Magic), Is.EqualTo(1f - 0.8f * 0.9f).Within(1e-5f));
        Clear();
        Press(25746);
        Assert.That(Mitigation.Effective(Caster, Magic), Is.EqualTo(1f - 0.85f * 0.85f).Within(1e-5f));
    }

    [Test]
    public void DivineMightIsSpentBeforeRequiescat()
    {
        Player.AddStatus(2673, 30f);
        Player.AddStatus(1368, 30f, 4);
        PlayerPress(7384);
        Assert.That(Player.HasStatus(2673), Is.False);
        Assert.That(Player.FindStatus(1368)!.Stacks, Is.EqualTo(4));
        PlayerPress(7384);
        Assert.That(Player.FindStatus(1368)!.Stacks, Is.EqualTo(3));
    }

    [Test]
    public void InnerReleaseMakesFellCleaveFree()
    {
        Assert.That(JobActions.IsFree(Player, 3549), Is.False);
        Player.AddStatus(1177, 15f, 3);
        Assert.That(JobActions.IsFree(Player, 3549));
    }

    [Test]
    public void ReassembleWaitsOutFullMetalField()
    {
        Player.AddStatus(851, 5f);
        JobActions.ClearStatuses(Player, 36982);
        Assert.That(Player.HasStatus(851));
        JobActions.ClearStatuses(Player, 7411);
        Assert.That(Player.HasStatus(851), Is.False);
    }

    [Test]
    public void TheLastHyperphantasiaEarnsRainbowBright()
    {
        Press(34675);
        Wait(0.1f);
        for (var i = 0; i < 5; i++)
        {
            Assert.That(Caster.HasStatus(3679), Is.False);
            Press(34650);
        }
        Assert.That(Caster.HasStatus(3688) || Caster.HasStatus(3689), Is.False);
        Assert.That(Left(Caster, 3679), Is.EqualTo(30f).Within(0.01f));
    }

    [Test]
    public void ArcaneCircleGathersAStackFromEverybody()
    {
        Press(24405);
        Wait(4f);
        Assert.That(Caster.FindStatus(2592)!.Stacks, Is.EqualTo(8));
        Press(24385);
        Assert.That(Caster.HasStatus(2592), Is.False);
    }

    [Test]
    public void EveryRepeatOfAnIaijutsuHasItsOwnStatus()
    {
        foreach (var (iaijutsu, ready, kaeshi) in new[] { (7488u, (ushort)3852, 16485u), (7487u, (ushort)4216, 16486u), (36965u, (ushort)4217, 36967u), (36966u, (ushort)4218, 36968u) })
        {
            Press(iaijutsu);
            foreach (var status in Caster.ActiveStatuses.Where(s => s.StatusId != ready)) Assert.Fail($"{iaijutsu} also gives {status.StatusId}");
            Player.AddStatus(ready, 30f);
            JobActions.ClearStatuses(Player, kaeshi);
            Assert.That(Player.HasStatus(ready), Is.False);
            Caster.RemoveStatus(ready);
        }
    }

    [Test]
    public void ThePartnerSharesDevilmentAndTheStandardFinish()
    {
        Press(16006, Ally);
        Press(16192);
        Press(16011);
        Assert.That(Ally.HasStatus(2105) && Ally.HasStatus(1825) && Caster.HasStatus(1821));
        Press(18073);
        Assert.That(Ally.HasStatus(1824) || Caster.HasStatus(1823), Is.False);
    }

    [Test]
    public void ThePaeanGuardsWhomItCantCleanse()
    {
        Press(3561, Ally);
        Assert.That(Left(Ally, 866), Is.EqualTo(30f).Within(0.01f));
    }

    [Test]
    public void TheTrailingManaComesInAtHalfTheRate()
    {
        Assert.That(ManaGauge.Gained(6, 10, 40), Is.EqualTo(6));
        Assert.That(ManaGauge.Gained(6, 10, 41), Is.EqualTo(3));
        Assert.That(ManaGauge.Gained(6, 41, 10), Is.EqualTo(6));
        Assert.That(ManaGauge.Gained(-20, 10, 60), Is.EqualTo(-20));
    }
}
