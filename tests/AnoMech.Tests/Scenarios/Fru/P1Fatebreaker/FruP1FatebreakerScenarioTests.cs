using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned: the opener in fire, Utopian Sky in fire on the tanks with N/S safe, the image's cones in lightning.
//
//   12.11 a cone from (0,0) at each player on their clock spot: MT N, C NE, OT E, M2 SE, SH S, M1 SW, RH W, R NW.
//   14.17 the same cones again; the party stands 22.5° off them.
//   14.19 pairs: MT+R NNW, OT+C ENE, SH+M2 SSE, RH+M1 WSW.
//   16.22 the cones turned 22.5° clockwise, 18.28 turned 45°.
//   21.94 Powder Mark Trail on MT; 38.06 it explodes with MT (1,-18.8) and OT (13.2,-13.5) nearest.
//   46.95 Blasting Zone, 16y wide, along every line but N/S.
//   47.74 stacks on MT with RH M1 R at (0,-13.5), on OT with SH M2 C at (0,13.5).
//         Spreads instead: MT (0,-13), RH (0,-19.4), M1 (5.8,-18.5), R (-5.8,-18.5), G2 mirrored south.
//   54.02 cones from the image at (0,0), again on the clock spots; 56.08, 58.13 and 60.19 repeat them.
public class FruP1FatebreakerScenarioTests
{
    private static NegativeRun<FruP1FatebreakerScenario> Fatebreaker(PartyRole player, Action<FruP1FatebreakerStateOverrides>? tweak = null)
        => Negative<FruP1FatebreakerScenario>(player)
            .Overrides<FruP1FatebreakerStateOverrides>(o =>
            {
                o.OpenerPairs = true;
                o.UtopianStacks = true;
                o.StacksOnTanks = true;
                o.SafeLine = 0;
                o.ImagePairs = false;
                tweak?.Invoke(o);
            });

    [Test]
    public void BaitingOnTopOfAnotherPlayerKillsBoth()
        => Fatebreaker(OffTank)
            .TeleportAt(11.9f, to: new(0, -6.8f))
            .ShouldKill(ActionId.CyclonicBreakBait, MainTank, OffTank);

    [TestCase(13.9f, 0f, -7f)]
    [TestCase(16f, 2.7f, -6.5f)]
    [TestCase(18.1f, 0f, -7f)]
    public void StandingInRepeatedConeDies(float at, float x, float z)
        => Fatebreaker(MainTank)
            .TeleportAt(at, to: new(x, z))
            .ShouldKill(ActionId.CyclonicBreakRepeat, MainTank);

    [Test]
    public void LeavingYourPairKillsYourPartner()
        => Fatebreaker(RegenHealer)
            .TeleportAt(14.1f, to: new(-16.6f, 6.9f))
            .ShouldKill(ActionId.Sinsmoke, MeleeDpsA);

    [Test]
    public void ClumpedSpreadDies()
        => Fatebreaker(RegenHealer, o => o.OpenerPairs = false)
            .TeleportAt(14.1f, to: new(-6.5f, 2.7f))
            .ShouldKill(ActionId.Sinsmite, RegenHealer, MeleeDpsA);

    // The bot counts as mitigated enough; FruTankMitigationTests has what a human needs.
    [Test]
    public void AnUnmitigatedTankWithTheOtherDiesToBurnMark()
        => Fatebreaker(OffTank)
            .WithMitigationChecks()
            .WithoutRealHealth()
            .TeleportAt(37.9f, to: new(4f, -18.8f))
            .ShouldKill(ActionId.BurnMark, OffTank);

    [Test]
    public void NonTankNearestTheMarkDies()
        => Fatebreaker(MeleeDpsA)
            .TeleportAt(37.9f, to: new(3f, -8.3f))
            .ShouldKill(ActionId.BurnMark, MeleeDpsA);

    [TestCase(-13.5f, 0f)]
    [TestCase(9.5f, 9.5f)]
    [TestCase(0f, 0f)]
    public void StandingOffTheSafeLineDies(float x, float z)
        => Fatebreaker(RegenHealer)
            .TeleportAt(46.8f, to: new(x, z))
            .ShouldKill(ActionId.BlastingZone, RegenHealer);

    // Player ticket 275175: Utopian Sky had no fog.
    [Test]
    public void FogComesInForUtopianSkyAndClearsAgain()
    {
        var at = new Dictionary<float, string>();
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 50f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                foreach (var time in new[] { 30f, 40f, 49.5f })
                    if (p.Crossed(time)) at[time] = ((FakeBattleCharas)AnoMech.Core.Native.Interfaces.Natives.BattleCharas).Timeline.Rows.Last(r => r["kind"] == "weather")["id"];
            },
        });
        Assert.That(at.OrderBy(w => w.Key).Select(w => w.Value), Is.EqualTo(new[] { "2", "4", "2" }));
    }

    [Test]
    public void ShortUtopianStackDies()
        => Fatebreaker(RegenHealer)
            .TeleportAt(47.6f, to: new(-13.5f, 0))
            .ShouldKill(ActionId.SinboundFire, MainTank, MeleeDpsA, PhysRangedDps);

    [Test]
    public void ClumpedUtopianSpreadDies()
        => Fatebreaker(RegenHealer, o => o.UtopianStacks = false)
            .TeleportAt(47.6f, to: new(0, -14f))
            .ShouldKill(ActionId.SinboundThunder, RegenHealer, MainTank);

    [Test]
    public void StandingInTheImagesRepeatedConeDies()
        => Fatebreaker(MainTank)
            .TeleportAt(56f, to: new(0, -6.4f))
            .ShouldKill(ActionId.CyclonicBreakRepeat, MainTank);
}
