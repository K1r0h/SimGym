using Dalamud.Configuration;
using System;
using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Ai;
using AnoMech.Multiplayer;
using AnoMech.Network;

namespace AnoMech;

public enum PingSetting
{
    Off,
    Typical,
    Custom,
}

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    
    public bool OpenSimMenuOnInn { get; set; } = true;
    public bool OpenSimMenuOnSupportedInstanceSolo { get; set; } = false;
    public bool EnableEventLogging { get; set; } = false;
    public bool SuppressBgm { get; set; } = true;
    public bool EnableMechanicResultMarks { get; set; } = false;
    public bool AutoCollapseWhileRunning { get; set; } = false;
    public bool SmallMenuInSim { get; set; } = true;
    // The main menu as a game window (Windows/Native) instead of the ImGui one.
    public bool GameStyleMenu { get; set; } = true;
    public bool AutoDisableAutoRestart { get; set; } = true;
    public BotMovement BotMovement { get; set; } = BotMovement.Perfect;
    public BotLookChoice BotLooks { get; set; } = BotLookChoice.Random;
    public bool BotAttacks { get; set; } = true;
    public PingSetting Ping { get; set; } = PingSetting.Off;
    public int CustomPingMs { get; set; } = 150;
    public string LastSelectedScenario { get; set; } = "";

    // Before a full pull.
    public bool PullCountdown { get; set; } = true;
    public int CountdownLength { get; set; } = 16;

    public const int MinCountdown = 5;
    public const int MaxCountdown = 30;
    public static int CountdownWithin(int seconds) => Math.Clamp(seconds, MinCountdown, MaxCountdown);

    // What a start counts down; 0 for none. Older configs hold only this, so reading one sets both of the above.
    public int PullCountdownSeconds
    {
        get => PullCountdown ? CountdownWithin(CountdownLength) : 0;
        set
        {
            PullCountdown = value > 0;
            if (PullCountdown) CountdownLength = CountdownWithin(value);
        }
    }

    public const int TypicalPingMs = 80;
    public const int MaxPingMs = 400;

    // The round trip the sim pretends the local player has (PlayerLink).
    internal float PingSeconds => Ping switch
    {
        PingSetting.Typical => TypicalPingMs,
        PingSetting.Custom => Math.Clamp(CustomPingMs, 0, MaxPingMs),
        _ => 0,
    } / 1000f;

    // PhaseMenu keys of the mechanic folders left open in the scenario menu; the rest are closed.
    public HashSet<string> OpenMechanicFolders { get; set; } = [];

    // True when that changed anything worth saving.
    public bool SetMechanicFolderOpen(string key, bool open)
        => open ? OpenMechanicFolders.Add(key) : OpenMechanicFolders.Remove(key);

    // The player's own multiplayer server (see AnoMech.Relay.Host/README.md), used instead of
    // DefaultRelay while UseCustomRelay is on. Kept while the default is picked, so switching
    // back doesn't mean typing it again.
    public string RelayServerUrl { get; set; } = "";
    public bool UseCustomRelay { get; set; }

    public string ActiveRelayUrl() => UseCustomRelay ? RelayServerUrl.Trim() : DefaultRelay.Url;

    // The servers the active one is grouped with (RelayGroups), as its /info last listed them, so
    // the others stay reachable while it's down. RelayGroupOrigin: the server that listed them.
    public string RelayGroupJson { get; set; } = "";
    public string RelayGroupOrigin { get; set; } = "";

    // Where to host when the active server is in a group, by address; empty for the closest.
    public string HostRelayUrl { get; set; } = "";

    // Optional shared secret some relays require to connect. Bound to the relay it was entered
    // for (RelayTokenOrigin) and only ever sent there, so pointing the plugin at another relay
    // can't hand it over; never logged.
    public string RelayAccessToken { get; set; } = "";
    public string RelayTokenOrigin { get; set; } = "";

    public int EmbeddedRelayPort { get; set; } = 7890;

    public string TokenForRelay(string url)
    {
        // A password saved before it was tied to a relay belongs to the one saved alongside it.
        if (RelayTokenOrigin.Length == 0 && RelayAccessToken.Length != 0) RelayTokenOrigin = OriginOf(RelayServerUrl);
        var origin = OriginOf(url);
        return origin.Length != 0 && origin == RelayTokenOrigin ? RelayAccessToken : "";
    }

    public static string OriginOf(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        try { return RelayWire.Origin(url); }
        catch (Exception) { return ""; }
    }

    // Stable per-install multiplayer identity. Each relay gets a credential derived from it
    // (RelayWire.RelayCredential); the relay turns that into the public id it stamps on
    // everything we send, so nobody else can act as us. Reused across Host/Join so a peer who
    // drops and rejoins the same session is the same player and keeps their role.
    public string PeerSecret { get; set; } = "";

    public string EnsurePeerSecret()
    {
        if (RelayWire.IsValidSecret(PeerSecret)) return PeerSecret;
        PeerSecret = RelayWire.NewSecret();
        Save();
        return PeerSecret;
    }
    // Resolve the player's own actions client-side, since the sim firewall blocks
    // the server responses that normally grant them. JobActions.AlwaysResolved (Sprint,
    // knockback immunity) are always resolved; this gates everything else.
    public bool EnableUserActions { get; set; } = true;

    // Seconds before a player cast finishes during which it can no longer be
    // interrupted by move/jump/cancel — the slidecast window the server's
    // ActionEffect ack opens (measured ~0.5s from replay data). Gated by
    // EnableUserActions.
    public float CastInterruptThreshold { get; set; } = 0.5f;

    // Survivable hits kill a human player whose mitigation is below the hit's threshold; off, they always survive. Gated by EnableUserActions.
    public bool EnableTankMitigation { get; set; } = true;

    // Party HP is counted by the sim (HealthState) and sent in the status list. Off: the client's own HP stands.
    public bool RealHealth { get; set; } = true;

    // With real HP, bots who die through no fault of the player's are raised instead of ending the run (PartyRaises).
    public bool BotRaises { get; set; } = true;

    // A phase whose enrage the party's damage doesn't beat ends the run (DamageRace).
    public bool DamageChecks { get; set; } = true;

    // Firewall opcode config — updated automatically by OpcodeUpdater on game version change.
    public uint[] ZoneDownOpcodes { get; set; } = [];
    public string ZoneFirewallGameVersion { get; set; } = "";

    // Safe mode (incoming packet firewall):
    //   true  — only ZoneDownOpcodes pass; cuts you off from server traffic
    //           (no party join/leave updates, no ready checks, no duty pops).
    //   false — all incoming packets pass to the engine. You'll see popups
    //           and party updates, but it's easier to break the sim zone.
    // The send-side firewall stays on either way: nothing the client does in
    // the sim zone leaks back to the server.
    public bool SafeMode { get; set; } = true;

    // The below exists just to make saving less cumbersome
    public void Save()
    {
        Plugin.PluginInterface.SavePluginConfig(this);
    }
}
