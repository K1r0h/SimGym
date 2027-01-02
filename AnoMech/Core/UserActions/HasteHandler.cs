using System;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.UserActions.Jobs;

namespace AnoMech.Core.UserActions;

// The buffs whose speed the client leaves to the server's Haste attribute. It works out Inspiration, Lightspeed and the
// like from the status itself, so those must stay out of here.
internal sealed class HasteHandler : IUserActionHandler
{
    private const int Normal = 100;

    // status, percent off
    private static readonly (ushort Status, int Off)[] Buffs =
    [
        (157, 20),    // Presence of Mind
        (738, 15),    // Circle of Power
        (1299, 13),   // Fuka, from level 78
        (3669, 15),   // Swiftscaled
    ];

    // What was last sent; null while the client still has its own.
    private int? sent;

    // bardOff: what a Bard's Repertoire takes off, which no status says.
    internal static int Of(Func<ushort, bool> has, int bardOff = 0)
    {
        var haste = Normal - bardOff;
        foreach (var (status, off) in Buffs)
            if (has(status)) haste = haste * (100 - off) / 100;
        return haste;
    }

    public void OnTick(float deltaSeconds)
    {
        if (Plugin.Game?.Player is not { } player) return;
        var haste = Of(player.HasStatus, BardStateHandler.SpeedOff(player));
        if (haste == (sent ?? Normal)) return;
        Send(haste);
    }

    // Shows whether a passive's speed (Greased Lightning) came along into the sim.
    public void OnScenarioStart() => DiagnosticLog.Info($"[Haste] The run starts at {PlayerHaste.Current}%.");

    public void OnRunEnd() => Restore();
    public void OnStop() => Restore();

    private void Restore()
    {
        if (sent is not null) Send(Normal);
        sent = null;
    }

    private void Send(int haste)
    {
        PlayerHaste.Send(haste);
        sent = haste;
        DiagnosticLog.Info($"[Haste] {haste}%, the client has {PlayerHaste.Current}.");
    }
}
