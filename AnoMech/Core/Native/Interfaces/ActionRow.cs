namespace AnoMech.Core.Native.Interfaces;

// The Action-sheet columns the sim reads. Omen paths are the Omen sheet's raw Path (usually a bare
// name under vfx/omen/eff/); null when the action has none.
public sealed record ActionRow(
    uint Id,
    string Name,
    float CastSeconds,
    CastType CastType,
    byte EffectRange,
    byte XAxisModifier,
    string? OmenPath,
    string? OmenAltPath,
    uint ActionCategory,
    bool CanTargetSelf,
    bool CanTargetParty,
    sbyte AttackType,
    byte Aspect,
    // Aimed at a ground point: the server's ActionEffect then carries no animation target.
    bool TargetArea,
    bool IsPlayerAction,
    byte ClassJobLevel,
    uint ClassJobCategory,
    // Yalms; -1 for as far as the job's weapon reaches, 0 for its user alone.
    sbyte Range,
    float RecastSeconds,
    // 0 for an action without charges.
    byte MaxCharges,
    // What the sheet says the action costs: cost type 3 is MP, in hundreds (8 = 800).
    uint PrimaryCostType,
    int PrimaryCostValue,
    // The action this one chains from in a combo, 0 where its row has none.
    uint ActionCombo);
