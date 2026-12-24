namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// From the image's Cyclonic Break, whose last cones overlap the first lines.
public sealed class FruP1TurnOfTheHeavensScenario()
    : FruP1Scenario("Turn of the Heavens", FruP1Parts.ImageCyclonicBreak | FruP1Parts.TurnOfTheHeavens | FruP1Parts.BurnishedGlory, startsAt: 43f);
