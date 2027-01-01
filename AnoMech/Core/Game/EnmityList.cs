using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game;

// Who an enemy is after: every party member's enmity on it, in damage. Whoever leads is its target, the next is second in
// enmity. Without real HP nothing but Provoke and Shirk moves it.
public sealed class EnmityList(SimWorld world)
{
    // Tank stance, since 5.0.
    private const float StanceFactor = 10f;
    // On top of the leader's: 4,000 potency (6.2), at a Paladin's 54 damage per potency, or about 9 at level 80.
    private double ProvokeDamage => 4_000 * (world.DutyLevel == DoppelHealth.Level80 ? 9 : 54);
    private const double ShirkShare = 0.25;
    // UNVERIFIED: healing is commonly put at half of what as much damage gives, shared among the enemies.
    private const double HealingFactor = 0.5;

    // A Provoke in stance.
    internal double Lead => ProvokeDamage * StanceFactor;

    private readonly Dictionary<SimCharacter, double> enmity = [];

    // Once a frame, after the party's damage.
    internal event Action? Ticked;

    // Highest first.
    public IEnumerable<SimCharacter> Ranked => enmity.Where(e => e.Key.IsAlive()).OrderByDescending(e => e.Value).Select(e => e.Key);

    public SimCharacter? Top => Ranked.FirstOrDefault();
    public SimCharacter? Second => Ranked.Skip(1).FirstOrDefault();

    public double Of(SimCharacter who) => who.IsAlive() ? enmity.GetValueOrDefault(who) : 0;

    // 0 to 1, of the leader's.
    public double ShareOf(SimCharacter who) => Top is { } top && Of(top) is > 0 and var most ? Of(who) / most : 0;

    internal void Start(SimCharacter who, double leads) => enmity[who] = Factor(who) < StanceFactor ? 0 : leads * Lead;

    internal void AddDamage(SimCharacter who, double damage)
    {
        if (!Plugin.Config.RealHealth || !who.IsAlive()) return;
        var after = enmity.GetValueOrDefault(who) + damage * Factor(who);
        // A bot in the other tank's seat minds not to take it from a player in stance.
        if (who is SimPartyNpc && IsTank(who) && Top is SimPlayer player && IsTank(player) && Factor(player) >= StanceFactor)
            after = Math.Max(enmity.GetValueOrDefault(who), Math.Min(after, enmity[player] * 0.95));
        enmity[who] = after;
    }

    internal void AddHealing(SimCharacter who, double healed, int enemies) => AddDamage(who, healed * HealingFactor / Math.Max(1, enemies));

    internal void Provoke(SimCharacter by)
        => enmity[by] = Math.Max(Of(by), Top is { } top ? Of(top) : 0) + ProvokeDamage * Factor(by);

    internal void Shirk(SimCharacter from, SimCharacter to)
    {
        var given = Of(from) * ShirkShare;
        enmity[from] = Of(from) - given;
        enmity[to] = Of(to) + given;
    }

    internal void Tick()
    {
        // The dead start over.
        foreach (var gone in enmity.Keys.Where(who => !who.IsAlive()).ToList()) enmity.Remove(gone);
        Ticked?.Invoke();
    }

    private static bool IsTank(SimCharacter who) => who is ISimPartyMember { Role: PartyRole.MainTank or PartyRole.OffTank };

    // Bots keep their stance up, and so does a player who has no buttons to press.
    private float Factor(SimCharacter who)
        => IsTank(who) && (!world.Damage.PlayedByHand(who) || TankStances.All.Any(stance => who.HasStatus(stance.Status))) ? StanceFactor : 1f;
}
