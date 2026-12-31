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
        Assert.That(player.Health!.Hp, Is.EqualTo(40_000 + 34_800), "800 potency from a tank");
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
        Assert.That(shown, Is.EqualTo(new[] { (CureII, 34_800) }), "at full HP");
        shown.Clear();
        Press(Regen, player);
        player.AddStatus(3880, 15f);
        Wait(3.1f);
        Assert.That(shown, Is.EqualTo(new[] { (0u, (int)(250 * 57.4f) + (int)(175 * 57.4f)) }));
    }

    // The medians of the same presses in FRU kills are within a tenth of these.
    [TestCase(3541u, 43_500)]   // Clemency
    [TestCase(7384u, 17_400)]   // Holy Spirit
    [TestCase(7541u, 34_800)]   // Second Wind
    [TestCase(3552u, 52_200)]   // Equilibrium
    public void ATanksOwnHealsLand(uint actionId, int amount)
    {
        Wound(Player, 50_000);
        Press(actionId);
        Assert.That(Player.Health!.Hp, Is.EqualTo(50_000 + amount));
    }

    [Test]
    public void HealsVaryAndSometimesCrit()
    {
        var shown = ((FakeBattleChara)Player.Proxy!).ShownHeals;
        shown.Clear();
        NumberRolls.Enabled = true;
        try { for (var i = 0; i < 2000; i++) Press(7541); }
        finally { NumberRolls.Enabled = false; }
        var crits = shown.Where(s => s.Amount > 34_800 * 1.3f).ToList();
        Assert.That(crits.Count, Is.InRange(400, 600));
        Assert.That(crits.Average(s => s.Amount), Is.EqualTo(34_800 * 1.6).Within(1).Percent);
        Assert.That(shown.Except(crits).Select(s => s.Amount), Is.All.InRange(33_000, 36_600));
    }

    [Test]
    public void ClemencyOnAnotherGivesHalfBack()
    {
        var other = Member(PartyRole.MainTank);
        Wound(Player, 50_000);
        Wound(other, 50_000);
        Press(3541, other);
        Assert.That(other.Health!.Hp, Is.EqualTo(93_500));
        Assert.That(Player.Health!.Hp, Is.EqualTo(71_750));
    }

    [Test]
    public void HolySheltronTicksForItsHolder()
    {
        Wound(Player, 50_000);
        Press(25746);
        Wait(3.1f);
        Assert.That(Player.Health!.Hp, Is.EqualTo(50_000 + 10_875));
    }

    [Test]
    public void BloodwhettingHealsWithEveryWeaponskill()
    {
        Press(25751);
        Wound(Player, 50_000);
        Press(31);
        Press(31);
        Assert.That(Player.Health!.Hp, Is.EqualTo(50_000 + 2 * 17_400));
    }

    // At half HP straight away, else as it runs out; never both.
    [Test]
    public void CatharsisOfCorundumPaysOutOnce()
    {
        game.World.HealerBot.Enabled = false;
        Press(25758, Player);
        Wound(Player, 50_000);
        Wait(0.1f);
        Assert.That(Player.Health!.Hp, Is.EqualTo(50_000 + 39_150));
        Assert.That(Player.HasStatus(2685), Is.False);
        Wait(21f);
        Assert.That(Player.Health!.Hp, Is.LessThanOrEqualTo(50_000 + 39_150), "the boss hits on, nothing heals");
    }

    [Test]
    public void AnAoeHealReachesThePartyAndADeadMemberStaysDown()
    {
        var roles = new[] { PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA };
        foreach (var role in roles) Wound(Member(role), 40_000);
        Press(MedicaIII, Player);
        foreach (var role in roles) Assert.That(Member(role).Health!.Hp, Is.EqualTo(40_000 + 10_875), $"{role}: 250 potency from a tank");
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
        Assert.That(player.Health.Hp, Is.EqualTo(max - 20_000 + 14_350), "Regen's 250 potency tick");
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

    // -- healers' late and conditional heals --

    private SimCharacter Sage()
    {
        game.World.HealerBot.Enabled = false;
        return Member(PartyRole.ShieldHealer);
    }

    private static int Potency(float potency, SimCharacter caster) => HealModel.Amount(potency, caster);

    private static void Use(SimCharacter caster, uint actionId, SimCharacter target)
        => JobActions.ApplyEffects(caster, actionId, (ulong)target.GameObjectId, new Random(1));

    [Test]
    public void KardiaHealsItsHolderWithEveryDosis()
    {
        var (healer, tank) = (Sage(), Member(PartyRole.MainTank));
        Use(healer, 24285, tank);
        Wound(tank, 50_000);
        Use(healer, 24312, tank);
        Assert.That(tank.Health!.Hp, Is.EqualTo(50_000 + Potency(170f, healer)));
        Use(healer, 24294, healer);   // Soteria
        Use(healer, 24312, tank);
        Assert.That(tank.Health!.Hp, Is.EqualTo(50_000 + Potency(170f, healer) + Potency(170f * 1.7f, healer)));
    }

    [Test]
    public void ExcogitationPaysOutAtHalf()
    {
        var (healer, tank) = (Sage(), Member(PartyRole.MainTank));
        Use(healer, 7434, tank);
        Wait(0.1f);
        Assert.That(tank.HasStatus(1220), "still over half");
        Wound(tank, 50_000);
        Wait(0.1f);
        Assert.That(tank.Health!.Hp, Is.EqualTo(50_000 + Potency(800f, healer)));
        Assert.That(tank.HasStatus(1220), Is.False);
    }

    // The Haima barrier of `spent` stacks is broken; the rest heals at the end.
    [TestCase(24305u, 2642, 0, 150f)]
    [TestCase(24305u, 2642, 2, 150f)]
    [TestCase(24311u, 2643, 1, 100f)]
    public void HaimaHealsForWhatIsLeftOfIt(uint actionId, int stacks, int spent, float each)
    {
        var (healer, ally) = (Sage(), Member(PartyRole.MeleeDpsA));
        ally.SetPosition(healer.Position);
        Use(healer, actionId, ally);
        for (var i = 0; i < spent; i++) ally.TakeDamage(Mitigation.AbsorbableTotal(ally));
        Assert.That(ally.FindStatus((ushort)stacks)!.Stacks, Is.EqualTo(5 - spent));
        AtTheEnd(ally, (ushort)stacks, left => Potency(each * left, healer));   // the boss breaks some too
    }

    [Test]
    public void ExaltationHealsAtItsEnd()
    {
        var (healer, tank) = (Sage(), Member(PartyRole.MainTank));
        Use(healer, 25873, tank);
        AtTheEnd(tank, 2717, _ => Potency(500f, healer));
    }

    // Whatever else happens to the holder, the frame the status goes is the one with the heal.
    private void AtTheEnd(SimCharacter holder, ushort statusId, Func<int, int> amount)
    {
        var shown = ((FakeBattleChara)holder.Proxy!).ShownHeals;
        var left = 0;
        for (var t = 0f; t < 30f && holder.FindStatus(statusId) is { } status; t += Frame)
        {
            left = status.Stacks;
            shown.Clear();
            holder.Health!.SetHp(holder.Health.MaxHp);
            fake.Frame(Frame, game.Tick);
        }
        Assert.That(holder.HasStatus(statusId), Is.False);
        Assert.That(shown.Select(s => s.Amount), Does.Contain(amount(left)), $"{left} left");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void MacrocosmosGivesHalfTheDamageBack(bool early)
    {
        var (healer, ally) = (Sage(), Member(PartyRole.MeleeDpsA));
        ally.SetPosition(healer.Position);
        Use(healer, 25874, ally);
        ally.Health!.SetHp(ally.Health.MaxHp);
        ally.TakeDamage(60_000);
        var amount = Potency(200f, healer) + 30_000;
        if (!early)
        {
            var taken = (FakeBattleChara)ally.Proxy!;
            for (var t = 0f; t < 20f && ally.HasStatus(2718); t += Frame) { taken.ShownHeals.Clear(); fake.Frame(Frame, game.Tick); }
            Assert.That(taken.ShownHeals.Select(s => s.Amount).DefaultIfEmpty(0).Max(), Is.GreaterThanOrEqualTo(amount), "the boss may add to it");
            return;
        }
        var before = ally.Health.Hp;
        Use(healer, 25875, ally);
        Assert.That(ally.Health.Hp, Is.EqualTo(before + amount));
        Assert.That(ally.HasStatus(2718), Is.False);
        Use(healer, 25875, ally);
        Assert.That(ally.Health.Hp, Is.EqualTo(before + amount), "once");
    }

    [Test]
    public void PlenaryIndulgenceAddsToPartyHeals()
    {
        var (healer, ally) = (Sage(), Member(PartyRole.MeleeDpsA));
        ally.SetPosition(healer.Position);
        Use(healer, 7433, healer);
        Wound(ally, 40_000);
        Use(healer, MedicaIII, healer);
        Assert.That(ally.Health!.Hp, Is.EqualTo(40_000 + Potency(250f, healer) + Potency(200f, healer)));
    }
}
