using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Core.SimObjects;

// Common base for anything in the simulated world that has a BattleChara behind it
public abstract class SimCharacter : ISimObject, IPositioned
{
    // createMotion gets the character itself, which a derived constructor can't hand its base.
    private protected SimCharacter(Coordinates coordinates, Func<SimCharacter, CharacterMotion> createMotion)
    {
        Coordinates = coordinates;
        Motion = createMotion(this);
        Casting = new SimCast(this, coordinates);
    }

    // Authoritative list of statuses for character. In-game status list can be be little different and it's ok by design.
    private readonly List<SimStatus> statusList = [];

    // A status on it holds the others' timers (SimStatus.HoldingOtherTimers); set each tick before they run.
    internal bool StatusTimersHeld { get; private set; }

    // Null once the character has no native object to stand for (despawned).
    internal abstract IBattleCharaProxy? Proxy { get; }

    private protected CharacterMotion Motion { get; }

    internal SimCast Casting { get; }

    protected readonly Coordinates Coordinates;

    public virtual bool IsActive => Proxy is { Exists: true };

    // True while the character is rooted by an in-progress action (cast bar up or
    // release animation still playing): an ordered walk holds in place until it ends.
    // Types that simulate casts (SimEnemy) override it.
    public virtual bool AnimationLock => false;

    public GameObjectId GameObjectId => Proxy?.GameObjectId ?? default;
    public float HitboxRadius => Proxy?.HitboxRadius ?? 0f;
    public uint EntityId => Proxy?.EntityId ?? 0u;

    // For an NPC that wears this character's look (TEA's Fate Projections).
    public NpcAppearance? Appearance => Proxy?.Appearance;

    public virtual void Tick(float deltaSeconds)
    {
        StatusTimersHeld = statusList.Any(s => s.IsActive && s.HoldsOtherTimers);
        statusList.Update(deltaSeconds);
        RunAfterStatusTick();
        FlushStatusList();
        Casting.Tick(deltaSeconds);
        Motion.Tick(deltaSeconds, new MotionGates(this.IsAlive(), MovementLocked, AnimationLock, SpeedFactor));
        confusedChaseHold = MathF.Max(0f, confusedChaseHold - deltaSeconds);
    }

    // The status list can't change while it ticks.
    private readonly List<Action> afterStatusTick = [];

    internal void AfterStatusTick(Action action) => afterStatusTick.Add(action);

    private void RunAfterStatusTick()
    {
        if (afterStatusTick.Count == 0) return;
        var due = afterStatusTick.ToList();
        afterStatusTick.Clear();
        if (!this.IsAlive()) return;
        foreach (var action in due) action();
    }

    private float confusedChaseHold;

    // A confused character (ActorControl.Confused) chases its nearest ally; this stands the chase
    // still for a while, as a mechanic's own pause. A forced move in flight holds it too.
    public void HoldConfusedChase(float seconds) => confusedChaseHold = MathF.Max(confusedChaseHold, seconds);

    internal bool ConfusedChaseHeld => confusedChaseHold > 0f || Motion.IsForcedMoving;


    public virtual void Despawn()
    {
        try
        {
            EndStatuses(null);
        }
        finally
        {
            Motion.Clear();
        }
    }

    // Set by whoever seats or spawns the character in a world.
    internal SimEvents? SimEvents { get; set; }

    private void EndStatuses(StatusLossReason? reason, ushort? except = null)
    {
        try
        {
            foreach (var status in statusList)
                if (status.StatusId != except) Teardown.Run("status end", () => status.End(reason));
        }
        finally
        {
            var kept = statusList.Where(s => s.IsActive && s.StatusId == except).ToList();
            statusList.Clear();
            foreach (var status in kept) statusList.Add(status);
        }
    }

    // Retries a revive that a teardown failure left half done; false while it is still down.
    internal bool TryRevive()
    {
        if (!Dead) return true;
        var revived = false;
        Teardown.Run("revive", () =>
        {
            Revive();
            revived = true;
        });
        return revived;
    }

    // The one status that is the character's own rather than the run's.
    private protected virtual ushort? OwnStatus => null;

    // -------------------------
    // Location Subsystem
    // -------------------------

    // What mechanics and the AI read, like the server's position; CharacterMotion says where each
    // kind of character gets it.
    public Vector3 Position => Motion.Position;
    public float Rotation => Motion.Rotation;

    // Where this client shows the character: for what isn't the server's to judge.
    internal Vector3 BodyPosition => Motion.BodyPosition;

    // Yalms (XZ) between Position and the model at the start of the last tick.
    public float ModelDivergence => Motion.ModelDivergence;
    public float MaxModelDivergence => Motion.MaxModelDivergence;

    // Teleport: an ActorSetPos.
    public void SetPosition(Vector3 position)
    {
        OnTakenAlong();
        Motion.SetPosition(position);
    }

    public void SetPosition(Placement placement)
    {
        OnTakenAlong();
        Motion.SetPlacement(placement);
    }
    public void SetRotation(float rotation) => Motion.SetPlacement(new Placement(BodyPosition, rotation));

    public void TurnTo(float rotation) => Motion.TurnTo(rotation);
    public void Face(Vector3? target)
    {
        if (target is { } t) Motion.Face(AsAimed(t));
    }
    public void Face(IPositioned? target) => Face(target?.Position);

    // While a status locks movement only forced moves run (a forced Follow included); an AI order
    // is dropped, not deferred.
    public void MoveTo(Vector3 target, float speed = 6f, float? finalRotation = null) => MoveTo(new WalkOrder(target, speed, finalRotation) { Rush = true });
    internal void MoveTo(WalkOrder order)
    {
        if (this.IsAlive() && !MovementLocked) Motion.MoveTo(AsFollowed(order));
    }

    // What a character makes of an order: a bot's habits (BotHabits) bend it.
    private protected virtual WalkOrder AsFollowed(WalkOrder order) => order;
    private protected virtual Vector3 AsAimed(Vector3 target) => target;

    // Something other than an order says where it stands from here.
    private protected virtual void OnTakenAlong() { }

    public void MoveTo(Placement p) => MoveTo(p.Position);
    public void StopMoving()
    {
        OnTakenAlong();
        Motion.Stop();
    }

    public void Intercept(SimTether? tether, float margin = 3f)
    {
        if (MovementLocked) return;
        OnTakenAlong();
        Motion.Intercept(tether, margin);
    }
    public bool IsIntercepting => Motion.IsIntercepting;
    public Vector3? MoveDestination => Motion.Destination;
    internal bool AtEase => Motion.AtEase && !MovementLocked;

    // An AI order; a mechanic that takes control uses ForceFollow. A null or dead target releases it.
    public void Follow(SimCharacter? target = null, float speed = 6f)
    {
        if (MovementLocked && target.IsAlive()) return;
        if (target is not null) OnTakenAlong();
        Motion.Follow(target, speed);
    }

    // Forced movement says what the mechanic does; the motion sends what retail shows for this kind
    // of character. Each call below names the replay packets it stands for and what the sim sends:
    // the local player gets the packet retail sends the pushed player; a bot gets what a replay shows
    // for another player, ActorMoves its own client reports (flag 0x08 on a slide). A KO'd character
    // isn't moved.

    // Replay: ActionEffect entry 0x1F on the target, value = Knockback row; for a Direction 6 row
    // also ActorControlSelf 0xE1 to the pushed player; for an NPC, the NPC knockback packet. Usually
    // reached through an EnemyAction's Knockback(knockbackId) effect, which also puts the entry in
    // the ActionEffect.
    // Sim: player - nothing (the client slides itself from the entry), or 0xE1 for Direction 6;
    // bot - ActorMove slide with flag 0x08; NPC - the NPC knockback packet.
    public void Knockback(Vector3 source, uint knockbackRow)
    {
        if (Natives.Data.Knockback(knockbackRow) is { } row) Force(new ForcedMove.Knockback(source, row));
    }

    // Replay: ActorControlSelf 0xE1 to the pushed player with no Knockback entry in the
    // ActionEffect; p1 heading, p2 distance x10000, p3 duration x10000. Away from a caster through
    // an EnemyAction's Push(distance, speed) effect (UMAD Vacuum Wave).
    // Sim: player - 0xE1; bot - ActorMove slide with flag 0x08; NPC - the NPC knockback packet.
    public void Push(float heading, float distance, float durationSeconds)
        => Force(new ForcedMove.Push(heading, distance, durationSeconds));

    public void Push(Vector3 source, float distance, float durationSeconds)
        => Force(new ForcedMove.PushAway(source, distance, durationSeconds));

    // Replay: ActorControl 0xF1 on the carried character, p1/p2 the quantized destination (UMAD P1
    // arrows); chained carries ~1s apart, each after the first following 0xE5 WarpEnd.
    // Sim: 0xF1 for player and bot alike; no ActorMove while it plays.
    public void CarryTo(Vector3 destination, ushort? timeline = null) => Force(new ForcedMove.Carry(destination, timeline));

    // Replay (FRU P2 Frost Armor): ActorControl 0xDF on every sliding player, p1/p2 the quantized
    // destination and the slide's heading, p4 ActionTimeline icefloor_short.
    // Sim: 0xDF for player and bot alike; no ActorMove while it plays.
    public void IceSlideTo(Vector3 destination, float durationSeconds) => Force(new ForcedMove.IceSlide(destination, durationSeconds));

    // A mechanic's snap, which a remote player's own client has to make; SetPosition is the
    // engine-side one. Replay and sim: ActorSetPos.
    public void TeleportTo(Placement placement) => Motion.Force(new ForcedMove.Teleport(placement));

    // Replay (TEA's Ordained statuses): ActorControlSelf 0x602 to the marched player about every
    // 0.25s, the next point on a straight line with its heading and speed, then 0x603 at the end;
    // another player's march is ActorMoves. Sim: player - those ActorControlSelfs (UNVERIFIED how
    // the client walks on them); bot - ActorMoves; a remote player - its own client marches it.
    public void MarchTo(Vector3 destination, float speed) => Force(new ForcedMove.March(destination, speed));

    // Replay (UMAD P1 Confusion): the confused player's own movement, nothing that names the
    // target. Live, never in a replay: forced-move end + follow {target, 1} to the confused player
    // about every 0.1s, which only turns them; what walks them in retail is UNVERIFIED. A null or
    // dead target releases it, which always applies.
    // Sim: player - forced-move end + approach {range, target}, which the client walks itself;
    // bot - ActorMoves of the navigator's chase.
    public void ForceFollow(SimCharacter? target, float speed = 6f)
    {
        if (target is not null) OnTakenAlong();
        if (this.IsAlive() || target is null) Motion.Force(new ForcedMove.Follow(target.IsAlive() ? target : null, speed));
    }

    private void Force(ForcedMove move)
    {
        if (!this.IsAlive()) return;
        OnTakenAlong();
        Motion.Force(move);
    }

    internal bool WalksWith(INavigated walker) => ReferenceEquals(Motion, walker);


    // target: whom a marker on the caster points at, for a line stack drawn from it.
    public void AttachLockonVfx(uint lockonId, SimCharacter? target = null) => ActorControl.HeadMarker(lockonId, target?.EntityId);

    // FIXME: minor, keep track of tethers and slots attached to character
    public bool HasTetherInSlot0(ushort tetherId)
        => Proxy is { Exists: true } chara && chara.GetTetherId(0) == tetherId;

    // -------------------------
    // Status Subsystem
    // -------------------------

    // New, or refreshed in place: a positive duration restarts the countdown, nothing is lost, and the
    // gain is announced again, as retail does on a reapply.
    // statusParam: for a stacking status (sheet MaxStacks > 0), the stacks to add, default 1, capped
    // at MaxStacks; for any other status, its param (a transformation, a VFX variant…), default 0.
    // sourceObject tells apart same-id instances from different appliers (UMAD P1 Tele-portent applies
    // the same id twice with separate expiries).
    public SimStatus AddStatus(ushort statusId, float duration = 0f, ushort? statusParam = null, GameObjectId sourceObject = default)
        => AddStatus(statusId, duration, statusParam, sourceObject, announceGain: true, hidden: false, listed: true, appliedBy: null);

    // In effect now, shown once revealed (SimStatus.Reveal). Refreshing one already shown shows at once.
    internal SimStatus AddUnseenStatus(ushort statusId, float duration, ushort? statusParam)
        => AddStatus(statusId, duration, statusParam, default, announceGain: true, hidden: true, listed: true, appliedBy: null);

    // An action's effect: its ActionEffect carries the gain unless announceGain, and `hidden` keeps a
    // new status out of the status list until SimStatus.Reveal; refreshing one the client already
    // shows ignores it. listed false: the client learns of it from the action's EffectResult, with no
    // status list.
    internal SimStatus AddStatusFromAction(ushort statusId, float duration, ushort? statusParam, bool hidden, bool announceGain, bool listed,
        EnemyAction action, SimCharacter caster)
        => AddStatus(statusId, duration, statusParam, default, announceGain, hidden, listed, (action, caster));

    private SimStatus AddStatus(ushort statusId, float duration, ushort? statusParam, GameObjectId sourceObject, bool announceGain, bool hidden,
        bool listed, (EnemyAction Action, SimCharacter Caster)? appliedBy)
    {
        Core.DiagnosticLog.Info($"[SimCharacter] AddStatus: {DiagnosticName} gets status {statusId} (duration={duration:F1}, statusParam={statusParam?.ToString() ?? "default"}, source=0x{sourceObject.ObjectId:X}).");
        var existing = FindStatus(statusId, sourceObject);
        var previous = existing?.Stacks ?? 0;
        var param = SimStatus.IsStacking(statusId)
            ? (ushort)Math.Clamp(previous + (statusParam ?? 1), 1, (int)Natives.Data.Status(statusId)!.MaxStacks)
            : statusParam ?? 0;
        var status = existing ?? SpawnStatus(statusId, duration, param, sourceObject, announceGain, hidden, listed);
        if (existing is not null)
        {
            existing.Refresh(duration, param);
            if (existing.Slot >= 0 && !existing.Hidden)
            {
                if (listed) statusListChanged = true;
                if (announceGain && !unannouncedGains.Contains(existing)) unannouncedGains.Add(existing);
            }
        }
        SimEvents?.Raise(new StatusAdded(this, statusId, (ushort)status.Stacks, (ushort)previous, appliedBy?.Action, appliedBy?.Caster));
        if (this is ISimPartyMember && HasStatus(PaeanBarrier) && Natives.Data.Status(statusId) is { CanDispel: true }) StopWithPaean(statusId, sourceObject);
        return status;
    }

    // The barrier of The Warden's Paean takes the next debuff that could be cleansed, and is gone with it. A moment later, as
    // whoever gave the debuff still has their hands on it.
    private const ushort PaeanBarrier = 866;

    private void StopWithPaean(ushort statusId, GameObjectId sourceObject)
    {
        RemoveStatus(PaeanBarrier);
        Plugin.Game.Events.AddLasting(0f, () => RemoveStatus(statusId, sourceObject: sourceObject));
    }

    // For logging: the party role when available, else the type name.
    private string DiagnosticName => (this as ISimPartyMember)?.Role.ToString() ?? GetType().Name;

    // One the spawn packet already carried: tracked like any other, with nothing sent for it.
    private protected SimStatus AddStatusFromSpawn(ushort statusId, ushort statusParam)
    {
        var status = new SimStatus(this, statusId, 0f, statusParam, default, FreeStatusSlot(statusId), hidden: false);
        statusList.Add(status);
        return status;
    }

    // A status of the same exclusion group gives up its slot to the new one, with no loss of its own,
    // once the new one shows.
    private SimStatus SpawnStatus(ushort statusId, float duration, ushort param, GameObjectId sourceObject, bool announceGain, bool hidden,
        bool listed)
    {
        var replaced = ExcludedBy(statusId);
        var slot = replaced is { Slot: >= 0 } ? replaced.Slot : FreeStatusSlot(statusId);
        var status = new SimStatus(this, statusId, duration, param, sourceObject, slot, hidden, replaced, listed);
        statusList.Add(status);
        if (status.Slot < 0 || hidden) return status;
        if (listed) statusListChanged = true;
        if (announceGain) unannouncedGains.Add(status);
        return status;
    }

    private const int StatusSlots = 60;

    private SimStatus? ExcludedBy(ushort statusId)
        => Natives.Data.Status(statusId) is { ExclusionGroup: not 0 and var group }
            ? statusList.FirstOrDefault(s => s.IsActive && s.StatusId != statusId && Natives.Data.Status(s.StatusId)?.ExclusionGroup == group)
            : null;

    // The lowest free slot, as the server fills them. Ids without a sheet row get none: the party
    // list and nameplates look the row up.
    private int FreeStatusSlot(ushort statusId)
    {
        if (SimOnlyStatus.Is(statusId) || Natives.Data.Status(statusId) is null) return -1;
        for (var slot = 0; slot < StatusSlots; slot++)
            if (!statusList.Any(s => s.IsActive && s.Slot == slot))
                return slot;
        return -1;
    }

    private bool statusListChanged;
    private readonly List<SimStatus> unannouncedGains = [];

    internal void StatusListChanged(SimStatus? gained = null)
    {
        statusListChanged = true;
        if (gained is not null && !unannouncedGains.Contains(gained)) unannouncedGains.Add(gained);
    }

    // Once per tick, however many statuses changed. A status removed and re-added within one tick
    // keeps its slot, so the client sees a refresh and doesn't replay the gain effects.
    private void FlushStatusList()
    {
        if (statusListChanged || healthDirty) SendStatusList(CurrentHealth(), Proxy?.Mana ?? 0);
        foreach (var status in unannouncedGains)
            if (status.IsActive)
                ActorControl.GainEffect(status.StatusId, status.StatusParam);
        unannouncedGains.Clear();
    }

    // The HP the client is shown: the sim's own once RealHealth is on and it has an actor to read max HP from.
    private uint CurrentHealth()
    {
        if (Health is { } health) return health.Hp;
        return Proxy?.Health ?? 0;
    }
    private bool RealHealthOn => DamageModel.Active;
    private HealthState? health;
    private bool healthDirty;

    // The sim's HP for this character, built from the actor's max HP the first time RealHealth is on.
    // Null while RealHealth is off or there is no actor, so the client's own HP stands.
    internal HealthState? Health
    {
        get
        {
            // An enemy's HP is the damage race's: a state of its own would go out stale with its next status.
            if (!RealHealthOn || this is not ISimPartyMember) return null;
            if (health is null && Proxy is { Exists: true, MaxHealth: > 0 } chara)
            {
                // The player's own actor keeps its unsynced HP, in an inn: a synced duty's pool stands in for it.
                var max = this is ISimPartyMember { Role: var role } && Plugin.Game?.World.DutyLevel == DoppelHealth.Level80 ? DoppelHealth.MaxHealthFor(role, DoppelHealth.Level80) : chara.MaxHealth;
                health = new HealthState(max, chara.MaxHealth == max ? chara.Health : max);
                if (chara.MaxHealth != max) ShowPool(max);
            }
            return health;
        }
    }

    // The sim's pool isn't the one the client has for this actor.
    private protected virtual void ShowPool(uint max) { }

    // Marks the status list to go out on the next tick with the health the HealthState now holds.
    internal void HealthChanged() => healthDirty = true;

    // What a hit would do to the sim's HP as things stand, without touching it: a copy of the state
    // takes a hit of `amount` up to `absorbable` from the shields first. Null while the sim has no HP.
    internal (int HpLoss, int Absorbed, bool Dead)? PredictHit(int amount, int absorbable)
    {
        if (Health is not { } state) return null;
        var copy = new HealthState(state.MaxHp, state.Hp);
        foreach (var absorb in state.Absorbs) copy.AddAbsorb(absorb.StatusId, absorb.Amount);
        var (hpLoss, absorbed, _) = copy.Damage(amount, absorbable);
        return (hpLoss, absorbed, copy.Dead);
    }

    // Applies an already-mitigated hit to the sim's HP, up to `absorbable` from the shields. Returns what
    // landed and the shield statuses the hit emptied, which have been removed from the sim. `standing`:
    // the buckets the hit was worked out against; those still there (same status, same amount) soak
    // it, so a bucket granted after it was worked out is never counted. A bucket the hit empties takes
    // its status off and still tells the status's broken hook (the next Haima stack, Dark Arts).
    internal (int HpLoss, int Absorbed, List<ushort> Emptied) TakeDamage(int amount, int? absorbable = null, IReadOnlyList<(SimStatus Status, int Amount)>? standing = null)
    {
        if (Health is not { } state) return (0, 0, []);
        if (standing is not null) absorbable = Math.Min(absorbable ?? int.MaxValue, standing.Where(s => state.Absorbs.Contains(new Absorb(s.Status.StatusId, s.Amount))).Sum(s => s.Amount));
        var held = ActiveStatuses;
        var result = state.Damage(amount, until: absorbable);
        if (result.HpLoss > 0 || result.Absorbed > 0) healthDirty = true;
        foreach (var statusId in result.Emptied) RemoveStatus(statusId);
        foreach (var statusId in result.Emptied)
            if (held.FirstOrDefault(s => s.StatusId == statusId && !s.IsActive) is { } status)
                StatusReactions.BreakThrough(this, status);
        if (result.HpLoss > 0) DamageModel.NotifyDamaged(this, result.HpLoss);
        return result;
    }

    // Soaks the part of a hit that has to be measured in buckets the status list no longer carries: the
    // standing buckets whose status broke at resolve. Returns what it soaked and the statuses it emptied.
    internal (int Absorbed, List<ushort> Emptied) AbsorbShield(int amount, IReadOnlyList<(SimStatus Status, int Amount)> standing)
    {
        if (Health is not { } state || amount <= 0) return (0, []);
        var absorbed = 0;
        var emptied = new List<ushort>();
        foreach (var (status, _) in standing)
        {
            if (absorbed >= amount) break;
            if (status.IsActive && HasStatus(status.StatusId)) continue;
            var (soak, gone) = state.Drain(amount - absorbed, [status.StatusId]);
            absorbed += soak;
            emptied.AddRange(gone);
        }
        if (absorbed > 0) healthDirty = true;
        foreach (var statusId in emptied.Distinct())
        {
            if (!HasStatus(statusId)) continue;
            RemoveStatus(statusId);
            if (ActiveStatuses.FirstOrDefault(s => s.StatusId == statusId && !s.IsActive) is not { } ended) continue;
            StatusReactions.BreakThrough(this, ended);
        }
        return (absorbed, emptied);
    }

    internal int HealBy(int amount)
    {
        if (Health is not { } state) return 0;
        var restored = state.Heal(amount);
        if (restored > 0) healthDirty = true;
        LivingDead.Healed(this, restored);
        return restored;
    }

    internal void ShowTick(int amount, SimCharacter? source)
    {
        if (Proxy is { Exists: true } chara) chara.ShowHit(0, amount, source?.Proxy, critical: false, direct: false);
    }

    // The heal's number, all of it: what goes over the max shows too, as in game.
    internal void ShowHeal(uint actionId, int amount, SimCharacter? source, bool critical)
    {
        if (Health is { Hp: > 0 } && Proxy is { Exists: true } chara) chara.ShowHeal(actionId, amount, source?.Proxy, critical);
    }

    // Opens or adds to the status's shield bucket; nothing happens while there is no sim HP.
    internal void AddAbsorb(ushort statusId, int amount) => Health?.AddAbsorb(statusId, amount);

    // Drops the status's bucket, for a shield taken off by something other than being used up.
    internal void DropAbsorb(ushort statusId) => Health?.RemoveAbsorb(statusId);

    // Puts the sim's HP back to full on the next status list; a character with no HealthState is unaffected.
    private void ResetHealth()
    {
        if (Health is not { } state) return;
        state.Reset();
        healthDirty = true;
    }

    // The client runs its timers down through a pause; each frame of it puts them back to the run's.
    internal void HoldStatusTimes()
    {
        if (Dead || Proxy is not { } chara) return;
        foreach (var status in statusList)
            if (status is { IsActive: true, Hidden: false, Slot: >= 0, RemainingTime: > 0f })
                chara.HoldStatusTime(status.Slot, status.StatusId, status.RemainingTime);
    }

    // When RealHealth is off this is the proxy's HP, as it always was. On, the sim's own HP goes out; the
    // client only learns HP from the status list, so the list is the one place health is written.
    private protected void SendStatusList(uint health, uint mana)
    {
        statusListChanged = false;
        healthDirty = false;
        if (Proxy is not { } chara) return;
        var slots = new StatusSlot[StatusSlots];
        foreach (var status in statusList)
            if (status.IsActive && status.Slot >= 0 && !status.Hidden)
                slots[status.Slot] = new StatusSlot(status.StatusId, status.StatusParam, status.RemainingTime, (status.ShownSource ?? status.SourceObject).ObjectId);
        var shield = Mitigation.ShieldFraction(this);
        chara.ReceiveStatusList(slots, health, mana, (byte)Math.Clamp(shield * 100f, 0f, 100f));
    }

    // The same, with the HP the sim holds once RealHealth is on.
    private protected void SendHealth() => SendStatusList(CurrentHealth(), Proxy?.Mana ?? 0);

    // The whole status, or `stacks` of it; a non-stacking status, or its last stack, ends it.
    public void RemoveStatus(ushort statusId, int? stacks = null, GameObjectId sourceObject = default)
    {
        if (FindStatus(statusId, sourceObject) is not {} status) return;
        if (stacks is { } count && SimStatus.IsStacking(statusId) && status.Stacks > count)
        {
            status.Refresh(0f, (ushort)(status.Stacks - count));
            if (status.Slot >= 0 && !status.Hidden) statusListChanged = true;
            return;
        }
        Core.DiagnosticLog.Info($"[SimCharacter] RemoveStatus: {DiagnosticName} loses status {statusId}.");
        status.Despawn();
    }

    public SimStatus? FindStatus(ushort statusId, GameObjectId sourceObject = default)
    {
        foreach (var status in statusList)
        {
            if (status.IsActive && status.StatusId == statusId && status.SourceObject == sourceObject)
                return status;
        }
        return null;
    }

    // Weakness, Brink of Death, Damage Down (level 100 and older duties), Walking Dead.
    private static readonly ushort[] OutlastsThePhase = [43, 44, 2911, 1016, 811, LivingDead.UndeadRebirth];

    // UNVERIFIED: that retail takes off every debuff as a phase ends early.
    internal void RemoveAilments()
    {
        foreach (var status in ActiveStatuses)
            if (Natives.Data.Status(status.StatusId) is { Detrimental: true } && !OutlastsThePhase.Contains(status.StatusId)) status.Despawn();
    }

    public bool HasStatus(ushort statusId) => FindStatus(statusId) != null;

    private readonly HashSet<Designation> designations = [];

    public void Designate(Designation designation) => designations.Add(designation);

    public bool IsDesignated(Designation designation) => designations.Contains(designation);

    public IReadOnlyList<(ushort StatusId, ushort Stacks, float RemainingTime)> ActiveStatusSnapshot =>
        statusList.Where(s => s.IsActive).Select(s => (s.StatusId, (ushort)s.Stacks, s.RemainingTime)).ToList();

    public IReadOnlyList<SimStatus> ActiveStatuses => statusList.Where(s => s.IsActive).ToList();

    internal float SpeedFactor => MovementSpeed.Factor(statusList);

    // A status's Lock* flags don't stop anyone client-side: the local player only through the
    // server's conditions (SimPlayer), doppels not at all, so the sheet is read here.
    public bool MovementLocked => AnyActiveStatusRow(row => row.LockMovement || row.LockControl);
    public bool ActionsLocked => AnyActiveStatusRow(row => row.LockActions || row.LockControl);

    private protected bool AnyActiveStatusRow(Func<StatusRow, bool> predicate)
    {
        foreach (var status in statusList)
        {
            if (status.IsActive && Natives.Data.Status(status.StatusId) is { } row && predicate(row))
                return true;
        }
        return false;
    }


    // -------------------------
    // Other Subsystem
    // -------------------------

    public virtual void PlayActionTimeline(ushort timelineId) => ActorControl.PlayActionTimeline(timelineId);

    public void VoiceLine(uint voiceLineId) => ActorControl.PlayVoiceLine(voiceLineId);

    public virtual void SetTargetable(bool targetable) => ActorControl.SetTargetable(targetable);

    public bool Dead { get; private set; }

    // Retail's death, all on one tick: 0x50 first for a death no action dealt (wall, falling off).
    protected bool GoDown(bool byEnvironment)
    {
        if (!MarkDead()) return false;
        if (byEnvironment) ActorControl.WallDeath(Proxy?.MaxHealth ?? 0);
        PlayDeath();
        return true;
    }

    // Split from PlayDeath for a death the client animates later than the server records it.
    protected bool MarkDead()
    {
        if (Dead) return false;
        Dead = true;
        StopMoving();
        if (Proxy is { Exists: true } chara && chara.GetTetherId(0) != 0) ActorControl.ClearTether();
        return true;
    }

    protected void PlayDeath()
    {
        ActorControl.PlayDeathAnimation();
        ActorControl.SetMode(CharacterModes.Dead);
        EndStatuses(StatusLossReason.Died);
        if (Health is { } state) state.SetHp(0);
        SendStatusList(0, 0);
    }

    protected void Revive()
    {
        if (!Dead) return;
        Dead = false;
        try
        {
            ActorControl.Revive();
            ResetHealth();
            if (Proxy is { } chara) SendStatusList(Health is { } state ? state.Hp : chara.MaxHealth, chara.MaxMana);
        }
        catch
        {
            Dead = true;
            throw;
        }
    }

    private const float RaisedHpShare = 0.2f;
    internal const uint RaisedMana = 2000;

    // In the fight; a wipe's revive doesn't count.
    internal int TimesRaised { get; private set; }

    // Raised in the middle of the fight, unlike Revive.
    internal virtual void GetUp(Vector3 at)
    {
        if (!Dead) return;
        Dead = false;
        TimesRaised++;
        // Where they get up first: being put somewhere could cut the animation short.
        SetPosition(new Placement(at, Rotation));
        ActorControl.GetUp();
        Health?.Reset();
        if (Health is { } state) state.SetHp((uint)(state.MaxHp * RaisedHpShare));
        SendStatusList(Health?.Hp ?? Proxy?.MaxHealth ?? 0, RaisedMana);
    }

    // A party member outlives the run: back on its feet at full HP, with nothing the run put on it.
    internal virtual void ClearRunState()
    {
        EndStatuses(null, except: OwnStatus);
        if (OwnStatus is { } own && !HasStatus(own)) AddStatusFromSpawn(own, 0).GrantedBy(this);
        designations.Clear();
        if (ActorControl.Confused) ActorControl.SetConfused(false);
        confusedChaseHold = 0f;
        Motion.Clear();
        if (Dead) Revive();
        else
        {
            ResetHealth();
            if (Proxy is { } chara) SendStatusList(Health is { } state ? state.Hp : chara.MaxHealth, chara.MaxMana);
        }
    }

    private ActorControl? actorControl;
    public ActorControl ActorControl => actorControl ??= new ActorControl(() => Proxy);
}
