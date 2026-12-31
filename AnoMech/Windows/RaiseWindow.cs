using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// The player lies there and a bot healer has raised them. The game asks by itself once it sees the Raise status, so this
// one only stands in where that window isn't up.
internal sealed class RaiseWindow : Window
{
    public RaiseWindow() : base("Raise###SimGymRaise",
        ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoTitleBar)
    {
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        IsOpen = true;
    }

    // The game's takes a moment to open.
    private const float GivesTheGame = 1f;

    public override bool DrawConditions()
        => Plugin.Game?.World.Raises is { Offer: not null } raises && raises.OfferAge > GivesTheGame && !GameAsks();

    private static unsafe bool GameAsks()
    {
        var addon = (FFXIVClientStructs.FFXIV.Component.GUI.AtkUnitBase*)Plugin.GameGui.GetAddonByName("SelectYesno").Address;
        return addon != null && addon->IsVisible;
    }

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + viewport.Size * new Vector2(0.5f, 0.4f), ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
    }

    public override void Draw()
    {
        var raises = Plugin.Game.World.Raises;
        if (raises.Offer is not { } offer) return;
        ImGui.TextUnformatted($"{offer.From} raises you. Get up?");
        ImGui.TextDisabled($"{MathF.Ceiling(raises.OfferLeft):F0} seconds left. No ends the run.");
        ImGui.Spacing();
        var size = new Vector2(120, 34) * ImGuiHelpers.GlobalScale;
        if (ImGui.Button("Yes", size)) raises.Accept();
        ImGui.SameLine();
        if (ImGui.Button("No", size)) raises.Decline();
    }
}
