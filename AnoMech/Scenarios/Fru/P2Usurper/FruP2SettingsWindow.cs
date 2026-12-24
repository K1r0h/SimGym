using System;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2MirrorMirror;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P2Usurper;

public sealed class FruP2SettingsWindow
{
    private readonly FruP2DiamondDustSettingsWindow diamondDust = new();
    private readonly FruP2MirrorMirrorSettingsWindow mirrorMirror = new();
    private readonly FruP2LightRampantSettingsWindow lightRampant = new();
    private readonly FruP2IntermissionSettingsWindow intermission = new();

    public FruP2StateOverrides Overrides { get; }

    private static readonly string[] TargetLabels = ["Random", .. Enum.GetNames<PartyRole>()];

    public FruP2SettingsWindow()
    {
        lightRampant.Overrides.SupportPairs = false;
        Overrides = new()
        {
            DiamondDust = diamondDust.Overrides,
            MirrorMirror = mirrorMirror.Overrides,
            LightRampant = lightRampant.Overrides,
            Intermission = intermission.Overrides,
        };
    }

    public void Draw()
    {
        Section("Diamond Dust", diamondDust.Draw);
        Section("Hallowed Ray", DrawHallowedRay);
        Section("Mirror, Mirror", mirrorMirror.Draw);
        Section("Light Rampant", lightRampant.Draw);
        Section("Intermission", intermission.Draw);
    }

    private static void Section(string name, Action draw)
    {
        if (!ImGui.TreeNode($"{name}##frup2full")) return;
        ImGui.PushID(name);
        draw();
        ImGui.PopID();
        ImGui.TreePop();
    }

    private void DrawHallowedRay()
    {
        if (!SettingsGrid.Begin("##frup2ray")) return;
        SettingsGrid.Row("Aimed at:");
        var selected = Overrides.HallowedRayTarget is { } role ? (int)role + 1 : 0;
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo("##frup2raytarget", ref selected, TargetLabels, TargetLabels.Length))
            Overrides.HallowedRayTarget = selected == 0 ? null : (PartyRole)(selected - 1);
        SettingsGrid.End();
    }
}
