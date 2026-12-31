using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;

namespace AnoMech.Core.SimObjects;

// One shield bucket on a character: the status that granted it and how much HP it can still absorb.
public readonly record struct Absorb(ushort StatusId, int Amount);

// Per-run gate for real party HP (HealthState): on only for local runs in a zone that opts in
// and while Plugin.Config.RealHealth is on.
public sealed class WorldHealth
{
    private bool plays;

    // The fight's numbers; null for a fight without any, which goes by the rules alone.
    public DamageProfile? Profile { get; set; }

    public bool Enabled => Profile is not null;

    public bool Active => Enabled && plays && Plugin.Config.RealHealth;

    internal void StartRun(bool plays)
    {
        Profile = null;
        this.plays = plays;
    }

    internal void Reset()
    {
        Profile = null;
        plays = false;
    }
}

// A party member's HP as the sim counts it. MaxHp is fixed for a run; Absorbs are spent in grant order,
// so the oldest shield breaks first, as the client's status slots do.
internal sealed class HealthState
{
    public HealthState(uint maxHp, uint hp)
    {
        MaxHp = maxHp;
        Hp = Math.Min(hp, maxHp);
    }

    public uint MaxHp { get; private set; }
    public uint Hp { get; private set; }
    public List<Absorb> Absorbs { get; } = [];
    public bool Dead => Hp == 0;

    public void Reset()
    {
        Hp = MaxHp;
        Absorbs.Clear();
    }

    public void SetMaxHp(uint maxHp)
    {
        MaxHp = maxHp;
        if (Hp > maxHp) Hp = maxHp;
    }

    public void AddAbsorb(ushort statusId, int amount, bool accumulate = true)
    {
        if (amount <= 0) return;
        if (accumulate)
        {
            for (var i = 0; i < Absorbs.Count; i++)
            {
                if (Absorbs[i].StatusId != statusId) continue;
                Absorbs[i] = Absorbs[i] with { Amount = Absorbs[i].Amount + amount };
                return;
            }
        }
        Absorbs.Add(new Absorb(statusId, amount));
    }

    public int RemoveAbsorb(ushort statusId)
    {
        for (var i = 0; i < Absorbs.Count; i++)
        {
            if (Absorbs[i].StatusId != statusId) continue;
            var removed = Absorbs[i].Amount;
            Absorbs.RemoveAt(i);
            return removed;
        }
        return 0;
    }

    public int AbsorbTotal => Absorbs.Sum(a => a.Amount);

    // Takes up to `amount` off the given buckets, in their order; what a bucket drains to nothing is
    // reported like one a hit emptied. `drain`: only these statuses' buckets; null for any.
    public (int Absorbed, List<ushort> Emptied) Drain(int amount, IReadOnlyList<ushort>? drain = null)
    {
        if (amount <= 0) return (0, []);
        var absorbed = 0;
        var emptied = new List<ushort>();
        for (var i = 0; i < Absorbs.Count && amount > absorbed;)
        {
            var bucket = Absorbs[i];
            if (drain is not null && !drain.Contains(bucket.StatusId)) { i++; continue; }
            var soak = Math.Min(bucket.Amount, amount - absorbed);
            absorbed += soak;
            if (bucket.Amount == soak)
            {
                emptied.Add(bucket.StatusId);
                Absorbs.RemoveAt(i);
            }
            else
            {
                Absorbs[i] = bucket with { Amount = bucket.Amount - soak };
                i++;
            }
        }
        return (absorbed, emptied);
    }

    // Applies an already-mitigated hit: shields absorb first, then HP. Returns what landed on HP and what the
    // shields soaked; a bucket that empties is removed and its status id is reported so the status can break.
    // `until`: the amount that still soaks this hit from the shields, whatever they hold, so a partial soak
    // can be worked out on a copy before the hit lands.
    public (int HpLoss, int Absorbed, List<ushort> Emptied) Damage(int amount, int? until = null)
    {
        if (amount <= 0 || Hp == 0) return (0, 0, []);
        var absorbed = 0;
        var remain = until ?? amount;
        List<ushort>? emptied = null;
        for (var i = 0; i < Absorbs.Count && amount > 0 && remain > 0;)
        {
            var bucket = Absorbs[i];
            var soak = Math.Min(Math.Min(bucket.Amount, amount), remain);
            remain -= soak;
            absorbed += soak;
            amount -= soak;
            if (bucket.Amount == soak)
            {
                (emptied ??= []).Add(bucket.StatusId);
                Absorbs.RemoveAt(i);
            }
            else
            {
                Absorbs[i] = bucket with { Amount = bucket.Amount - soak };
                i++;
            }
        }
        var hpLoss = (int)Math.Min(amount, Hp);
        Hp -= (uint)hpLoss;
        return (hpLoss, absorbed, emptied ?? []);
    }

    // Restores HP up to MaxHp; a dead character stays dead. Returns the HP actually restored.
    public int Heal(int amount)
    {
        if (amount <= 0 || Hp == 0) return 0;
        var restored = (int)Math.Min(amount, MaxHp - Hp);
        Hp += (uint)restored;
        return restored;
    }

    public void SetHp(uint hp) => Hp = Math.Min(hp, MaxHp);
}
