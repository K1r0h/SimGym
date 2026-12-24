namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// User-forced rolls for FruP1FatebreakerState; null leaves a field randomized.
public sealed class FruP1FatebreakerStateOverrides
{
    public bool? OpenerPairs { get; set; }
    public bool? UtopianStacks { get; set; }
    public bool? StacksOnTanks { get; set; }
    // 0 = N/S, 1 = NE/SW, 2 = E/W, 3 = SE/NW.
    public int? SafeLine { get; set; }
    public bool? ImagePairs { get; set; }
    public bool? TurnFire { get; set; }
    public bool? SafeSideWest { get; set; }
    public FruP1PlayerTether? PlayerTether { get; set; }
    public bool? FaithFire1 { get; set; }
    public bool? FaithFire2 { get; set; }
    public bool? FaithFire3 { get; set; }
    public bool? FaithFire4 { get; set; }
    public FruP1PlayerFaithTether? PlayerFaithTether { get; set; }
    public bool? TowersKnockback { get; set; }
    public bool? TowersEast { get; set; }
    // An index into FruP1FatebreakerState.SoakPatterns.
    public int? SoakPattern { get; set; }
}

public enum FruP1PlayerTether
{
    None,
    Long,
    Short,
}

public enum FruP1PlayerFaithTether
{
    None,
    First,
    Second,
    Third,
    Fourth,
}
