using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.UserActions;

// The status each tank stance is, by the action that takes it up and the one that drops it. The game
// swaps the button to the release by the status.
internal static class TankStances
{
    public static readonly IReadOnlyList<(uint Action, uint Release, ushort Status)> All =
    [
        (28, 32065, 79),       // Iron Will
        (48, 32066, 91),       // Defiance
        (3629, 32067, 743),    // Grit
        (16142, 32068, 1833),  // Royal Guard
    ];

    public static ushort? HeldBy(IBattleCharaProxy character)
        => All.Select(stance => (ushort?)stance.Status).FirstOrDefault(status => character.HasStatus(status!.Value));
}
