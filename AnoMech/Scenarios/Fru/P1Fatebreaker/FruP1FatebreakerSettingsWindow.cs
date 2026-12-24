using System;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerSettingsWindow(FruP1Parts parts)
{
    public FruP1FatebreakerStateOverrides Overrides { get; } = new();

    private static readonly string[] SafeLineLabels = ["Random", "N/S", "NE/SW", "E/W", "SE/NW"];
    private static readonly string[] PlayerTetherLabels = ["Random", "None", "Long", "Short"];

    public void Draw()
    {
        if (ImGui.Button("Auto")) ResetAll();
        if (SettingsGrid.Begin("##frup1fatebreaker"))
        {
            SettingsGrid.FightOnlyNote();
            if (parts.HasFlag(FruP1Parts.Opener)) ChoiceRow("Cyclonic Break:", "##fbopener", "Fire (pairs)", "Lightning (spread)", Overrides.OpenerPairs, v => Overrides.OpenerPairs = v);
            if (parts.HasFlag(FruP1Parts.UtopianSky)) DrawUtopianSky();
            if (parts.HasFlag(FruP1Parts.ImageCyclonicBreak)) ChoiceRow("Image's Cyclonic Break:", "##fbimage", "Fire (pairs)", "Lightning (spread)", Overrides.ImagePairs, v => Overrides.ImagePairs = v);
            if (parts.HasFlag(FruP1Parts.TurnOfTheHeavens)) DrawTurnOfTheHeavens();
            SettingsGrid.End();
        }
    }

    private void DrawUtopianSky()
    {
        ChoiceRow("Utopian Sky:", "##fbutopian", "Fire (stacks)", "Lightning (spread)", Overrides.UtopianStacks, v => Overrides.UtopianStacks = v);
        ChoiceRow("Stacks on:", "##fbstacks", "Tanks", "Healers", Overrides.StacksOnTanks, v => Overrides.StacksOnTanks = v);
        Overrides.SafeLine = ComboRow("Safe line:", "##fbsafe", SafeLineLabels, Overrides.SafeLine);
    }

    private void DrawTurnOfTheHeavens()
    {
        ChoiceRow("Turn of the Heavens:", "##fbturn", "Fire (lightning safe)", "Lightning (fire safe)", Overrides.TurnFire, v => Overrides.TurnFire = v);
        ChoiceRow("Safe side:", "##fbside", "West", "East", Overrides.SafeSideWest, v => Overrides.SafeSideWest = v);
        Overrides.PlayerTether = (FruP1PlayerTether?)ComboRow("Tether on you:", "##fbtether", PlayerTetherLabels, (int?)Overrides.PlayerTether);
    }

    private void ResetAll()
    {
        Overrides.OpenerPairs = null;
        Overrides.UtopianStacks = null;
        Overrides.StacksOnTanks = null;
        Overrides.SafeLine = null;
        Overrides.ImagePairs = null;
        Overrides.TurnFire = null;
        Overrides.SafeSideWest = null;
        Overrides.PlayerTether = null;
    }

    private static int? ComboRow(string label, string id, string[] labels, int? value)
    {
        SettingsGrid.Row(label);
        var selected = (value ?? -1) + 1;
        SettingsGrid.ItemWidth(140);
        ImGui.Combo(id, ref selected, labels, labels.Length);
        return selected == 0 ? null : selected - 1;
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
