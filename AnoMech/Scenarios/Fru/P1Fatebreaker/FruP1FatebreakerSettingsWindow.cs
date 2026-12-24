using System;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerSettingsWindow
{
    public FruP1FatebreakerStateOverrides Overrides { get; } = new();

    public void Draw()
    {
        if (ImGui.Button("Auto")) ResetAll();
        if (SettingsGrid.Begin("##frup1fatebreaker"))
        {
            SettingsGrid.FightOnlyNote();
            ChoiceRow("Cyclonic Break:", "##fbopener", "Fire (pairs)", "Lightning (spread)", Overrides.OpenerPairs, v => Overrides.OpenerPairs = v);
            SettingsGrid.End();
        }
    }

    private void ResetAll()
    {
        Overrides.OpenerPairs = null;
    }

    private static void ChoiceRow(string label, string id, string yes, string no, bool? value, Action<bool?> set)
    {
        SettingsGrid.Row(label);
        if (ImGui.RadioButton($"Auto{id}", value == null)) set(null);
        ImGui.SameLine();
        if (ImGui.RadioButton($"{yes}{id}", value == true)) set(true);
        ImGui.SameLine();
        if (ImGui.RadioButton($"{no}{id}", value == false)) set(false);
    }
}
