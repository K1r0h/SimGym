using System;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

public sealed class FruP4SettingsWindow
{
    private readonly FruP4DarklitDragonsongSettingsWindow darklit = new() { ShowsAkhMorn = false };
    private readonly FruP4CrystallizeTimeSettingsWindow crystallize = new() { ShowsAkhMorn = false };

    public FruP4StateOverrides Overrides { get; }

    public FruP4SettingsWindow()
        => Overrides = new() { Darklit = darklit.Overrides, Crystallize = crystallize.Overrides };

    public void Draw()
    {
        if (SettingsGrid.Begin("##frup4akhmorn"))
        {
            Overrides.SixTwoAkhMorn = FruP4AkhMorn.DrawChoice(Overrides.SixTwoAkhMorn);
            SettingsGrid.End();
        }
        Section("Darklit Dragonsong", darklit.Draw);
        Section("Crystallize Time", crystallize.Draw);
    }

    private static void Section(string name, Action draw)
    {
        if (!ImGui.TreeNode($"{name}##frup4full")) return;
        ImGui.PushID(name);
        draw();
        ImGui.PopID();
        ImGui.TreePop();
    }
}
