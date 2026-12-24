using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerSettingsWindow(FruP1Parts parts)
{
    public FruP1FatebreakerStateOverrides Overrides { get; } = new();

    private static readonly string[] SafeLineLabels = ["Random", "N/S", "NE/SW", "E/W", "SE/NW"];
    private static readonly string[] PlayerTetherLabels = ["Random", "None", "Long", "Short"];
    private static readonly string[] FaithTetherLabels = ["Random", "None", "First", "Second", "Third", "Fourth"];
    private static readonly string[] SoakPatternLabels = ["Random", .. FruP1FatebreakerState.SoakPatterns.Select(soakers => string.Join("-", soakers))];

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
            if (parts.HasFlag(FruP1Parts.FallOfFaith)) DrawFallOfFaith();
            if (parts.HasFlag(FruP1Parts.Towers)) DrawTowers();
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

    private void DrawFallOfFaith()
    {
        ChoiceRow("First tether:", "##fbfaith1", "Fire", "Lightning", Overrides.FaithFire1, v => Overrides.FaithFire1 = v);
        ChoiceRow("Second tether:", "##fbfaith2", "Fire", "Lightning", Overrides.FaithFire2, v => Overrides.FaithFire2 = v);
        ChoiceRow("Third tether:", "##fbfaith3", "Fire", "Lightning", Overrides.FaithFire3, v => Overrides.FaithFire3 = v);
        ChoiceRow("Fourth tether:", "##fbfaith4", "Fire", "Lightning", Overrides.FaithFire4, v => Overrides.FaithFire4 = v);
        Overrides.PlayerFaithTether = (FruP1PlayerFaithTether?)ComboRow("Faith tether on you:", "##fbfaithyou", FaithTetherLabels, (int?)Overrides.PlayerFaithTether);
    }

    private void DrawTowers()
    {
        ChoiceRow("Line before towers:", "##fbline", "Fire (knockback)", "Lightning (out)", Overrides.TowersKnockback, v => Overrides.TowersKnockback = v);
        ChoiceRow("Tower side:", "##fbtowerside", "East", "West", Overrides.TowersEast, v => Overrides.TowersEast = v);
        Overrides.SoakPattern = ComboRow("Soakers, north to south:", "##fbsoak", SoakPatternLabels, Overrides.SoakPattern);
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
        Overrides.FaithFire1 = null;
        Overrides.FaithFire2 = null;
        Overrides.FaithFire3 = null;
        Overrides.FaithFire4 = null;
        Overrides.PlayerFaithTether = null;
        Overrides.TowersKnockback = null;
        Overrides.TowersEast = null;
        Overrides.SoakPattern = null;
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
