using System;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.SimObjects;

public sealed class SimPlayer : SimCharacter, ISimPartyMember
{
    private readonly PlayerMotion motion;
    private readonly StratWalks walks;

    internal SimPlayer(Coordinates coordinates, ObstacleField obstacles, StratWalks walks)
        : base(coordinates, self => new PlayerMotion(coordinates, self.ActorControl, obstacles))
    {
        motion = (PlayerMotion)Motion;
        this.walks = walks;
    }

    private protected override WalkOrder AsFollowed(WalkOrder order)
    {
        walks.Order(this, SpeedFactor, order);
        return order;
    }

    private protected override void OnTakenAlong() => walks.Lose(Role);

    public PartyRole Role { get; set; }

    internal PlayerLink Link => motion.Link;

    // Seconds the client goes on moving its player by itself.
    internal float ForcedMoveLeft => motion.HoldLeft;

    public int AutoAttackSwings { get; private set; }
    internal void CountAutoAttackSwing() => AutoAttackSwings++;

    // The tank stance, which outlives a death and a restart. The real one, held on entering the zone,
    // is shown again on leaving: the server never heard of any change to it.
    internal ushort? Stance { get; set; }
    private ushort? realStance;
    private protected override ushort? OwnStatus => Stance;

    internal void EnterWithStance(ushort? stance)
    {
        realStance = Stance = stance;
        if (stance is { } status) AddStatusFromSpawn(status, 0).GrantedBy(this);
    }

    // ping: the simulated round trip, 0 for none.
    internal void TickLink(float deltaSeconds, float ping) => motion.TickLink(deltaSeconds, ping);

    // For stillness/movement mechanics: IsMoving = movement input, a jump, any action, or an
    // in-flight debug-bot MoveTo; IsActing also counts auto-attacks. Forced false while KO'd.
    public bool IsMoving { get; private set; }
    public bool IsActing { get; private set; }

    internal override IBattleCharaProxy Proxy => Natives.BattleCharas.LocalPlayer;

    // What the client had before a synced duty's pool took its place for the run, so the bar fills as it would there.
    private uint? realMaxHealth;

    private protected override void ShowPool(uint max)
    {
        realMaxHealth ??= Proxy.MaxHealth;
        Proxy.SetHealth(max, max);
    }

    public byte ClassJob => Proxy.ClassJob;

    public void UseAction(uint actionId, SimCharacter? target = null)
    {
        if (!DebugBotControl.Enabled || Dead || ActionsLocked) return;
        JobActions.ApplyEffects(this, actionId, (ulong)(target ?? this).GameObjectId, Random.Shared);
        if (target is SimEnemy enemy) enemy.NoteAttack(this);
    }

    public override void Tick(float deltaSeconds)
    {
        base.Tick(deltaSeconds);
        SyncStatusAffliction();
        Natives.PlayerInput.HoldMovement = !Dead && AnyActiveStatusRow(row => row.Id == FloatingFetters);
        SampleActivity();
    }

    // Compared against the client every tick, so a PlayerStateFlags from the real server that
    // clears it is undone on the next one.
    private void SyncStatusAffliction()
    {
        var status = AnyActiveStatusRow(row => row.LockMovement || row.LockActions);
        var control = AnyActiveStatusRow(row => row.LockControl);
        var conditions = Natives.PlayerConditions;
        if (conditions.StatusAffliction != status || conditions.ControlAffliction != control)
            conditions.SetAfflictions(status, control);
    }

    // The sheet doesn't mark it as locking movement, but it does; actions stay free.
    private const ushort FloatingFetters = 2304;

    private void SampleActivity()
    {
        var hooks = Natives.PlayerInput;
        // Drained every frame, even while dead, so a stale press can't carry over.
        var actedThisFrame = hooks.PollActionUsed();
        if (Dead)
        {
            IsMoving = false;
            IsActing = false;
            return;
        }
        IsMoving = hooks.MovementInputActive || actedThisFrame || hooks.IsJumping || motion.IsMoving || motion.IsHeld;
        // The press is one frame, but the whole cast bar counts: an Acceleration Bomb landing
        // mid-cast catches the player acting, exactly as it would in the fight.
        IsActing = IsMoving || hooks.IsAutoAttacking || Proxy.IsCasting;
    }

    public void OnKilled(bool byEnvironment)
    {
        GoDown(byEnvironment);
    }

    public override void Despawn()
    {
        Teardown.Run("player despawn", base.Despawn);
        Natives.PlayerInput.HoldMovement = false;
        Teardown.Run("player stance", () =>
        {
            if (realStance is { } stance) AddStatusFromSpawn(stance, 0).GrantedBy(this);
        });
        Teardown.Run("player statuses", () =>
        {
            if (Dead) Revive();
            else if (Health is { } state)
            {
                // Leaving gives the client back its own full HP, not the HP the run left the sim with.
                state.Reset();
                SendHealth();
            }
            else SendStatusList(Proxy.Health, Proxy.Mana);
        });
        Teardown.Run("player max HP", () =>
        {
            if (realMaxHealth is not { } max) return;
            realMaxHealth = null;
            Proxy.SetHealth(max, max);
            SendStatusList(max, Proxy.Mana);
        });
        if (Natives.PlayerConditions is { StatusAffliction: true } or { ControlAffliction: true })
            Natives.PlayerConditions.SetAfflictions(false, false);
    }
}
