using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P2Usurper;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

//   73.05 Hallowed Ray, a line from (0,0) through its target; the party lines up south.
//   78.56 it hits.
//  187.12 Swelling Frost pushes everyone 10y from (0,0) and freezes them.
public class FruP2FullScenarioTests
{
    private static NegativeRun<FruP2FullScenario> FullPhase(PartyRole player, Action<FruP2StateOverrides>? tweak = null)
        => Negative<FruP2FullScenario>(player).Overrides<FruP2StateOverrides>(o => tweak?.Invoke(o));

    [Test]
    public void TakingHallowedRayAloneDies()
        => FullPhase(MainTank, o => o.HallowedRayTarget = MainTank)
            .TeleportAt(78.3f, to: new(0, -6))
            .ShouldKill(ActionId.HallowedRay, MainTank);

    [Test]
    public void StandingFarOutForSwellingFrostHitsTheWall()
        => FullPhase(CasterDps)
            .TeleportAt(186.8f, to: new(0, 11))
            .ShouldKill(TheEnvironment, CasterDps)
            .ShouldKillNoOneElse();

    [Test]
    public void MirrorMirrorKeepsItsClockInTheFullPhase()
        => FullPhase(CasterDps, o =>
            {
                o.MirrorMirror.BlueOctant = 0;
                o.MirrorMirror.RedPattern = 2;
            })
            .TeleportAt(MirrorMirrorStart + 31.7f, to: new(-14, 0))
            .ShouldKill(ActionId.ReflectedScytheKickRed, CasterDps);

    private const float MirrorMirrorStart = 79.74f;
}
