using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What goes on after a press without another one: an area that keeps giving its status for as long as the caster's own is
// up, and effects a moment later. Not on the run's own schedule, which the bots read and which tells when a run is over.
internal sealed class AuraHandler : IUserActionHandler
{
    private const float Every = 3f;

    private sealed class Aura
    {
        public required SimStatus Keeps { get; init; }
        public required Action Pulse { get; init; }
        public Action? Watch { get; init; }
        public Action? Ended { get; init; }
        public float PulseIn { get; set; }
    }

    private sealed class Later
    {
        public required Action Act { get; init; }
        public float In { get; set; }
    }

    private static readonly List<Aura> auras = [];
    private static readonly List<Later> later = [];

    // A second one of the same status takes the place of the first, wherever that was.
    // watch: run every frame, for those who walk in and out.
    public static void Start(SimStatus keeps, Action pulse, Action? watch = null, Action? ended = null)
    {
        End(a => a.Keeps == keeps || !a.Keeps.IsActive);
        auras.Add(new Aura { Keeps = keeps, Pulse = pulse, Watch = watch, Ended = ended });
    }

    private static void End(Predicate<Aura> which)
    {
        foreach (var aura in auras.FindAll(which))
        {
            auras.Remove(aura);
            aura.Ended?.Invoke();
        }
    }

    public static void After(float seconds, Action act) => later.Add(new Later { Act = act, In = seconds });

    public void OnScenarioStart()
    {
        auras.Clear();
        later.Clear();
        PlacedHealers.Clear();
    }

    public void OnTick(float deltaSeconds)
    {
        End(a => !a.Keeps.IsActive);
        foreach (var aura in auras.ToList())
        {
            aura.Watch?.Invoke();
            aura.PulseIn -= deltaSeconds;
            if (aura.PulseIn > 0f) continue;
            aura.PulseIn += Every;
            aura.Pulse();
        }
        foreach (var due in later.ToList())
        {
            due.In -= deltaSeconds;
            if (due.In > 0f) continue;
            later.Remove(due);
            due.Act();
        }
    }
}
