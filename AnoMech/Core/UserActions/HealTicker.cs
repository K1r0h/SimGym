using System.Collections.Generic;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What a heal over time puts back per tick, in potency, for the statuses that tick.
internal static class HealOverTimeTable
{
    // Status id → potency a tick (every 3 s). Regen, Medica II/III, Aspected Benefic/Helios, Whispering
    // Dawn, Physis, Kerachole, Asylum, Earthly Star, Collective Unconscious, Angel's Whisper.
    public static readonly IReadOnlyDictionary<ushort, float> ByStatusId = new Dictionary<ushort, float>
    {
        [158] = 250f,    // Regen
        [150] = 150f,    // Medica II
        [3880] = 150f,   // Medica III
        [835] = 250f,    // Aspected Benefic
        [836] = 150f,    // Aspected Helios
        [3894] = 150f,   // Helios Conjunction
        [1879] = 150f,   // Celestial Opposition
        [315] = 150f,    // Whispering Dawn
        [1874] = 150f,   // Angel's Whisper
        [2617] = 100f,   // Physis
        [2620] = 130f,   // Physis II
        [2618] = 100f,   // Kerachole
        [1911] = 100f,   // Asylum (every 1.5 s in game; the same per-3-s potency is used here)
        [1224] = 150f,   // Earthly Star (paid out at its detonation)
        [1248] = 150f,   // Giant Dominance
        [3899] = 100f,   // Eudaimonia
        [849] = 150f,    // Collective Unconscious
    };
}

// The clock for heal-over-time statuses. Each tick, every watched holder's active heal statuses get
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

    private static readonly List<Holder> holders = [];
    private static float clock;

    public static void Watch(SimCharacter who)
    {
        if (holders.Exists(h => h.Who == who)) return;
        holders.Add(new Holder { Who = who, Next = clock + TickSeconds });
    }
    public static void Reset()
    {
        holders.Clear();
        clock = 0f;
    }

    public static void Tick(float deltaSeconds)
    {
        clock += deltaSeconds;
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
                var amount = 0;
                foreach (var status in holder.Who.ActiveStatuses)
                    if (HealOverTimeTable.ByStatusId.TryGetValue(status.StatusId, out var potency)) amount += HealModel.Amount(potency);
                if (amount == 0) continue;
                holder.Who.HealBy(amount);
                holder.Who.ShowHeal(0, amount, null);
            }
        }
    }
}
