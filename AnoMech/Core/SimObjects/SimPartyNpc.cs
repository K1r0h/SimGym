using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.SimObjects;

public sealed class SimPartyNpc : SimNpc, ISimPartyMember
{
    public PartyRole Role { get; set; }
    public byte ClassJob { get; }
    public string DisplayName { get; }

    private readonly BotHabits habits;
    private readonly StratWalks walks;

    internal SimPartyNpc(IBattleCharaProxy proxy, Coordinates coordinates, PartyRole role, byte classJob, string name, ObstacleField obstacles, BotHabits habits, StratWalks walks)
        : base(proxy, coordinates,
            self => new SimulatedMotion(() => self.Proxy, coordinates, self.ActorControl, obstacles, turnSpeed: null, npc: false))
    {
        Role = role;
        ClassJob = classJob;
        DisplayName = name;
        this.habits = habits;
        this.walks = walks;
    }

    // How long a bot stands before it turns to the boss, and how far off that facing it lets pass.
    private const float TurnsToBossAfter = 0.2f;
    private const float BossFacingSlack = 0.1f;

    // The strat or a mechanic turned it somewhere, which holds until it walks again.
    private bool aimed;
    private float idleFor;

    private protected override WalkOrder AsFollowed(WalkOrder order)
    {
        // A sidestep is the bot's own, and doesn't turn it.
        if (!order.Sidesteps) aimed = order.FinalRotation is not null;
        return habits.Follow(this, order);
    }

    private protected override void OnTakenAlong() => walks.Lose(Role);

    private protected override Vector3 AsAimed(Vector3 target)
    {
        aimed = true;
        return habits.Aim(this, target);
    }

    public override void Tick(float deltaSeconds)
    {
        habits.Fidget(this);
        base.Tick(deltaSeconds);
        FaceBoss(deltaSeconds);
    }

    // Kept, because a bot enters combat before its actor has arrived.
    private bool weaponDrawn;

    internal void SetWeaponDrawn(bool drawn)
    {
        weaponDrawn = drawn;
        ActorControl.SetWeaponDrawn(drawn);
    }

    private void FaceBoss(float deltaSeconds)
    {
        idleFor = AtEase && this.IsAlive() ? idleFor + deltaSeconds : 0f;
        if (aimed || idleFor < TurnsToBossAfter || habits.BossFor(this) is not { } boss) return;
        var facing = this.Placement().Face(boss).Rotation;
        if (MathF.Abs(MathF.IEEERemainder(facing - Rotation, MathF.Tau)) > BossFacingSlack) TurnTo(facing);
    }

    internal override void ClearRunState()
    {
        base.ClearRunState();
        ActorControl.SetWeaponDrawn(weaponDrawn);
        aimed = false;
        idleFor = 0f;
    }

    internal override void GetUp(Vector3 at)
    {
        base.GetUp(at);
        ActorControl.SetWeaponDrawn(weaponDrawn);
        idleFor = 0f;
    }

    // A bot's button press: the animation, then the same JobActions effects a player's press applies.
    public void UseAction(uint actionId, SimCharacter? target = null)
    {
        if (!this.IsAlive() || ActionsLocked) return;
        PlayAction(actionId, target: target);
        JobActions.ApplyEffects(this, actionId, (ulong)(target ?? this).GameObjectId, Random.Shared);
        if (target is SimEnemy enemy) enemy.NoteAttack(this);
    }

    public override void Despawn()
    {
        base.Despawn();
    }

    protected override void OnPacketSpawned(IBattleCharaProxy chara)
    {
        if (Plugin.Config.RealHealth && DoppelHealth.MaxHealthFor(Role, Plugin.Game?.World.DutyLevel ?? 100) is var max) chara.SetHealth(max, max);
        ActorControl.ZoneIn();
        if (weaponDrawn) ActorControl.SetWeaponDrawn(true);
    }

    // Whether it could press a button at all right now.
    internal bool CanAttack => this.IsAlive() && Proxy is { Exists: true } && !Motion.IsForcedMoving && !ActorControl.Confused
                               && !AnyActiveStatusRow(row => row.LockActions || row.LockControl || row.Transfiguration);

    public void OnKilled(bool byEnvironment)
    {
        Casting.ClearTheWay();
        GoDown(byEnvironment);
    }
}
