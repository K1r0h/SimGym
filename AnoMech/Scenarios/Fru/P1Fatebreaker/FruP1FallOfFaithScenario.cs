namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// From the Burnished Glory before it: cactbot calls the tethers only once it has seen one.
public sealed class FruP1FallOfFaithScenario()
    : FruP1Scenario("Fall of Faith", FruP1Parts.BurnishedGlory | FruP1Parts.FallOfFaith, startsAt: 78f);
