using AnoMech.Core.Native.Implementations.Pointers;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace AnoMech.Core.Native.Implementations;

// The player's Haste attribute: the percentage the client's cast and recast times come down to. The server sends it with
// the other stats as buffs come and go.
internal static unsafe class PlayerHaste
{
    private const int Haste = 47;

    public static int Current => UIState.Instance()->PlayerState.Attributes[Haste];

    public static void Send(int percent)
    {
        if (LevelSync.PacketIndex(Haste) is not { } index) return;
        var stats = LevelSync.ReadPlayerStats();
        stats.Attributes[index] = percent;
        PacketDispatcherPointers.HandlePlayerStatsPacket(0, &stats);
    }
}
