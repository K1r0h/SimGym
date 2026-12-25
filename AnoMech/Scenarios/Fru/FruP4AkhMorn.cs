using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru;

// The Akh Morns of P4. The Usurper's stack is on the main tank. 7-1 leaves one tank alone with a
// stack; in 6-2 both tanks share the Usurper's and the other six take the Oracle's in the middle.
internal static class FruP4AkhMorn
{
    // Where the tanks of real 6-2 pulls stood.
    private static readonly Vector3 TanksSpot = new(0, 0, 7.8f);

    public static Vector3 SixTwoSpot(PartyRole role) => role.IsTank() ? TanksSpot : Vector3.Zero;

    // In real 6-2 pulls the Oracle's stack never was on a tank. UNVERIFIED: how she picks.
    public static PartyRole OracleTarget(bool sixTwo, Rng rng)
        => sixTwo ? rng.Shuffle(Enum.GetValues<PartyRole>().Where(r => !r.IsTank()).ToArray()).First() : PartyRole.OffTank;

    // Someone else in the six when her target is dead.
    public static SimCharacter? OracleTarget(SimWorld world, bool sixTwo, PartyRole role)
    {
        if (world.Party.Get(role) is { } target && target.IsAlive()) return target;
        return sixTwo
            ? Enum.GetValues<PartyRole>().Where(r => !r.IsTank()).Select(r => world.Party.Get(r)).FirstOrDefault(m => m is not null && m.IsAlive())
            : null;
    }

    public static bool? DrawChoice(bool? sixTwo)
    {
        SettingsGrid.Row("Akh Morn:");
        if (ImGui.RadioButton("7-1##akhmorn", sixTwo != true)) sixTwo = null;
        ImGui.SameLine();
        if (ImGui.RadioButton("6-2 (tanks together)##akhmorn", sixTwo == true)) sixTwo = true;
        return sixTwo;
    }
}
