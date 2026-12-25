using System;
using System.Linq;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public sealed class FruP5SettingsWindow
{
    private readonly FruP5FulgentBladeSettingsWindow[] fulgentBlade
        = Enumerable.Range(0, FruP5State.FulgentBlades).Select(_ => new FruP5FulgentBladeSettingsWindow()).ToArray();
    private readonly FruP5ParadiseRegainedSettingsWindow[] paradiseRegained
        = Enumerable.Range(0, FruP5State.ParadisesRegained).Select(_ => new FruP5ParadiseRegainedSettingsWindow()).ToArray();

    public FruP5StateOverrides Overrides { get; }

    public FruP5SettingsWindow()
        => Overrides = new()
        {
            FulgentBlade = fulgentBlade.Select(w => w.Overrides).ToList(),
            ParadiseRegained = paradiseRegained.Select(w => w.Overrides).ToList(),
        };

    public void Draw()
    {
        for (var i = 0; i < FruP5State.FulgentBlades; i++)
        {
            Section($"Fulgent Blade {i + 1}", fulgentBlade[i].Draw);
            if (i < FruP5State.ParadisesRegained) Section($"Paradise Regained {i + 1}", paradiseRegained[i].Draw);
        }
    }

    private static void Section(string name, Action draw)
    {
        if (!ImGui.TreeNode($"{name}##frup5full")) return;
        ImGui.PushID(name);
        draw();
        ImGui.PopID();
        ImGui.TreePop();
    }
}
