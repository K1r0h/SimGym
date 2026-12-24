using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P2MirrorMirror;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned: the blue mirror north, the reds south (melee) and west (ranged), Banish as pairs.
//
//   21.88 Scythe Kick from (0,8.4) and Reflected Scythe Kick from (0,-20): safe within 4y of either.
//   22.89 House of Light on the four nearest the Usurper and the four nearest the blue mirror.
//   31.93 Reflected Scythe Kick from (0,20) and (-20,0).
//   32.81 House of Light on the four nearest each red mirror.
//   38.40 Banish III on the four DPS, pairs in front of each red mirror.
public class FruP2MirrorMirrorScenarioTests
{
    private static NegativeRun<FruP2MirrorMirrorScenario> MirrorMirror(PartyRole player, bool pairs = true)
        => Negative<FruP2MirrorMirrorScenario>(player)
            .Overrides<FruP2MirrorMirrorStateOverrides>(o =>
            {
                o.BlueOctant = 0;
                o.RedPattern = 2;
                o.Pairs = pairs;
            });

    [Test]
    public void StandingOffTheUsurperDiesToHerKick()
        => MirrorMirror(MeleeDpsA)
            .TeleportAt(21.7f, to: new(6, 8.4f))
            .ShouldKill(ActionId.ScytheKick, MeleeDpsA);

    [Test]
    public void StandingOffTheBlueMirrorDiesToItsKick()
        => MirrorMirror(CasterDps)
            .TeleportAt(22f, to: new(0, -14))
            .ShouldKill(ActionId.ReflectedScytheKickBlue, CasterDps);

    [Test]
    public void StandingOffTheRedMirrorsDiesToTheirKick()
        => MirrorMirror(CasterDps)
            .TeleportAt(31.7f, to: new(-14, 0))
            .ShouldKill(ActionId.ReflectedScytheKickRed, CasterDps);

    [Test]
    public void TwoFirstBaitsOnOneLineDie()
        => MirrorMirror(CasterDps)
            .TeleportAt(22.7f, to: new(2.6f, -19.2f))
            .ShouldKill(ActionId.HouseOfLightDiamondDust, CasterDps, ShieldHealer);

    [Test]
    public void TwoSecondBaitsOnOneLineDie()
        => MirrorMirror(MeleeDpsA)
            .TeleportAt(32.6f, to: new(0, 17.2f))
            .ShouldKill(ActionId.HouseOfLightDiamondDust, MeleeDpsA, MeleeDpsB);

    [Test]
    public void LeavingYourPartnerForBanishKillsBoth()
        => MirrorMirror(MainTank)
            .TeleportAt(38.2f, to: new(0, 0))
            .ShouldKill(ActionId.BanishPairs, MeleeDpsA);

    [Test]
    public void StackingForTheSpreadBanishDies()
        => MirrorMirror(MainTank, pairs: false)
            .MoveBotAt(38.2f, MeleeDpsA, to: new(-5, 0))
            .TeleportAt(38.2f, to: new(-5, 0))
            .ShouldKill(ActionId.BanishSpread, MainTank, MeleeDpsA);

    [TestCaseSource(nameof(AllMirrors))]
    public void RedMirrorsAreAQuarterTurnApartAndNeverOnTheBlueOne(int blue, int pattern)
    {
        var state = new FruP2MirrorMirrorState(new AnoMech.Scenarios.Rng(1), new() { BlueOctant = blue, RedPattern = pattern });
        var reds = state.RedOctants;
        Assert.Multiple(() =>
        {
            Assert.That(reds, Does.Not.Contain(blue));
            Assert.That((reds[1] - reds[0] + 8) % 8, Is.EqualTo(2));
            Assert.That(Vector3.Distance(FruP2MirrorMirrorState.Mirror(reds[0]), FruP2MirrorMirrorState.Mirror(reds[1])), Is.EqualTo(28.28f).Within(0.01f));
        });
    }

    private static IEnumerable<TestCaseData> AllMirrors()
        => from blue in Enumerable.Range(0, 8)
           from pattern in Enumerable.Range(0, FruP2MirrorMirrorState.RedPatterns.Count)
           select new TestCaseData(blue, pattern);
}
