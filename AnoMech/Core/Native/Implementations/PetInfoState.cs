using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace AnoMech.Core.Native.Implementations;

// Which pet the client has the player down for (UIState.Buddy.PetInfo). The server sets it with ActorControl 0x104; the
// Enkindle and trance buttons go by it.
internal static unsafe class PetInfoState
{
    public const uint Category = 0x104;

    public static (byte Pet, byte Order, byte Stance) Read()
    {
        var info = &UIState.Instance()->Buddy.PetInfo;
        return info->Pet == null ? default : (info->Pet->DataId, info->Order, info->Stance);
    }
}
