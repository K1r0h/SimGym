using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Ai;

// One press of a fight's mitigation plan, on the scenario's clock. On a job no bot plays it is nobody's: a human in that
// seat presses their own.
// OnTank: given to the tank the next buster is for instead of to the party or themselves. OnHolderOf: to whoever has that
// status. IfHolding: only while the buster is for them. IfNotHolding: only while it is for the other tank.
public readonly record struct PlannedMitigation(float At, JobId Job, uint ActionId, bool OnTank = false, bool IfHolding = false, ushort OnHolderOf = 0, bool IfNotHolding = false);

// Has the bots press a fight's party mitigation, while the party's HP is real.
internal static class BotMitigation
{
    // Out of reach, locked or without a target, a bot tries again for this long.
    private const float TriesFor = 3f;
    private const float TriesEvery = 0.25f;

    // A run that starts past a press still has it, if it would be up by then.
    private const float StillUpAfter = 10f;

    private const float PulseEvery = 3f;
    private const float PulseLasts = 5f;

    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560;
    private const float ReprisalReach = 5f;

    // What stays up around its user (Follows) or in the middle, where it reaches the most. AuraHandler belongs to the player's own actions, which
    // may be off, and doesn't stop with the run's clock.
    private sealed record Area(ushort Own, float Seconds, ushort Given, float Range, bool Follows);

    private static readonly Dictionary<uint, Area> Areas = new()
    {
        [16536] = new(1872, 20f, 1873, 50f, Follows: true),    // Temperance
        [188]   = new(1944, 15f, 299, 15f, Follows: false),    // Sacred Soil
    };

    public static void Schedule(SimWorld world, float startsAt, IEnumerable<PlannedMitigation> plan, System.Func<SimEnemy?> boss, System.Func<SimCharacter?> tank)
    {
        foreach (var press in plan)
            if (press.At > startsAt - StillUpAfter)
                world.Events.Add(Judging.None, press.At - startsAt, () => Try(world, press, boss, tank, TriesFor));
    }

    private static void Try(SimWorld world, PlannedMitigation press, System.Func<SimEnemy?> boss, System.Func<SimCharacter?> tank, float triesLeft)
    {
        if (!world.Health.Active || !world.HealerBot.Mitigates || BotOf(world, press.Job) is not { } bot) return;
        var isTheirs = ReferenceEquals(tank(), bot);
        if (press.IfHolding && !isTheirs || press.IfNotHolding && isTheirs) return;
        if (Press(world, bot, press.ActionId, boss(), Recipient(world, press, tank) ?? bot) || triesLeft <= 0f) return;
        world.Events.AddLasting(Judging.None, TriesEvery, () => Try(world, press, boss, tank, triesLeft - TriesEvery));
    }

    private static SimCharacter? Recipient(SimWorld world, PlannedMitigation press, System.Func<SimCharacter?> tank)
    {
        if (press.OnTank) return tank();
        if (press.OnHolderOf == 0) return null;
        foreach (var member in world.Party.ActiveMembers())
            if (member.HasStatus(press.OnHolderOf)) return member;
        return null;
    }

    private static bool Press(SimWorld world, SimCharacter bot, uint actionId, SimEnemy? boss, SimCharacter on)
    {
        if (bot.ActionsLocked) return false;
        if (Areas.TryGetValue(actionId, out var area))
        {
            (bot as SimPartyNpc)?.PlayAction(actionId);
            bot.AddStatus(area.Own, area.Seconds).FromBot = true;
            Pulse(world, bot, area, Vector3.Zero, area.Seconds);
            return true;
        }
        if (actionId is not (Reprisal or Feint or Addle))
        {
            HealerBot.Press((ISimPartyMember)bot, actionId, on);
            return true;
        }
        if (boss is not { Targetable: true, IsActive: true, Dead: false }) return false;
        if (actionId == Reprisal && Vector3.Distance(bot.Position, boss.Position) > ReprisalReach + boss.HitboxRadius) return false;
        HealerBot.Press((ISimPartyMember)bot, actionId, boss);
        return true;
    }

    private static void Pulse(SimWorld world, SimCharacter bot, Area area, Vector3 at, float left)
    {
        if (left <= 0f || !bot.IsAlive()) return;
        foreach (var member in ActionTargets.PartyWithin(area.Follows ? bot.Position : at, area.Range))
        {
            member.AddStatus(area.Given, PulseLasts).FromBot = true;
            HealTicker.Watch(member);
        }
        world.Events.AddLasting(Judging.None, PulseEvery, () => Pulse(world, bot, area, at, left - PulseEvery));
    }

    private static SimCharacter? BotOf(SimWorld world, JobId job)
    {
        foreach (var member in world.Party.ActiveMembers())
            if (member is ISimPartyMember { ClassJob: var held } && (JobId)held == job && world.Party.IsBotDriven(member)) return member;
        return null;
    }
}
