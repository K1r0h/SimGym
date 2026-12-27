using System.Collections;
using System.Reflection;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// How far the party has got, for tests of what follows.
internal static class PartyDamage
{
    // Every boss of the phase is a hit away from beaten, and goes down as soon as it can be hit.
    public static void AllButDone(SimWorld world)
    {
        foreach (var foe in Foes(world))
        {
            var health = foe.GetType().GetProperty("Health")!;
            var stop = Get<double>(foe, "MaxHealth") * Get<float>(foe, "Floor");
            health.SetValue(foe, Math.Min((double)health.GetValue(foe)!, stop + 1));
        }
    }

    // These don't get any lower than this share of their HP.
    public static void KeepUp(SimWorld world, IEnumerable<SimEnemy> enemies, float share)
    {
        foreach (var foe in Foes(world))
        {
            if (!enemies.Contains(Get<SimEnemy>(foe, "Enemy"))) continue;
            var health = foe.GetType().GetProperty("Health")!;
            health.SetValue(foe, Math.Max((double)health.GetValue(foe)!, Get<double>(foe, "MaxHealth") * share));
        }
    }

    public static void Leave(SimWorld world, SimEnemy? enemy, double health)
    {
        foreach (var foe in Foes(world))
            if (ReferenceEquals(Get<SimEnemy>(foe, "Enemy"), enemy)) foe.GetType().GetProperty("Health")!.SetValue(foe, health);
    }

    private static IEnumerable<object> Foes(SimWorld world)
        => ((IEnumerable)typeof(DamageRace).GetField("foes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world.Damage)!).Cast<object>().ToList();

    private static T Get<T>(object foe, string property) => (T)foe.GetType().GetProperty(property)!.GetValue(foe)!;
}
