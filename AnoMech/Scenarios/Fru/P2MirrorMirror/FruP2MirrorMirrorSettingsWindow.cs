using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P2MirrorMirror;

public sealed class FruP2MirrorMirrorSettingsWindow
{
    public FruP2MirrorMirrorStateOverrides Overrides { get; } = new();

    private static readonly string[] OctantLabels = ["Random", "N", "NE", "E", "SE", "S", "SW", "W", "NW"];
    private static readonly string[] RedLabels =
        ["Random", .. FruP2MirrorMirrorState.RedPatterns.Select(p => $"{p.First * 45}° and {p.Second * 45}°")];

    public void Draw()
    {
        if (ImGui.Button("Auto##mmauto")) ResetAll();
        if (SettingsGrid.Begin("##frup2mirrormirror"))
        {
            SettingsGrid.FightOnlyNote();
            ComboRow("Blue mirror:", "##mmblue", OctantLabels, Overrides.BlueOctant, v => Overrides.BlueOctant = v);
            ComboRow("Red mirrors, clockwise from blue:", "##mmred", RedLabels, Overrides.RedPattern, v => Overrides.RedPattern = v);
            DrawBanish();
            SettingsGrid.End();
        }
    }

    private void ResetAll()
    {
        Overrides.BlueOctant = null;
        Overrides.RedPattern = null;
        Overrides.Pairs = null;
    }

    private static void ComboRow(string label, string id, string[] labels, int? value, Action<int?> set)
    {
        SettingsGrid.Row(label);
        var selected = (value ?? -1) + 1;
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo(id, ref selected, labels, labels.Length))
            set(selected == 0 ? null : selected - 1);
    }

    private void DrawBanish()
    {
        var v = Overrides.Pairs;
        SettingsGrid.Row("Banish III:");
        if (ImGui.RadioButton("Auto##mmbanish", v == null)) Overrides.Pairs = null;
        ImGui.SameLine();
        if (ImGui.RadioButton("Pairs##mmbanish", v == true)) Overrides.Pairs = true;
        ImGui.SameLine();
        if (ImGui.RadioButton("Spread##mmbanish", v == false)) Overrides.Pairs = false;
    }
}
