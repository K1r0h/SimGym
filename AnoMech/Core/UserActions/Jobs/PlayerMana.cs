namespace AnoMech.Core.UserActions.Jobs;

// The local player's MP for every job but Black Mage, which keeps its own rules in ElementalGauge.
// Costs come from the sheet; restores are listed per job. Full at every start and on leaving.
internal record struct PlayerMana(int Mana, int Max)
{
    public const float TickSeconds = 3f;
    public const int TickGain = 200, LucidBonus = 550;

    // The server's tick, every 3s while alive: 200, and 550 more under Lucid Dreaming.
    public readonly PlayerMana Ticked(bool lucidDreaming) => new(Clamp(Mana + TickGain + (lucidDreaming ? LucidBonus : 0)), Max);

    public readonly PlayerMana Spent(int cost) => new(Clamp(Mana - cost), Max);

    public readonly PlayerMana Restored(int gain) => new(Clamp(Mana + gain), Max);

    private readonly int Clamp(int value) => value < 0 ? 0 : value > Max ? Max : value;
}
