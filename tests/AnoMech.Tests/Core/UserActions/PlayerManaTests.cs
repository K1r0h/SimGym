using System.Reflection;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Core.UserActions.Jobs;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace AnoMech.Tests;

// The generic MP the sim keeps for every job but Black Mage: costs read off the action sheet, the
// three-second tick, Lucid Dreaming, the restores a few jobs have, Thin Air, death and leaving.
public class PlayerManaTests
{
    private const float Frame = ScenarioRun.FrameSeconds;
    private const uint ThinAir = 7430;
    private const ushort LucidDreamingStatus = 1204;
    private const uint RiotBlade = 15, Prominence = 16457, SpiritsWithin = 29, Expiacion = 25747, Supplication = 36918, Sepulchre = 36919;
    private const uint SyphonStrike = 3623, CarveAndSpit = 3643, AbyssalDrain = 3641, Delirium = 7390;
    private const uint Assize = 3571, Aetherflow = 166, HolySpirit = 7384, Adloquium = 185, CureII = 135;
    private const uint Fire = 141, Despair = 16505, GlareIII = 25859, HardSlash = 3617, TheBlackestNight = 7393;
    private const ushort BloodWeaponStatus = 742;

    private FakeGame fake = null!;
    private Game game = null!;
    private PlayerManaHandler handler = null!;
    private SimPlayer Player => game.World.Party.Player!;

    [SetUp]
    public void Start()
    {
        fake = FakeGame.Install();
        fake.UserActions.Enabled = true;
        fake.BattleCharas.Player.MaxMana = 10000;
        fake.BattleCharas.Player.Mana = 10000;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = PingSetting.Off });
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.GodMode = true;
        var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == typeof(FruP1FatebreakerScenario));
        game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, null, 0, 1));
        for (var i = 0; i < 400 && !game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive); i++) fake.Frame(Frame, game.Tick);
        handler = new PlayerManaHandler();
        handler.OnScenarioStart();
    }

    [TearDown]
    public void Stop()
    {
        PlayerCombo.Meikyo = 0;
        game.Dispose();
    }

    // The job the client reports, which PlayerJob.Current goes by. Level 100 unless said otherwise.
    private void Playing(JobId job, int level = 100)
    {
        var proxy = DispatchProxy.Create<IPlayerState, FakePlayerState>();
        var state = (FakePlayerState)(object)proxy;
        state.Job = (uint)job;
        state.Level = (short)level;
        DalamudServices.Install(nameof(Plugin.PlayerState), proxy);
    }

    private static int Max => (int)Natives.BattleCharas.LocalPlayer.MaxMana;

    // The handler's own count; ShowMana writes it to the client on each tick.
    private int Mana => PlayerManaHandler.Mana;

    // A press as UserActions dispatches it: the MP handler first, then JobActionHandler, which clears
    // the statuses the action consumes and then applies the action's own effects. The job gauge is
    // the client's and is not set up here, so the JobActions effects are left out except Scholar's
    // barrier ones (Adloquium, Succor, Concitation), which touch no gauge and are the point of the
    // Recitation tests.
    private void Press(uint actionId)
    {
        handler.OnAction(ActionType.Action, actionId);
        JobActions.ClearStatuses(Player, actionId);
        if (actionId is Adloquium or 186 or 37013 or 37015 or 37016)
            JobActions.ApplyEffects(Player, actionId, (ulong)Player.GameObjectId, new Random(1));
    }

    private void Tick() => handler.OnTick(Frame);

    private void Wait(float seconds)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame) handler.OnTick(Frame);
    }

    private static int SheetCost(uint actionId)
        => Natives.Data.Action(actionId) is { PrimaryCostType: 3 } row ? row.PrimaryCostValue * 100 : 0;

    [TestCase(JobId.Paladin, HolySpirit)]
    [TestCase(JobId.WhiteMage, GlareIII)]
    [TestCase(JobId.Scholar, Adloquium)]
    public void ASpellCostsItsSheetsMP(JobId job, uint spell)
    {
        Playing(job, job == JobId.Paladin ? 63 : 100);
        var cost = SheetCost(spell);
        Assert.That(cost, Is.GreaterThan(0), $"{spell} costs MP in the sheet");
        Press(spell);
        Assert.That(Mana, Is.EqualTo(Max - cost));
        Tick();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max - cost), "the client's bar follows");
    }

    // Divine Magic Mastery (PLD trait, learned at 64) halves every Paladin spell's MP cost.
    [TestCase(HolySpirit, 2000)]
    [TestCase(16458u, 2000)]     // Holy Circle
    public void PaladinSpellsCostHalfFromDivineMagicMastery(uint spell, int untraited)
    {
        Assert.That(SheetCost(spell), Is.EqualTo(untraited), "the sheet stores the untraited cost");
        Playing(JobId.Paladin, 100);
        Press(spell);
        Assert.That(Mana, Is.EqualTo(Max - untraited / 2));
    }

    [Test]
    public void PaladinSpellsCostTheFullSheetCostBelow64()
    {
        Playing(JobId.Paladin, 63);
        Press(HolySpirit);
        Assert.That(Mana, Is.EqualTo(Max - SheetCost(HolySpirit)));
    }

    [Test]
    public void AnActionWithoutAnMPCostCostsNothing()
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        var afterSpell = Mana;
        Press(SpiritsWithin);
        Assert.That(Mana, Is.GreaterThanOrEqualTo(afterSpell), "Spirits Within costs no MP");
    }

    [Test]
    public void TheTickGives200Every3SecondsAnd550MoreUnderLucidDreaming()
    {
        Playing(JobId.WhiteMage);
        for (var i = 0; i < 40 && Mana >= 200; i++) Press(GlareIII);
        var drained = Mana;
        Assert.That(drained, Is.LessThan(200), "Glare III drains the pool");
        Wait(3.05f);
        Assert.That(Mana, Is.EqualTo(drained + 200));
        Player.AddStatus(LucidDreamingStatus, 20f);
        Wait(3.05f);
        Assert.That(Mana, Is.EqualTo(drained + 200 + 200 + 550));
        Assert.That(Mana, Is.LessThanOrEqualTo(Max));
    }

    [Test]
    public void TheManaIsCappedAndFloored()
    {
        Playing(JobId.WhiteMage);
        Press(GlareIII);
        Player.AddStatus(LucidDreamingStatus, 20f);
        Wait(30f);
        Assert.That(Mana, Is.EqualTo(Max), "ticks stop at the pool's max");
        for (var i = 0; i < 40 && Mana > 0; i++) Press(GlareIII);
        Assert.That(Mana, Is.Zero, "spending more than there is stops at zero");
    }

    [Test]
    public void LeavingHandsBackTheServersFullMP()
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        Tick();
        Assert.That(Mana, Is.LessThan(Max));
        handler.OnStop();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max));
    }

    // Paladin: Riot Blade restores only after Fast Blade, Prominence only after Total Eclipse.
    [Test]
    public void RiotBladeRestores1000OnlyAsACombo()
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        var spent = Mana;
        Press(RiotBlade);
        Assert.That(Mana, Is.EqualTo(spent), "out of combo, no restore");
        PlayerCombo.Meikyo = RiotBlade;
        Press(RiotBlade);
        Assert.That(Mana, Is.EqualTo(spent + 1000));
    }

    [Test]
    public void ProminenceRestores500OnlyAsACombo()
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        var spent = Mana;
        Press(Prominence);
        Assert.That(Mana, Is.EqualTo(spent));
        PlayerCombo.Meikyo = Prominence;
        Press(Prominence);
        Assert.That(Mana, Is.EqualTo(spent + 500));
    }

    [TestCase(SpiritsWithin)]
    [TestCase(Expiacion)]
    public void SpiritsWithinAndExpiacionRestore500(uint action)
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        var spent = Mana;
        Press(action);
        Assert.That(Mana, Is.EqualTo(spent + 500));
    }

    [TestCase(Supplication)]
    [TestCase(Sepulchre)]
    public void SupplicationAndSepulchreRestore400(uint action)
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        var spent = Mana;
        Press(action);
        Assert.That(Mana, Is.EqualTo(spent + 400));
    }

    // Dark Knight.
    [Test]
    public void SyphonStrikeRestores600OnlyAsACombo()
    {
        Playing(JobId.DarkKnight);
        Press(TheBlackestNight);
        var spent = Mana;
        Press(SyphonStrike);
        Assert.That(Mana, Is.EqualTo(spent));
        PlayerCombo.Meikyo = SyphonStrike;
        Press(SyphonStrike);
        Assert.That(Mana, Is.EqualTo(spent + 600));
    }

    [TestCase(CarveAndSpit)]
    [TestCase(AbyssalDrain)]
    public void CarveAndSpitAndAbyssalDrainRestore600(uint action)
    {
        Playing(JobId.DarkKnight);
        Press(TheBlackestNight);
        var spent = Mana;
        Press(action);
        Assert.That(Mana, Is.EqualTo(spent + 600));
    }

    [Test]
    public void EachBloodWeaponStackRestores600MPOnAWeaponskillOrSpell()
    {
        Playing(JobId.DarkKnight);
        Press(TheBlackestNight);
        var spent = Mana;
        Player.AddStatus(BloodWeaponStatus, 15f, 3);
        Assert.That(Player.FindStatus(BloodWeaponStatus)?.Stacks ?? 0, Is.EqualTo(3));
        Press(HardSlash);   // a weaponskill: one stack
        Assert.That(Mana, Is.EqualTo(spent + 600), "one stack spent, 600 back");
        Assert.That(Player.FindStatus(BloodWeaponStatus)?.Stacks ?? 0, Is.EqualTo(2));
        Press(Delirium);    // an ability: no stack
        Assert.That(Player.FindStatus(BloodWeaponStatus)?.Stacks ?? 0, Is.EqualTo(2));
    }

    [Test]
    public void AssizeRestores500()
    {
        Playing(JobId.WhiteMage);
        Press(GlareIII);
        Press(GlareIII);
        var spent = Mana;
        Assert.That(spent, Is.LessThan(Max - 500));
        Press(Assize);
        Assert.That(Mana, Is.EqualTo(spent + 500));
    }

    [Test]
    public void AetherflowRestores2000()
    {
        Playing(JobId.Scholar);
        Press(Adloquium);
        Press(Adloquium);
        Press(Adloquium);
        var spent = Mana;
        Assert.That(spent, Is.LessThan(Max - 2000));
        Press(Aetherflow);
        Assert.That(Mana, Is.EqualTo(spent + 2000));
    }

    // White Mage: Thin Air makes the next MP-costing spell free and comes off on that press.
    [Test]
    public void ThinAirWaivesTheNextCostingSpellOnly()
    {
        Playing(JobId.WhiteMage);
        Player.AddStatus(1217, 12f);
        Assert.That(Player.HasStatus(1217), Is.True);
        Press(GlareIII);
        Assert.That(Mana, Is.EqualTo(Max), "Thin Air pays for Glare III");
        Assert.That(Player.HasStatus(1217), Is.False, "and is spent");
        Press(GlareIII);
        Assert.That(Mana, Is.EqualTo(Max - SheetCost(GlareIII)), "the next one costs MP again");
    }

    [Test]
    public void ThinAirDoesNotWaiveAFreeAction()
    {
        Playing(JobId.WhiteMage);
        Press(GlareIII);
        var spent = Mana;
        Player.AddStatus(1217, 12f);
        Press(Assize);   // costs no MP
        Assert.That(Mana, Is.GreaterThanOrEqualTo(spent), "no MP was waived because none was due");
    }

    // White Mage: Freecure makes the next Cure II free and comes off on that press.
    [Test]
    public void FreecureWaivesCureIIOnly()
    {
        Playing(JobId.WhiteMage);
        Assert.That(SheetCost(CureII), Is.GreaterThan(0));
        Player.AddStatus(155, 15f);
        Press(CureII);
        Assert.That(Mana, Is.EqualTo(Max), "Freecure pays for Cure II");
        Assert.That(Player.HasStatus(155), Is.False, "and is spent");
        Press(CureII);
        Assert.That(Mana, Is.EqualTo(Max - SheetCost(CureII)), "the next one costs MP again");
    }

    // The Black Mage keeps its own handler; the generic one leaves its MP alone.
    [Test]
    public void BlackMageIsLeftToItsOwnHandler()
    {
        Playing(JobId.BlackMage);
        Press(Fire);
        Press(Despair);
        Wait(6f);
        Assert.That(PlayerManaHandler.Mana, Is.EqualTo(Max), "the generic handler wrote nothing");
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max));
    }

    // Finding 1: the handler starts from the full pool even when it is first ticked before
    // OnScenarioStart, and Enable mid-run (the module switched on after the scenario started) starts
    // a fresh pool rather than carrying the last run's spent value.
    [Test]
    public void AFirstTickBeforeTheStartStillStartsFromFullMP()
    {
        Playing(JobId.Paladin);
        var fresh = new PlayerManaHandler();
        fresh.OnTick(Frame);
        Assert.That(PlayerManaHandler.Mana, Is.EqualTo(Max), "no 0/0 pool");
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max), "the client's bar is full too");
    }

    [Test]
    public void EnablingMidRunStartsFromFullMP()
    {
        Playing(JobId.WhiteMage);
        Press(GlareIII);
        Press(GlareIII);
        Assert.That(Mana, Is.LessThan(Max), "a run spent some MP");
        var midRun = new PlayerManaHandler();
        midRun.OnEnabled();
        Assert.That(PlayerManaHandler.Mana, Is.EqualTo(Max), "Enable catches the pool up to full");
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max), "and the bar follows at once");
    }

    // Finding 5: ending the run (a stop or restart) puts the party's status list back at full MP;
    // the handler must follow that full pool rather than writing its spent count back over it.
    [Test]
    public void EndingTheRunKeepsTheFullMPClearRunStateRestores()
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        Tick();
        Assert.That(Mana, Is.LessThan(Max));
        handler.OnRunEnd();
        Assert.That(PlayerManaHandler.Mana, Is.EqualTo(Max), "the handler's pool is back to full");
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max), "and so is the client's bar");
        Tick();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max), "a tick after the run stays full");
    }

    // Finding 3: a Black Mage (or a handler the module never enabled) never owned the MP, so the
    // run's end leaves the pool as it is instead of writing a full one over the bar.
    [Test]
    public void EndingTheRunLeavesABlackMagesMPAlone()
    {
        Playing(JobId.BlackMage);
        handler.OnStop();
        fake.BattleCharas.Player.Mana = 4200;
        handler.OnRunEnd();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(4200), "the client's bar is untouched");
    }

    [Test]
    public void EndingTheRunBeforeTheHandlerEverRanLeavesTheBarAlone()
    {
        Playing(JobId.Paladin);
        var only = new PlayerManaHandler();
        only.OnStop();   // the handler that wrote the pool above is done with it
        fake.BattleCharas.Player.Mana = 4200;
        only.OnRunEnd();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(4200), "no pool was ever written, so nothing is handed back");
    }

    // The run's end goes to every running handler, as the scenario start does. The module is
    // built with no handlers until Enable, and Enable resets the pool, so the MP is spent after
    // it and the two halves are checked apart: off means untouched, on means put back.
    [Test]
    public void TheRunEndReachesTheManaHandlerOnlyWhileTheModuleIsOn()
    {
        Playing(JobId.Paladin);
        var actions = new UserActions(fake.PlayerInput);
        var bar = fake.BattleCharas.Player.Mana;
        Press(HolySpirit);
        Assert.That(Mana, Is.LessThan(Max), "a press spent some of the pool");
        actions.OnRunEnd();
        Assert.That(Mana, Is.LessThan(Max), "the module is off: its run end does not reach the handler");
        Assert.That(fake.BattleCharas.Player.Mana, Is.LessThan(bar), "and the bar is not put back");
        actions.Enable();
        Press(HolySpirit);
        Assert.That(Mana, Is.LessThan(Max), "another press after Enable spent more");
        actions.OnRunEnd();
        Assert.That(Mana, Is.EqualTo(Max), "the module is on: its run end reaches the handler");
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max));
    }

    // The zone can go away under a live stay: the live server's bar is back, so the run's end
    // and the stop must not write the sim's full MP over it.
    [Test]
    public void AZoneThatIsGoneIsNotWrittenToAtTheRunsEndOrTheStop()
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        Tick();
        Assert.That(Mana, Is.LessThan(Max));
        var live = fake.BattleCharas.Player.Mana = (uint)(Max - 100);   // the real server's own bar
        fake.Zone.Revert();
        handler.OnRunEnd();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(live), "the run's end leaves a gone zone's bar alone");

        // The stop on its own, between runs: the handler has to own the pool again to reach its guard.
        fake.Zone.Enter(0, default);
        Press(HolySpirit);
        Tick();
        live = fake.BattleCharas.Player.Mana = (uint)(Max - 100);
        fake.Zone.Revert();
        handler.OnStop();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(live), "and so does the stop");

        fake.Zone.Enter(0, default);
        Press(HolySpirit);
        Tick();
        Assert.That(Mana, Is.LessThan(Max));
        handler.OnRunEnd();
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max), "an active zone still gets its full MP back");
        Assert.That(PlayerManaHandler.Mana, Is.EqualTo(Max));
    }

    // Finding 1: JobActionHandler clears statuses first and applies effects after, so a table entry
    // that took Recitation off before Adloquium's own row ran would leave it taking the non-critical
    // path. The real handler therefore has to be driven, not ClearStatuses alone.
    [Test]
    public void RecitationAdloquiumStillGrantsCatalyzeAndCostsNoMP()
    {
        Playing(JobId.Scholar);
        Player.AddStatus(1896, 15f);
        Press(Adloquium);
        Assert.That(Player.HasStatus(1918), "Catalyze under Recitation");
        Assert.That(Player.HasStatus(1896), Is.False, "Recitation is spent");
        Assert.That(Mana, Is.EqualTo(Max), "Recitation pays for Adloquium");
    }

    // Finding 2: Manifestation and Accession are the Seraphism buttons, which Recitation does not
    // name. They are not made free, do not consume Recitation and never grant Catalyze.
    [TestCase(37015u)] // Manifestation
    [TestCase(37016u)] // Accession
    public void RecitationDoesNotApplyToManifestationOrAccession(uint spell)
    {
        Playing(JobId.Scholar);
        Player.AddStatus(1896, 15f);
        Press(spell);
        Assert.That(Mana, Is.EqualTo(Max - SheetCost(spell)), "the spell pays its own MP");
        Assert.That(Player.HasStatus(1896), Is.True, "Recitation is untouched");
        Assert.That(Player.HasStatus(1918), Is.False, "no Catalyze");
    }

    // Finding 6a: Glare IV is a spell that costs no MP (cost type 0), so Thin Air neither pays for it
    // nor is it spent on it; the next costing spell still gets the waiver.
    [Test]
    public void ThinAirIsNotSpentByGlareIV()
    {
        const uint glareIV = 37009;
        Assert.That(SheetCost(glareIV), Is.Zero, "Glare IV costs no MP in the sheet");
        Playing(JobId.WhiteMage);
        Player.AddStatus(1217, 12f);
        Press(glareIV);
        Assert.That(Player.HasStatus(1217), Is.True, "Thin Air survives a 0-MP spell");
        Assert.That(Mana, Is.EqualTo(Max), "and the free spell costs nothing");
        Press(GlareIII);
        Assert.That(Mana, Is.EqualTo(Max), "the next costing spell is the one it pays for");
        Assert.That(Player.HasStatus(1217), Is.False, "and is spent there");
    }

    // Finding 6b: Freecure and Thin Air both up on Cure II: only Freecure (the spell's own waiver)
    // pays, and Thin Air is kept for the next spell that would cost MP.
    [Test]
    public void FreecurePaysForCureIIBeforeThinAirAndThinAirIsKept()
    {
        Playing(JobId.WhiteMage);
        Player.AddStatus(155, 15f);
        Player.AddStatus(1217, 12f);
        Press(CureII);
        Assert.That(Mana, Is.EqualTo(Max), "Cure II is free");
        Assert.That(Player.HasStatus(155), Is.False, "Freecure was spent");
        Assert.That(Player.HasStatus(1217), Is.True, "Thin Air was not stripped");
        Press(GlareIII);
        Assert.That(Mana, Is.EqualTo(Max), "Thin Air still pays for the next costing spell");
        Assert.That(Player.HasStatus(1217), Is.False, "and is spent there");
    }

    // Finding 6c: ShowMana writes MP to the battle chara on the press itself, not one frame later.
    [Test]
    public void AnActionWritesItsCostToTheClientAtOnce()
    {
        Playing(JobId.WhiteMage);
        Press(GlareIII);
        Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(Max - SheetCost(GlareIII)), "no tick needed for the bar to follow");
    }

    // Scholar: Recitation (1896) makes Adloquium, Succor and Concitation cost no MP.
    [TestCase(Adloquium)]
    [TestCase(186u)]     // Succor
    [TestCase(37013u)]   // Concitation
    public void RecitationWaivesAdloquiumSuccorAndConcitation(uint spell)
    {
        Playing(JobId.Scholar);
        Assert.That(SheetCost(spell), Is.EqualTo(900), "the spell costs 900 MP in the sheet");
        Player.AddStatus(1896, 15f);
        Press(spell);
        Assert.That(Mana, Is.EqualTo(Max), "Recitation pays for it");
        Assert.That(Player.HasStatus(1896), Is.False, "and is spent");
        Press(spell);
        Assert.That(Mana, Is.EqualTo(Max - 900), "the next one costs MP again");
    }

    [Test]
    public void RecitationDoesNotWaiveOtherSpells()
    {
        Playing(JobId.Scholar);
        Player.AddStatus(1896, 15f);
        Press(25859); // Glare III: a spell, but not one Recitation names
        Assert.That(Mana, Is.EqualTo(Max - SheetCost(25859)));
        Assert.That(Player.HasStatus(1896), Is.True, "Recitation is untouched by it");
    }

    // Paladin: Atonement restores 400 MP with the rest of its chain.
    [Test]
    public void AtonementRestores400()
    {
        Playing(JobId.Paladin);
        Press(HolySpirit);
        var spent = Mana;
        Press(16460);
        Assert.That(Mana, Is.EqualTo(spent + 400));
    }

    // Dark Knight: Stalwart Soul restores 600 MP only as a combo (after Unleash); Scarlet Delirium,
    // Comeuppance and Torcleaver each restore 200 MP.
    [Test]
    public void StalwartSoulRestores600OnlyAsACombo()
    {
        Playing(JobId.DarkKnight);
        Press(TheBlackestNight);
        var spent = Mana;
        Press(16468);
        Assert.That(Mana, Is.EqualTo(spent), "out of combo, no restore");
        PlayerCombo.Meikyo = 16468;
        Press(16468);
        Assert.That(Mana, Is.EqualTo(spent + 600));
    }

    [TestCase(36928u)] // Scarlet Delirium
    [TestCase(36929u)] // Comeuppance
    [TestCase(36930u)] // Torcleaver
    public void ScarletDeliriumComboRestores200Each(uint action)
    {
        Playing(JobId.DarkKnight);
        Press(TheBlackestNight);
        var spent = Mana;
        Press(action);
        Assert.That(Mana, Is.EqualTo(spent + 200));
    }

    // Astrologian: Astral Draw and Umbral Draw restore 20% of maximum MP.
    [TestCase(37017u)] // Astral Draw
    [TestCase(37018u)] // Umbral Draw
    public void AstralAndUmbralDrawRestore20PercentOfMaxMP(uint action)
    {
        Playing(JobId.Astrologian);
        for (var i = 0; i < 3; i++) Press(3610); // Benefic II: 700 MP each
        var spent = Mana;
        Assert.That(spent, Is.EqualTo(Max - 2100));
        Press(action);
        Assert.That(Mana, Is.EqualTo(spent + Max * 20 / 100));
    }

    // Sage: Druochole, Kerachole, Ixochole and Taurochole restore 7% of maximum MP.
    [TestCase(24296u)] // Druochole
    [TestCase(24298u)] // Kerachole
    [TestCase(24299u)] // Ixochole
    [TestCase(24303u)] // Taurochole
    public void AddersgallHealsRestore7PercentOfMaxMP(uint action)
    {
        Playing(JobId.Sage);
        for (var i = 0; i < 3; i++) Press(24283); // Dosis: 300 MP each
        var spent = Mana;
        Assert.That(spent, Is.EqualTo(Max - 900));
        Press(action);
        Assert.That(Mana, Is.EqualTo(spent + Max * 7 / 100));
    }

    // Dark Knight: Dark Arts (the gauge flag The Blackest Night sets) waives the 3,000 MP of the next
    // Edge or Flood of Shadow / Darkness, and JobActions' Darkside effect consumes it. The live
    // gauge isn't reachable headless, so the waiver predicate is checked on its own.
    [TestCase(16470u)] // Edge of Shadow
    [TestCase(16469u)] // Flood of Shadow
    [TestCase(16467u)] // Edge of Darkness
    [TestCase(16466u)] // Flood of Darkness
    public void DarkArtsWaivesTheNextEdgeOrFlood(uint action)
    {
        Assert.That(SheetCost(action), Is.EqualTo(3000), "Edge/Flood of Shadow cost 3,000 MP in the sheet");
        Assert.That(PlayerManaHandler.DarkArtsWaives(action, darkArts: true), Is.True);
        Assert.That(PlayerManaHandler.DarkArtsWaives(action, darkArts: false), Is.False);
        Playing(JobId.DarkKnight);
        Press(TheBlackestNight);
        var spent = Mana;
        Press(action);
        Assert.That(Mana, Is.EqualTo(spent - 3000), "no Dark Arts in the gauge: the MP is paid");
    }

    [Test]
    public void DarkArtsDoesNotWaiveAnythingElse()
    {
        Assert.That(PlayerManaHandler.DarkArtsWaives(7384, darkArts: true), Is.False, "Holy Spirit is not Edge/Flood");
        Assert.That(PlayerManaHandler.DarkArtsWaives(TheBlackestNight, darkArts: true), Is.False);
        Assert.That(PlayerManaHandler.DarkArtsWaives(16470, darkArts: true), Is.True);
    }

    private class FakePlayerState : DispatchProxy
    {
        public uint Job { get; set; }
        public short Level { get; set; } = 100;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
            => method?.Name switch
            {
                "get_ClassJob" => new RowRef<ClassJob>(null!, Job, null),
                "get_Level" => Level,
                _ => null,
            };
    }

    [TestCase(true, 2000)]
    [TestCase(false, 10000)]
    public void DeathTakesTheMPAndARaiseGivesSomeBack(bool raised, int after)
    {
        Playing(JobId.Paladin);
        game.GodMode = false;
        Tick();
        Player.Die(SimCharacterDeathExtensions.Environment, "test");
        Tick();
        Assert.That(Mana, Is.Zero);
        Assert.That(fake.BattleCharas.Player.Mana, Is.Zero, "the bar too");
        if (raised) Player.GetUp(Player.Position); else Player.ClearRunState();
        Assert.That(Player.Dead, Is.False);
        Tick();
        Assert.That(Mana, Is.EqualTo(after));
    }

    // -- just raised --

    [TestCase(false)]
    [TestCase(true)]
    public void ARaisedPlayerCantBeHurtUntilTheyDoAnything(bool cast)
    {
        const uint sprint = 3;
        game.GodMode = false;
        Player.AddStatus(PartyRaises.Transcendent, 5f);
        Assert.That(Mitigation.Effective([PartyRaises.Transcendent], default), Is.EqualTo(1f), "all of it");
        var pressed = new TranscendentHandler();
        if (cast) pressed.OnCastStart(ActionType.Action, HolySpirit); else pressed.OnAction(ActionType.Action, sprint);
        Assert.That(Player.HasStatus(PartyRaises.Transcendent), Is.False);
    }
}
