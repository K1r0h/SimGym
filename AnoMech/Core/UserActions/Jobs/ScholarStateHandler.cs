using AnoMech.Core.Native.Implementations;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// How long Seraph stays, which the client's gauge counts down and which decides whose version of a faerie order it is
// (SupportEffects.Fairy). The Aetherflow and Faerie Gauges are in the JobActions data table.
internal sealed unsafe class ScholarStateHandler : IUserActionHandler
{
    private const uint SummonSeraph = 16545;
    private const float SeraphSeconds = 22f;

    private static float seraphLeft;

    public static bool SeraphIsOut => seraphLeft > 0f;

    public void OnScenarioStart() => seraphLeft = 0f;
    public void OnDeath() => seraphLeft = 0f;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || actionId != SummonSeraph || PlayerJob.Current != JobId.Scholar) return;
        seraphLeft = SeraphSeconds;
        Show();
    }

    public void OnTick(float deltaSeconds)
    {
        if (seraphLeft <= 0f) return;
        seraphLeft = System.MathF.Max(0f, seraphLeft - deltaSeconds);
        if (PlayerJob.Current == JobId.Scholar) Show();
    }

    // UNVERIFIED in game: that the client reads its Seraph buttons off this timer and not off the pet.
    private static void Show()
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) edit.Gauge->Scholar.SeraphTimer = (short)(seraphLeft * 1000f);
    }
}
