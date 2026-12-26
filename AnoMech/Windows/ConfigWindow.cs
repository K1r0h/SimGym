using System;
using System.Linq;
using System.Numerics;
using AnoMech.Multiplayer;
using AnoMech.Windows.Menu;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

public class ConfigWindow : Window, IDisposable, IClassicWindow
{
    private readonly Configuration configuration;
    private readonly PluginSettings settings;
    private string customRelayUrl;
    private string relayPassword;
    private bool askedForLocations;

    public ConfigWindow(PluginSettings settings) : base("SimGym Settings###SimGymConfig")
    {
        Flags = ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar |
                ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.AlwaysAutoResize;

        // A fixed width; the height follows the multiplayer server section, which grows when
        // the player picks their own server.
        var width = 380 * ImGuiHelpers.GlobalScale;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(width, 0), MaximumSize = new Vector2(width, float.MaxValue) };

        this.settings = settings;
        configuration = Plugin.Config;
        customRelayUrl = configuration.RelayServerUrl;
        relayPassword = configuration.TokenForRelay(configuration.ActiveRelayUrl());
    }

    public void Dispose() { }

    public override void Draw()
    {
        foreach (var group in settings.Groups)
        {
            ImGui.TextDisabled(group.Title);
            foreach (var setting in group.Settings.Where(setting => setting.IsShown()))
            {
                ImGui.BeginDisabled(!setting.IsEnabled());
                Draw(setting);
                ImGui.EndDisabled();
                if (setting.Tooltip.Length > 0 && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(setting.Tooltip);
            }
            ImGui.Spacing();
        }

#if DEBUG
        ImGui.Separator();
        DrawMultiplayerServer();
        ImGui.Separator();

        var safeMode = configuration.SafeMode;
        if (ImGui.Checkbox("Safe mode (debug)", ref safeMode))
        {
            configuration.SafeMode = safeMode;
            configuration.Save();
        }
        if (safeMode)
            ImGui.TextWrapped(
                "Safe mode cuts you off from server traffic while in the sim zone. " +
                "You won't see players joining or leaving the party, ready checks, " +
                "or duty pops.");
        else
            ImGui.TextWrapped(
                "Safe mode off — server packets reach the engine, so you'll see " +
                "party updates, ready checks, and duty pops. It's easier to break " +
                "the sim zone this way. You still can't send anything to the server " +
                "while in the instance.");
#endif
    }

    private static void Draw(PluginSetting setting)
    {
        switch (setting)
        {
            case CheckSetting check:
                var on = check.Get();
                if (ImGui.Checkbox(check.Label, ref on)) check.Set(on);
                break;
            case ChoiceSetting choice:
                var picked = choice.Get();
                ImGui.SetNextItemWidth(120 * ImGuiHelpers.GlobalScale);
                if (ImGui.Combo(choice.Label, ref picked, choice.Choices.ToArray(), choice.Choices.Count)) choice.Set(picked);
                break;
            case NumberSetting number:
                var value = number.Get();
                ImGui.SetNextItemWidth(120 * ImGuiHelpers.GlobalScale);
                if (ImGui.InputInt(number.Label, ref value, number.Range.Step, number.Range.Step * 5)) number.Set(value);
                break;
            case ButtonSetting button:
                if (ImGui.Button(button.Label)) button.Click();
                break;
        }
    }

    private void DrawMultiplayerServer()
    {
        ImGui.TextUnformatted("Multiplayer server");
        if (Plugin.Multiplayer.InSession)
            ImGui.TextDisabled("Changes apply the next time you host or join.");

        var activeUrl = configuration.ActiveRelayUrl();
        var valid = MultiplayerUi.IsPlausibleRelayUrl(activeUrl);
        // Only a server the player typed in, or asked about, is contacted from here: opening Settings
        // mustn't contact the default server for someone who never uses multiplayer. The Multiplayer
        // screen asks.
        var ask = configuration.UseCustomRelay || (askedForLocations && !RelayGroups.Known);
        (RelayServerStatus.Reachability State, bool RequiresPassword)? status =
            !valid ? null : ask ? RelayServerStatus.Of(activeUrl) : RelayServerStatus.Known(activeUrl);
        var needsPassword = status?.RequiresPassword ?? false;

        if (ImGui.RadioButton("Default server", !configuration.UseCustomRelay)) UseCustomRelay(false);
        if (!configuration.UseCustomRelay)
        {
            if (status is { } defaultStatus)
            {
                ImGui.SameLine();
                MultiplayerUi.DrawServerStatus(defaultStatus.State);
            }
            ImGui.Indent();
            DrawLocations(DefaultRelay.Location);
            if (needsPassword) DrawPassword();
            DrawHostOn();
            ImGui.Unindent();
        }

        if (ImGui.RadioButton("Custom server", configuration.UseCustomRelay)) UseCustomRelay(true);
        if (!configuration.UseCustomRelay) return;
        if (status is { } customStatus)
        {
            ImGui.SameLine();
            MultiplayerUi.DrawServerStatus(customStatus.State);
        }
        ImGui.Indent();
        ImGui.SetNextItemWidth(240f * ImGuiHelpers.GlobalScale);
        if (ImGui.InputTextWithHint("##relayUrl", "relay.example.com:7890", ref customRelayUrl, 256))
        {
            configuration.RelayServerUrl = customRelayUrl;
            configuration.Save();
            // Shows the password saved for this server, if any. Hidden rather than cleared while
            // the address points elsewhere, so a typo doesn't lose it.
            relayPassword = configuration.TokenForRelay(customRelayUrl);
        }
        if (!valid && !string.IsNullOrWhiteSpace(customRelayUrl))
            ImGui.TextColored(MultiplayerUi.BadColor, "Doesn't look like a valid server address.");
        DrawLocations(null);
        if (needsPassword) DrawPassword();
        DrawHostOn();
        MultiplayerUi.DrawLink("How to run your own server", MultiplayerUi.RelayReadmeUrl);
        ImGui.Unindent();
    }

    // A default server may run in several locations, which only its list says: until that's
    // fetched, naming the one built in would read as the only one. Pings come from the
    // Multiplayer screen; Settings never measures them.
    private void DrawLocations(string? builtIn)
    {
        if (!RelayGroups.Known)
        {
            if (builtIn == null) return;
            if (ImGui.Button("Connect to see available locations")) askedForLocations = true;
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Asks the default server which locations it has.");
            return;
        }
        if (RelayGroups.Current is not { Members.Length: > 1 } group)
        {
            if ((RelayGroups.Current?.Members[0].Location ?? builtIn) is { } location) ImGui.TextDisabled($"Location: {location}");
            return;
        }
        ImGui.TextDisabled("Locations:");
        foreach (var member in group.Members) ImGui.BulletText($"{member.Location}{MultiplayerUi.PingSuffix(member.Url)}");
    }

    private void DrawHostOn()
    {
        if (RelayGroups.Current is not { Members.Length: > 1 } group) return;
        const string closest = "Closest (automatic)";
        var chosen = group.Members.FirstOrDefault(m => RelayGroups.SameServer(m.Url, configuration.HostRelayUrl));
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Host on");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(240f * ImGuiHelpers.GlobalScale);
        if (ImGui.BeginCombo("##hostOn", chosen?.Location ?? closest))
        {
            if (ImGui.Selectable(closest, chosen is null)) SetHostOn("");
            foreach (var member in group.Members)
                if (ImGui.Selectable($"{member.Location}{MultiplayerUi.PingSuffix(member.Url)}###hostOn{member.Number}", member == chosen))
                    SetHostOn(member.Url);
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Where sessions you host run. Players who join are connected there automatically.");
    }

    private void SetHostOn(string url)
    {
        configuration.HostRelayUrl = url;
        configuration.Save();
    }

    private void UseCustomRelay(bool custom)
    {
        configuration.UseCustomRelay = custom;
        configuration.Save();
        relayPassword = configuration.TokenForRelay(configuration.ActiveRelayUrl());
    }

    private void DrawPassword()
    {
        ImGui.SetNextItemWidth(240f * ImGuiHelpers.GlobalScale);
        if (!ImGui.InputTextWithHint("##relayToken", "Server password", ref relayPassword, 128, ImGuiInputTextFlags.Password)) return;
        configuration.RelayAccessToken = relayPassword;
        configuration.RelayTokenOrigin = Configuration.OriginOf(configuration.ActiveRelayUrl());
        configuration.Save();
    }
}
