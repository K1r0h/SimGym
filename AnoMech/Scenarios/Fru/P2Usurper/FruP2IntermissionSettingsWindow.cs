using Dalamud.Bindings.ImGui;
using static AnoMech.Scenarios.Fru.P2Usurper.FruP2IntermissionState;

namespace AnoMech.Scenarios.Fru.P2Usurper;

public sealed class FruP2IntermissionSettingsWindow
{
    public FruP2IntermissionStateOverrides Overrides { get; } = new();

    public void Draw()
    {
        if (!SettingsGrid.Begin("##frup2intermission")) return;
        SettingsGrid.FightOnlyNote();
        SettingsGrid.Row("Crystals of light fall:");
        var v = Overrides.LightFallsAt;
        if (ImGui.RadioButton("Auto##imfall", v == null)) Overrides.LightFallsAt = null;
        ImGui.SameLine();
        if (ImGui.RadioButton("Before the rays##imfall", v == EarliestFall)) Overrides.LightFallsAt = EarliestFall;
        ImGui.SameLine();
        if (ImGui.RadioButton("After two rays##imfall", v == LatestFall)) Overrides.LightFallsAt = LatestFall;
        SettingsGrid.End();
    }
}
