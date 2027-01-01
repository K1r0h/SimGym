using AnoMech.Core.Game.Ai;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

// What the standard party's bots press in P4, by the same mit sheet as FruP2Mitigation. So far only for what P3's numbers
// already reach: Crystallize Time's stack and eruption, on that mechanic's own clock.
internal static class FruP4Mitigation
{
    private const uint Temperance = 16536, MedicaIII = 37010, Plenary = 7433;
    private const uint Concitation = 37013, Expedient = 25868, Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] CrystallizeTime =
    [
        new(10.5f, JobId.Scholar, Concitation),
        new(12.5f, JobId.WhiteMage, Plenary),
        new(13f, JobId.Scholar, Recitation),
        new(13.3f, JobId.Scholar, Adloquium),
        new(13.9f, JobId.Scholar, DeploymentTactics),
        new(14f, JobId.WhiteMage, MedicaIII),
        new(20f, JobId.WhiteMage, Temperance),
        new(21f, JobId.Scholar, Expedient),
        new(26.5f, JobId.Scholar, Concitation),
    ];

    public static void ScheduleCrystallizeTime(FruP4Stage stage)
        => BotMitigation.Schedule(stage.World, 0f, CrystallizeTime, () => stage.Oracle, () => stage.OracleHold.Tank);
}
