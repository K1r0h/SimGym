using AnoMech.Core.Native.Implementations.Pointers;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Implementations;

// The local player's recast groups, set the way the server does: its full recast-times packet.
internal static unsafe class RecastTimes
{
    // What the server sends at zone-in: every group 0 / 0.
    public static void ClearAll()
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } player) return;
        var packet = new UpdateRecastTimesPacket();
        PacketDispatcherPointers.HandleUpdateRecastTimesPacket(player.EntityId, &packet);
    }

    private const int Groups = 80;

    public static void Advance(float seconds)
    {
        var am = ActionManager.Instance();
        if (am == null) return;
        for (var i = 0; i < Groups; i++)
        {
            var recast = am->GetRecastGroupDetail(i);
            if (recast == null || !recast->IsActive) continue;
            recast->Elapsed += seconds;
            if (recast->Elapsed >= recast->Total) Finish(recast);
        }
    }

    // One action's recast alone; past the end of a charge it runs on into the next.
    public static void Advance(uint actionId, float seconds)
    {
        var am = ActionManager.Instance();
        if (am == null) return;
        var recast = am->GetRecastGroupDetail(am->GetRecastGroup((int)ActionType.Action, actionId));
        if (recast == null || !recast->IsActive) return;
        recast->Elapsed += seconds;
        if (recast->Elapsed >= recast->Total) Finish(recast);
    }

    // 0 / 0, as the server sends it. A total left behind reads as no charges on an action that has them:
    // pressed, it queues, never runs and holds up every press after it.
    public static void Finish(RecastDetail* recast)
    {
        recast->IsActive = false;
        recast->Elapsed = 0f;
        recast->Total = 0f;
    }
}
