using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P2Usurper;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

//   18.19 Swelling Frost freezes everyone where the push leaves them.
//   46.87 the crystals of darkness aim at whoever is nearest, every 5.38s; it lands 3.3s later.
//   47.90 the crystals of light drop a storm on whoever is nearest, every 3.32s; it lands 3.3s later.
//   57.96 Hiemal Ray on the four tethered players, then every 2.07s; a puddle stays where it hit.
public class FruP2IntermissionScenarioTests
{
    private static NegativeRun<FruP2IntermissionScenario> Intermission(PartyRole player)
        => Negative<FruP2IntermissionScenario>(player)
            .Overrides<FruP2IntermissionStateOverrides>(o => o.LightFallsAt = FruP2IntermissionState.LatestFall);

    [Test]
    public void StayingInYourOwnConeDies()
        => Intermission(CasterDps)
            .FreezeAt(46.9f)
            .ShouldKill(ActionId.SinboundBlizzard, CasterDps);

    [Test]
    public void StayingInYourOwnStormDies()
        => Intermission(MainTank)
            .FreezeAt(47.95f)
            .ShouldKill(ActionId.HiemalStorm, MainTank);

    [Test]
    public void StayingInTheRaysPuddleBleedsOut()
        => Intermission(MainTank)
            .TeleportAt(60.1f, to: new(-4.2f, -16f))
            .TeleportAt(60.8f, to: new(0, 3))
            .ShouldDieOfStatus(StatusId.Bleeding, MainTank);

    [Test]
    public void EveryoneIsFrozenAfterThePushAndThawsBeforeTheCrystals()
    {
        var frozen = new List<int>();
        ScenarioRun.Execute(typeof(FruP2IntermissionScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 36f,
            Probe = p =>
            {
                if (p.Crossed(25f) || p.Crossed(35.5f))
                    frozen.Add(p.World.Party.ActiveMembers().Count(m => m.HasStatus(StatusId.DeepFreeze)));
            },
        });
        Assert.That(frozen, Is.EqualTo(new[] { 8, 0 }));
    }
}
