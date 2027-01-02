using System.Linq;
using System.Numerics;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// Paladin's Cover. In real kills (UWU, Dancing Mad) the covered one's share of a hit lands on the Paladin as a hit of its own,
// worth what any tank takes from it and cut by the Paladin's mitigation, raidwides and stacks included. What else the action
// does (statuses, knockbacks) stays with the covered one: UNVERIFIED. Some attacks ignore it (Dancing Mad's Forsaken Bonds);
// UNVERIFIED: which do in FRU and TEA.
internal static class Cover
{
    public const ushort Covering = 80, Covered = 81;
    private const float Reach = 20f;

    // Who takes an enemy's hit on `target` instead of them, or null.
    public static SimCharacter? TakerFor(SimCharacter caster, SimCharacter target)
    {
        if (caster is not SimEnemy || target is not ISimPartyMember || target.FindStatus(Covered) is not { } covered) return null;
        if (Plugin.Game?.World.Party is not { } party) return null;
        return Enumerable.Range(0, 8).Select(party.Get).FirstOrDefault(member => member is not null && member != target && member.IsAlive()
            && member.HasStatus(Covering) && (covered.ShownSource is not { } by || by == member.GameObjectId)
            && Flat(member.Position - target.Position) <= Reach);
    }

    private static float Flat(Vector3 way) => new Vector2(way.X, way.Z).Length();
}
