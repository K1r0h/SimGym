using System;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios;

// Who holds a boss: the seat the strat gives it to starts on top of its enmity list, and from there the list decides. What
// the boss aims at the top of it goes to Tank.
internal sealed class TankHold(SimWorld world, PartyRole first, float turnsAfter = 0f)
{
    private static readonly PartyRole[] Tanks = [PartyRole.MainTank, PartyRole.OffTank];

    // What they open with, in Provokes: far enough ahead for the other tank not to take it by hitting harder.
    private const double HolderOpens = 6, OtherOpens = 4;
    private const float ProvokeRecast = 30f;

    private SimEnemy? boss;
    private EnmityList? enmity;
    private float provokesAgainAt;
    private PartyRole holder = first;
    private SimCharacter? provoker;
    // Taken with a Provoke the strat hasn't asked for.
    private bool taken;
    private SimCharacter? aimed, next;
    private float turnsAt;

    // Top of the list: the other tank when the holder is dead, and whoever comes next when neither tank is up.
    public SimCharacter? Tank => enmity is null ? Living(holder) ?? OtherTank : enmity.Top;

    // Who the boss is on: Tank, but for the moment it takes to turn after the list changes hands. Anyone still up when
    // nobody is on the list.
    public SimCharacter? Aimed => aimed.IsAlive() ? aimed : Tank ?? PerRole.All.Select(Living).FirstOrDefault(member => member is not null);

    // Aimed went to somebody else.
    public event Action? Turned;

    // Second in enmity, or the top once they are alone on the list.
    public SimCharacter? Second => enmity is null ? OtherTank ?? Living(holder) : enmity.Second ?? enmity.Top;

    // Whoever provoked it last, unless the strat has moved it on since.
    public SimCharacter? Provoker => provoker.IsAlive() ? provoker : null;

    private SimCharacter? OtherTank => Tanks.Where(role => role != holder).Select(Living).FirstOrDefault(tank => tank is not null);

    private SimCharacter? Living(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    public SimEnemy? Attach(SimEnemy? spawned)
    {
        if (boss is not null)
        {
            boss.Provoked -= OnProvoked;
            boss.Shirked -= OnShirked;
        }
        boss = spawned;
        if (boss is not null)
        {
            boss.Provoked += OnProvoked;
            boss.Shirked += OnShirked;
            boss.Enmity = enmity = new EnmityList(world);
            enmity.Ticked += TakeBack;
            enmity.Ticked += Turn;
            foreach (var role in Tanks)
                if (Living(role) is { } tank) enmity.Start(tank, role == holder ? HolderOpens : OtherOpens);
            aimed = next = Tank;
        }
        return spawned;
    }

    public void Target(bool follow = false) => boss?.TrackTarget(() => Tank, follow: follow);

    public void Face() => boss?.TrackTarget(() => Tank, face: true);

    // For a cast or a turn the mechanic scripts; the target stays.
    public void StopFacing() => boss?.KeepFacing(null);

    // The strat's own swap. A tank who took the boss by hand keeps it, but one who only did this swap
    // early has done it. With real HP a player has to provoke for themselves.
    public void SwapTo(PartyRole to)
    {
        if (holder != to)
        {
            if (taken && Living(holder) is not null) return;
            if (Living(to) is not { } next) return;
            // No animation lock: the swap must not hold up the bot's next step.
            if (next is SimPartyNpc bot) bot.PlayAction(JobActions.Provoke, animationLock: 0f);
            if (!world.Damage.PlayedByHand(next)) enmity?.Provoke(next);
            holder = to;
            provoker = null;
        }
        taken = false;
    }

    // A bot the strat has holding the boss provokes it back from whoever took it by damage alone.
    private void TakeBack()
    {
        // Back from the dead they need it at once, whenever they used their last one.
        if (Living(holder) is null) provokesAgainAt = 0f;
        if (Living(holder) is not SimPartyNpc bot || Tank == bot || world.Events.Elapsed < provokesAgainAt) return;
        provokesAgainAt = world.Events.Elapsed + ProvokeRecast;
        bot.PlayAction(JobActions.Provoke, animationLock: 0f);
        enmity!.Provoke(bot);
    }

    private void Turn()
    {
        var top = Tank ?? Aimed;
        if (top != next) (next, turnsAt) = (top, world.Events.Elapsed + turnsAfter);
        // From a dead target it goes at once.
        if (next == aimed || aimed.IsAlive() && world.Events.Elapsed < turnsAt) return;
        aimed = next;
        Turned?.Invoke();
    }

    private void OnShirked(SimCharacter from, SimCharacter to)
    {
        var had = Tank;
        enmity?.Shirk(from, to);
        if (from != had || Tank is not ISimPartyMember next || Tank == had || !Tanks.Contains(next.Role)) return;
        holder = next.Role;
        provoker = null;
        taken = false;
    }

    private void OnProvoked(SimCharacter by)
    {
        if (by is not ISimPartyMember member) return;
        provoker = by;
        enmity?.Provoke(by);
        if (member.Role == holder) return;
        holder = member.Role;
        taken = true;
    }
}
