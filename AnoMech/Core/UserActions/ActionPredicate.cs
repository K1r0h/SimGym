using System.Linq;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.UserActions;

// A condition on the action just used — drives status removal (JobActions.StatusClearedOnAction).
// Authored via the factory helpers in JobActions (ActionId(...), AnyWeaponskill()).
internal interface IActionPredicate
{
    bool Matches(uint actionId);
}

internal sealed class ActionIdPredicate(uint id) : IActionPredicate
{
    public uint Id => id;
    public bool Matches(uint actionId) => actionId == id;
}

internal sealed class AnyWeaponskillPredicate(uint but = 0) : IActionPredicate
{
    public bool Matches(uint actionId) => actionId != but && Natives.Data.Action(actionId)?.ActionCategory == 3;
}

internal sealed class SpellPredicate(uint[] but) : IActionPredicate
{
    public bool Matches(uint actionId) => !but.Contains(actionId) && Natives.Data.Action(actionId)?.ActionCategory == 2;
}

// A spell the sheet says costs MP (cost type 3) — what Thin Air is spent by. Glare IV (cost type 0)
// is a spell but costs nothing, so it neither gets the waiver nor uses the status up.
internal sealed class CostingSpellPredicate(uint[] but) : IActionPredicate
{
    public bool Matches(uint actionId) => !but.Contains(actionId) && Natives.Data.Action(actionId) is { ActionCategory: 2, PrimaryCostType: 3 };
}

// Any GCD — Weaponskill (3) or Spell (2). For procs consumed by the "next spell/GCD".
internal sealed class AnyGcdPredicate : IActionPredicate
{
    public bool Matches(uint actionId) => Natives.Data.Action(actionId)?.ActionCategory is 2 or 3;
}
