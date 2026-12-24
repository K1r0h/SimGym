using System;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerSettingsWindow
{
    public FruP1FatebreakerStateOverrides Overrides { get; } = new();

    private static readonly string[] SafeLineLabels = ["Random", "N/S", "NE/SW", "E/W", "SE/NW"];

    public void Draw()
    {
        if (ImGui.Button("Auto")) ResetAll();
        if (SettingsGrid.Begin("##frup1fatebreaker"))
        {
            SettingsGrid.FightOnlyNote();
            ChoiceRow("Cyclonic Break:", "##fbopener", "Fire (pairs)", "Lightning (spread)", Overrides.OpenerPairs, v => Overrides.OpenerPairs = v);
            ChoiceRow("Utopian Sky:", "##fbutopian", "Fire (stacks)", "Lightning (spread)", Overrides.UtopianStacks, v => Overrides.UtopianStacks = v);
            ChoiceRow("Stacks on:", "##fbstacks", "Tanks", "Healers", Overrides.StacksOnTanks, v => Overrides.StacksOnTanks = v);
            SafeLineRow();
            ChoiceRow("Image's Cyclonic Break:", "##fbimage", "Fire (pairs)", "Lightning (spread)", Overrides.ImagePairs, v => Overrides.ImagePairs = v);
            SettingsGrid.End();
        }
    }

    private void ResetAll()
    {
        Overrides.OpenerPairs = null;
        Overrides.UtopianStacks = null;
        Overrides.StacksOnTanks = null;
        Overrides.SafeLine = null;
        Overrides.ImagePairs = null;
    }

    private void SafeLineRow()
    {
        SettingsGrid.Row("Safe line:");
        var selected = (Overrides.SafeLine ?? -1) + 1;
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo("##fbsafe", ref selected, SafeLineLabels, SafeLineLabels.Length))
            Overrides.SafeLine = selected == 0 ? null : selected - 1;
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
