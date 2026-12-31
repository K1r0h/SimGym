using UIState = FFXIVClientStructs.FFXIV.Client.Game.UI.UIState;
using System.Collections.Generic;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe class HaterList : IHaterList
{
    public void Receive(IReadOnlyList<Hater> haters)
    {
        var packet = new HaterPacket();
        var count = haters.Count < HaterPacket.Capacity ? haters.Count : HaterPacket.Capacity;
        packet.Count = (byte)count;
        var entries = (HaterPacketEntry*)((byte*)&packet + HaterPacket.EntriesOffset);
        for (var i = 0; i < count; i++)
        {
            entries[i].EntityId = haters[i].EntityId;
            entries[i].Enmity = haters[i].Enmity;
        }
        PacketDispatcherPointers.HandleUpdateHaterPacket(0, &packet);
    }

    public uint PlayerTarget => Plugin.TargetManager.Target?.EntityId ?? 0;

    // What the client's own handler of the Hate packet writes, and whose list it is.
    public void ReceiveParty(uint enemy, IReadOnlyList<Hater> party)
    {
        var uiState = UIState.Instance();
        if (uiState == null) return;
        ref var hate = ref uiState->Hate;
        var entries = hate.HateInfo;
        var count = party.Count < entries.Length ? party.Count : entries.Length;
        for (var i = 0; i < count; i++)
        {
            entries[i].EntityId = party[i].EntityId;
            entries[i].Enmity = party[i].Enmity;
        }
        hate.HateArrayLength = count;
        hate.HateTargetId = count > 0 ? enemy : 0;
    }
}
