using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;

namespace AnoMech.Scenarios.Fru;

// The Akh Morns of P4. The Usurper's stack is on the main tank. 7-1 leaves one tank alone with a
// stack; in 6-2 both tanks share the Usurper's and the other six take the Oracle's in the middle; light
// parties stand west and east of the middle.
public enum FruP4AkhMornWay
{
    SixTwo,
    SevenOne,
    LightParties,
}

// How a strat plays them when nothing is set; one that doesn't say plays 6-2.
public interface IFruP4AkhMornStrat
{
    FruP4AkhMornWay AkhMornWay { get; }
}

internal static class FruP4AkhMorn
{
    public static FruP4AkhMornWay WayOf(IScenarioAi? ai) => (ai as IFruP4AkhMornStrat)?.AkhMornWay ?? FruP4AkhMornWay.SixTwo;

    // On the C marker.
    private static readonly Vector3 TanksSpot = new(0, 0, 10f);

    public static Vector3 SixTwoSpot(PartyRole role) => role.IsTank() ? TanksSpot : Vector3.Zero;

    private static readonly PartyRole[] EastParty = [PartyRole.OffTank, PartyRole.ShieldHealer, PartyRole.MeleeDpsB, PartyRole.CasterDps];

    public static Vector3 LightPartySpot(PartyRole role) => new(EastParty.Contains(role) ? 5f : -5f, 0, 2.6f);

    // In real 6-2 pulls the Oracle's stack never was on a tank. UNVERIFIED: how she picks.
    public static PartyRole OracleTarget(bool sixTwo, Rng rng)
        => sixTwo ? rng.Shuffle(Enum.GetValues<PartyRole>().Where(r => !r.IsTank()).ToArray()).First() : PartyRole.OffTank;

    // UNVERIFIED: she is taken to pick from the east party, as the Usurper's stack is on the west one's tank.
    public static PartyRole LightPartyOracleTarget(Rng rng) => rng.Shuffle(EastParty.Where(r => !r.IsTank()).ToArray()).First();

    // Someone else in the six when her target is dead. UNVERIFIED that a Provoke moves the stack.
    public static SimCharacter? OracleTarget(FruP4Stage stage, bool sixTwo, PartyRole role)
    {
        if (stage.OracleHold.Provoker is { } provoker) return provoker;
        var world = stage.World;
        if (world.Party.Get(role) is { } target && target.IsAlive()) return target;
        return sixTwo
            ? Enum.GetValues<PartyRole>().Where(r => !r.IsTank()).Select(r => world.Party.Get(r)).FirstOrDefault(m => m is not null && m.IsAlive())
            : stage.OracleHold.Tank;
    }

    // Not a roll: the first choice is what the selected strat plays.
    public static ScenarioSetting Setting(Func<bool?> get, Action<bool?> set)
        => new("Akh Morn", ["6-2; EU: 4-4; JP: 7-1", "7-1", "6-2 (both tanks on C)"], () => get() switch { null => 0, false => 1, true => 2 },
            index => set(index switch { 1 => false, 2 => true, _ => null }));
}
