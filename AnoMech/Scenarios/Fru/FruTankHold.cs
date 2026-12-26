using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru;

// Who holds a boss: the seat the strat gives it to, until someone provokes. What the boss aims at the
// top of its enmity list goes to Tank.
internal sealed class FruTankHold(SimWorld world, PartyRole first)
{
    private static readonly PartyRole[] Tanks = [PartyRole.MainTank, PartyRole.OffTank];

    private SimEnemy? boss;
    private PartyRole holder = first;
    private SimCharacter? provoker;
    // Taken with a Provoke the strat hasn't asked for.
    private bool taken;

    // The other tank when the holder is dead.
    public SimCharacter? Tank => Living(holder) ?? OtherTank;

    // Second in enmity.
    public SimCharacter? Second => OtherTank ?? Living(holder);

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
        }
        return spawned;
    }

    public void Target(bool follow = false) => boss?.TrackTarget(() => Tank, follow: follow);

    public void Face() => boss?.TrackTarget(() => Tank, face: true);

    // For a cast or a turn the mechanic scripts; the target stays.
    public void StopFacing() => boss?.KeepFacing(null);

    // The strat's own swap. A tank who took the boss by hand keeps it, but one who only did this swap
    // early has done it.
    public void SwapTo(PartyRole to)
    {
        if (holder != to)
        {
            if (taken && Living(holder) is not null) return;
            if (Living(to) is not { } next) return;
            // No animation lock: the swap must not hold up the bot's next step.
            if (next is SimPartyNpc bot) bot.PlayAction(JobActions.Provoke, animationLock: 0f);
            holder = to;
            provoker = null;
        }
        taken = false;
    }

    // UNVERIFIED: a quarter of the enmity is taken to be enough for the other tank to come out on top.
    // Whoever shirks without holding the boss only settles a swap already made.
    private void OnShirked(SimCharacter from, SimCharacter to)
    {
        if (from != Tank || to is not ISimPartyMember next || !Tanks.Contains(next.Role) || !to.IsAlive()) return;
        holder = next.Role;
        provoker = null;
        taken = false;
    }

    private void OnProvoked(SimCharacter by)
    {
        if (by is not ISimPartyMember member) return;
        provoker = by;
        if (member.Role == holder) return;
        holder = member.Role;
        taken = true;
    }
}
