using System;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P3Oracle;

public sealed class FruP3SettingsWindow
{
    private readonly FruP3UltimateRelativitySettingsWindow ultimateRelativity = new();
    private readonly FruP3ApocalypseSettingsWindow apocalypse = new();

    public FruP3StateOverrides Overrides { get; }

    public FruP3SettingsWindow()
        => Overrides = new() { UltimateRelativity = ultimateRelativity.Overrides, Apocalypse = apocalypse.Overrides };

    public void Draw()
    {
        Section("Ultimate Relativity", ultimateRelativity.Draw);
        Section("Apocalypse", apocalypse.Draw);
    }

    private static void Section(string name, Action draw)
    {
        if (!ImGui.TreeNode($"{name}##frup3full")) return;
        ImGui.PushID(name);
        draw();
        ImGui.PopID();
        ImGui.TreePop();
    }
}
