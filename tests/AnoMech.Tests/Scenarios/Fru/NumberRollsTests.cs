using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

public class NumberRollsTests
{
    // The bots' plan leaves room for bad rolls. ScenarioRun installs its own fakes, so the rolls go on once it is up.
    [Test]
    public void TheBotsClearP1WhateverTheRolls([Values(0, 2)] int strat, [Range(1, 12)] int seed)
    {
        try
        {
            var run = ScenarioRun.Execute(typeof(FruP1FullScenario), strat, seed, new ScenarioRunOptions
            {
                PlayerRole = PartyRole.MeleeDpsA,
                WriteArtifactsOnFailure = false,
                Probe = _ => NumberRolls.Enabled = true,
            });
            Assert.That(run.Passed, Is.True, run.ToString);
        }
        finally { NumberRolls.Enabled = false; }
    }
}
