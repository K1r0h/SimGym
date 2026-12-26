using AnoMech.Core.Game.Party;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

// Who gets which duty, for a host.
public sealed class FruP2LightRampantSeats(FruP2LightRampantStateOverrides overrides)
{
    // Which seat the rows are showing. UI state only; never broadcast.
    private PartyRole editingSeat = PartyRole.MainTank;

    public void Draw()
    {
        if (ImGui.Button("Auto")) overrides.Duty.Clear();
        if (SettingsGrid.Begin("##frup2lightrampantplayers"))
        {
            editingSeat = SettingsGrid.SeatRow("##lrseat", editingSeat);
            DrawDuty();
            SettingsGrid.ForcedRecapRow("Duties set:", overrides.Duty);
            SettingsGrid.End();
        }
        SettingsGrid.ConflictRows(overrides.Validate());
    }

    private void DrawDuty()
    {
        var v = overrides.Duty.Effective(editingSeat);
        SettingsGrid.PlayerRow("duty:");
        if (ImGui.RadioButton("Auto##lrduty", v == null)) overrides.Duty.Set(editingSeat, null);
        ImGui.SameLine();
        if (ImGui.RadioButton("Tether##lrduty", v == LightRampantDuty.Tether)) overrides.Duty.Set(editingSeat, LightRampantDuty.Tether);
        ImGui.SameLine();
        if (ImGui.RadioButton("Bait##lrduty", v == LightRampantDuty.Bait)) overrides.Duty.Set(editingSeat, LightRampantDuty.Bait);
    }
}
