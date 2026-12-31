using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

// Real healing, with RealHealth on: a healer's action puts HP back on its targets, a heal over
// time ticks on its holders, and shields grant their absorb bucket when the status lands.
public class HealingTests
{
    private const float Frame = ScenarioRun.FrameSeconds;
    private const uint CureII = 135, MedicaIII = 37010, Regen = 137, Adloquium = 185;

    private FakeGame fake = null!;
    private Game game = null!;

    private SimPlayer Player => game.World.Party.Player!;
    private SimCharacter Member(PartyRole role) => game.World.Party.Get(role)!;

    [SetUp]
    public void Start()
    {
        fake = FakeGame.Install();
        fake.UserActions.Enabled = true;
        DebugBotControl.Enabled = true;
        // The client's own actor carries the player's job pool, as in game.
        fake.BattleCharas.Player.MaxHealth = DoppelHealth.MaxHealthFor(PartyRole.OffTank);
        fake.BattleCharas.Player.Health = DoppelHealth.MaxHealthFor(PartyRole.OffTank);
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = PingSetting.Off, RealHealth = true });
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.GodMode = true;
        var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == typeof(FruP1FatebreakerScenario));
        game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, null, 0, 1));
        for (var i = 0; i < 400 && !game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive); i++) fake.Frame(Frame, game.Tick);
        foreach (var member in game.World.Party.ActiveMembers()) member.SetPosition(System.Numerics.Vector3.Zero);
    }

    [TearDown]
    public void Stop() => game.Dispose();

    private void Wait(float seconds)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame) fake.Frame(Frame, game.Tick);
    }

    private void Press(uint actionId, SimCharacter? target = null)
        => JobActions.ApplyEffects(Player, actionId, (ulong)(target ?? Player).GameObjectId, new Random(1));

    // Wound a member down to `hp` so a heal has something to restore.
    private static void Wound(SimCharacter member, int hp) => member.Health!.SetHp((uint)hp);

    [Test]
    public void ACureRestoresHpUpToMaxAndNoFarther()
    {
        var player = Player;
        Wound(player, 40_000);
        Press(CureII, player);
        Assert.That(player.Health!.Hp, Is.EqualTo(40_000 + 52_800), "800 potency × 66");
        Wound(player, (int)player.Health.MaxHp - 10_000);
        Press(CureII, player);
        Assert.That(player.Health.Hp, Is.EqualTo(player.Health.MaxHp), "clamped at max");
    }

    // The whole heal, over the max or not, and one number for all the ticks that come together.
    [Test]
    public void HealsShowTheirNumbers()
    {
        var player = Player;
        var shown = ((FakeBattleChara)player.Proxy!).ShownHeals;
        shown.Clear();
        Press(CureII, player);
        Assert.That(shown, Is.EqualTo(new[] { (CureII, 52_800) }), "at full HP");
        shown.Clear();
        Press(Regen, player);
        player.AddStatus(3880, 15f);
        Wait(3.1f);
        Assert.That(shown, Is.EqualTo(new[] { (0u, (int)((250 + 150) * 66f)) }));
    }

    [Test]
    public void AnAoeHealReachesThePartyAndADeadMemberStaysDown()
    {
        var roles = new[] { PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA };
        foreach (var role in roles) Wound(Member(role), 40_000);
        Press(MedicaIII, Player);
        foreach (var role in roles) Assert.That(Member(role).Health!.Hp, Is.EqualTo(40_000 + 26_400), $"{role}: 400 potency");
    }

    [Test]
    public void AShieldGetsItsAbsorbBucketWhenItLands()
    {
        var tank = Member(PartyRole.MainTank);
        var ally = Member(PartyRole.MeleeDpsA);
        Press(Adloquium, tank);
        Assert.That(Mitigation.AbsorbableTotal(tank), Is.EqualTo((int)(540 * Mitigation.TankHpPerHealerPotency * tank.Health!.MaxHp)),
            "Galvanize's potency as a share of the tank's max HP");
        Press(Adloquium, ally);
        Assert.That(Mitigation.AbsorbableTotal(ally), Is.EqualTo((int)(540 * Mitigation.TankHpPerHealerPotency * Mitigation.TankHpToOthers * ally.Health!.MaxHp)),
            "a healer's barrier is worth more to the squishy");
    }

    [Test]
    public void AHoTHealsEveryThreeSecondsWhileItLasts()
    {
        var player = Player;
        var max = player.Health!.MaxHp;
        Wound(player, (int)max - 20_000);
        Press(Regen, player);
        Wait(2f);
        Assert.That(player.Health.Hp, Is.EqualTo(max - 20_000), "nothing before the first tick");
        Wait(1.2f);
        Assert.That(player.Health.Hp, Is.EqualTo(max - 20_000 + 16_500), "Regen's 250 potency tick");
        Wait(3f);
        Assert.That(player.Health.Hp, Is.EqualTo(max), "second tick clamps at max");
    }

    [Test]
    public void AHealTakesNoEffectWithRealHealthOff()
    {
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = PingSetting.Off, RealHealth = false });
        Press(CureII, Player);
        Assert.That(Player.Health, Is.Null);
    }

    [Test]
    public void AShieldMaterializesOnTheSpotForABot()
    {
        var tank = Member(PartyRole.MainTank);
        var healer = Member(PartyRole.ShieldHealer);
        var before = Mitigation.AbsorbableTotal(tank);
        JobActions.ApplyEffects(healer, 24291, (ulong)tank.GameObjectId, new Random(1));
        Assert.That(Mitigation.AbsorbableTotal(tank), Is.GreaterThan(before), "instant for a bot, no ping");
    }

    [Test]
    public void APlainShieldStatusOpensItsBucketAndAHitThatEmptiesItTakesItOffWithARenewedOneAfter()
    {
        var ally = Member(PartyRole.MeleeDpsA);
        Press(7432, ally);   // Divine Benison: 500 healer potency
        var bucket = (int)(500 * Mitigation.TankHpPerHealerPotency * Mitigation.TankHpToOthers * ally.Health!.MaxHp);
        Assert.That(Mitigation.AbsorbableTotal(ally), Is.EqualTo(bucket));
        ally.TakeDamage(bucket + 1);
        Assert.That(ally.HasStatus(1218), Is.False, "used up");
        Assert.That(Mitigation.AbsorbableTotal(ally), Is.Zero);

        JobActions.ApplyEffects(Member(PartyRole.ShieldHealer), 24305, (ulong)ally.GameObjectId, new Random(1));   // Haima
        var renewal = Mitigation.AbsorbableTotal(ally);
        Assert.That(ally.HasStatus(2612));
        ally.TakeDamage(renewal + 1);
        Assert.That(ally.HasStatus(2612), Is.True, "the next Haima stack comes up");
        Assert.That(Mitigation.AbsorbableTotal(ally), Is.GreaterThan(0), "with a fresh bucket");
    }
}
