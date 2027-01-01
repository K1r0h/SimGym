using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What a heal over time puts back per tick, for the statuses that tick.
internal static class HealOverTimeTable
{
    private static int Healer(float potency) => (int)(potency * HealModel.HealerHpPerPotency);
    private static int Other(float potency) => (int)(potency * HealModel.OtherHpPerPotency);

    // Status id → HP a tick (every 3 s).
    public static readonly IReadOnlyDictionary<ushort, int> ByStatusId = new Dictionary<ushort, int>
    {
        [158] = Healer(250f),    // Regen
        [150] = Healer(150f),    // Medica II
        [3880] = Healer(175f),   // Medica III
        [3904] = Healer(200f),   // Divine Aura
        [1911] = Healer(100f),   // Asylum
        [835] = Healer(250f),    // Aspected Benefic
        [836] = Healer(150f),    // Aspected Helios
        [3894] = Healer(175f),   // Helios Conjunction
        [1879] = Healer(100f),   // Celestial Opposition
        [849] = Healer(100f),    // Collective Unconscious
        [1224] = Healer(150f),   // Earthly Star (paid out at its detonation)
        [1248] = Healer(150f),   // Giant Dominance
        [299] = Healer(100f),    // Sacred Soil
        [315] = Healer(80f),     // Whispering Dawn
        [1874] = Healer(100f),   // Angel's Whisper
        [2617] = Healer(100f),   // Physis
        [2620] = Healer(130f),   // Physis II
        [2618] = Healer(100f),   // Kerachole
        [3885] = Healer(100f),   // Seraphism
        [3891] = Healer(200f),   // The Ewer

        [2676] = Other(250f),    // Knight's Benediction
        [2108] = Other(100f),    // Shake It Off (Over Time)
        [2681] = Other(200f),    // Equilibrium
        [3900] = Other(300f),    // Primeval Impulse
        [1835] = Other(300f),    // Aurora
        [1180] = Other(100f),    // Earth's Resolve
        [2598] = Other(50f),     // Crest of Time Returned
        [3854] = Other(200f),    // Tengentsu's Foresight
        [2695] = Other(100f),    // Improvised Regen
    };
}

// The clock for heal-over-time and damage-over-time statuses. Each tick, every watched holder's active heal statuses get
// one tick of HealOverTimeTable when their 3 s period is up; the clock is sim time, so it runs with
// EventTimeScale like the statuses' own timers, and resets with the run.
internal static class HealTicker
{
    private const float TickSeconds = 3f;

    private sealed class Holder
    {
        public required SimCharacter Who { get; init; }
        public float Next { get; set; }
    }

    private sealed record HalfHeal(SimCharacter Who, SimStatus Status, int Amount, SimCharacter Source);

    private static readonly List<Holder> holders = [];
    private sealed record Bleed(SimCharacter Who, ushort StatusId, int Amount, SimCharacter Source);

    private static readonly List<HalfHeal> halves = [];
    private static readonly List<Bleed> bleeds = [];
    private static float clock;

    public static void Watch(SimCharacter who)
    {
        if (holders.Exists(h => h.Who == who)) return;
        holders.Add(new Holder { Who = who, Next = clock + TickSeconds });
    }

    // The status pays out and goes once its holder is at half their HP or less.
    public static void WatchForHalf(SimCharacter who, SimStatus status, int amount, SimCharacter source)
    {
        halves.RemoveAll(h => h.Who == who && h.Status.StatusId == status.StatusId);
        halves.Add(new HalfHeal(who, status, amount, source));
    }

    // The same clock for damage over time: the amount holds for as long as the status does.
    public static void WatchDamage(SimCharacter who, ushort statusId, int amount, SimCharacter source)
    {
        Watch(who);
        bleeds.RemoveAll(b => b.Who == who && b.StatusId == statusId);
        bleeds.Add(new Bleed(who, statusId, amount, source));
    }

    private static void TickDamage(SimCharacter who)
    {
        foreach (var bleed in bleeds.Where(b => b.Who == who).ToArray())
        {
            if (who.FindStatus(bleed.StatusId) is not { } status)
            {
                bleeds.Remove(bleed);
                continue;
            }
            if (status.Hidden) continue;
            var amount = (int)(bleed.Amount * NumberRolls.Hit());
            who.TakeDamage(amount);
            who.ShowTick(amount, bleed.Source);
            if (who.Health is not { Hp: 0 } state) continue;
            if (DamageModel.HoldsOn(who))
            {
                state.SetHp(1);
                who.HealthChanged();
                DamageModel.NotifyDamaged(who, 1);
            }
            else if (who.DieOfStatus(bleed.StatusId, "HP ran out")) return;
        }
    }

    public static void Reset()
    {
        holders.Clear();
        bleeds.Clear();
        halves.Clear();
        clock = 0f;
    }

    public static void Tick(float deltaSeconds)
    {
        clock += deltaSeconds;
        foreach (var half in halves.ToArray())
        {
            if (!half.Status.IsActive || !half.Who.IsAlive()) halves.Remove(half);
            else if (half.Who.Health is { Hp: > 0 } health && health.Hp * 2 <= health.MaxHp)
            {
                halves.Remove(half);
                half.Who.RemoveStatus(half.Status.StatusId);
                HealModel.Give(half.Who, half.Amount, 0, half.Source);
            }
        }
        foreach (var holder in holders.ToArray())
        {
            if (!holder.Who.IsAlive())
            {
                holders.Remove(holder);
                continue;
            }
            while (clock >= holder.Next)
            {
                holder.Next += TickSeconds;
                TickDamage(holder.Who);
                if (!holder.Who.IsAlive()) break;
                var amount = holder.Who.ActiveStatuses.Sum(s => HealOverTimeTable.ByStatusId.GetValueOrDefault(s.StatusId));
                if (amount > 0) HealModel.Give(holder.Who, (int)(amount * HealModel.LevelFactor), 0, null);
            }
        }
    }
}
