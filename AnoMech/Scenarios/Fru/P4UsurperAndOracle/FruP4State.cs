using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

// Every roll of a full P4: those of its two mechanics, where the Usurper comes in and who the Morn
// Afahs are on.
public sealed class FruP4State
{
    // The Usurper comes in north or south, about as often.
    public bool UsurperArrivesNorth { get; }
    public FruP4DarklitDragonsongState Darklit { get; }
    public FruP4CrystallizeTimeState Crystallize { get; }

    private readonly PartyRole firstMornAfahTarget;
    private readonly PartyRole secondMornAfahTarget;

    public FruP4State(Rng rng, PartyRole playerRole, FruP4StateOverrides overrides, bool lightPartyAkhMorn = false)
    {
        // One party plays both Akh Morns the same way.
        overrides.Darklit.SixTwoAkhMorn = overrides.SixTwoAkhMorn;
        overrides.Crystallize.SixTwoAkhMorn = overrides.SixTwoAkhMorn;
        Darklit = new(rng, overrides.Darklit, lightPartyAkhMorn);
        Crystallize = new(rng, playerRole, overrides.Crystallize, lightPartyAkhMorn);
        UsurperArrivesNorth = overrides.UsurperArrivesNorth ?? rng.NextBool();
        Darklit.UsurperFromNorth = UsurperArrivesNorth;
        // UNVERIFIED: how retail picks; with the whole party in it the logs don't tell.
        firstMornAfahTarget = rng.NextRole();
        secondMornAfahTarget = rng.NextRole();
    }

    public PartyRole MornAfahTarget(bool first) => first ? firstMornAfahTarget : secondMornAfahTarget;
}
