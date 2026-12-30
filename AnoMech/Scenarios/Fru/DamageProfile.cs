namespace AnoMech.Scenarios.Fru;

// One role's damage for an ability, in HP: the hit with nothing mitigating it, the median that landed,
// and how many rows went into the first number. Both are 0 when the data has no hit for the role.
public readonly record struct HitDamage(int Unmitigated = 0, int Mitigated = 0, int Samples = 0);

public readonly record struct RoleDamage(HitDamage Tank = default, HitDamage Healer = default, HitDamage Dps = default)
{
    public HitDamage For(PartyRoleKind role) => role switch
    {
        PartyRoleKind.Tank => Tank,
        PartyRoleKind.Healer => Healer,
        _ => Dps,
    };
}

// The role class the damage data groups players into.
public enum PartyRoleKind : byte
{
    Tank,
    Healer,
    Dps,
}
