using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Text;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Scenarios;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.SimObjects;

// Holds the live game state Game manipulates, in two lifetimes: Map and Party last the zone stay,
// the children (enemies, tethers, waymarks, ...) one run, gone in Despawn. Spawn entry points
// (ApplyParty, SpawnEnemy, Tether, PlaceWaymarks, EnforceArenaBoundary) construct the SimObject
// and register it for teardown. Zone loading and map effects go through world.Map.
public sealed class SimWorld : ISimObject, IDisposable
{
    // Ownership
    private readonly SimChildren children = new();
    private readonly EnemyList enemyList = new();

    // Zone loading and map effects entry point.
    public MapController Map { get; } = new();

    // Scenario geometry: areas party bots steer around while moving. Empty by
    // default (straight-line movement). Scenarios mutate it over their timeline
    // (Add/Remove/Clear); bots hold this one instance across runs, cleared on Despawn.
    public ObstacleField Obstacles { get; } = new();

    // No members outside a zone stay. Ticked before the children, which reference it.
    public SimParty Party { get; } = new();
    public IEnumerable<ISimObject> Children => children;
    // Root container — Game owns its lifetime; no parent reaps it.
    public bool IsActive => true;
    public EventScheduler Events { get; }
    // The zone's origin for as long as an InstanceSession holds it; outlives the runs inside it.
    public Vector3 ScenarioOrigin { get; set; }

    // The run's mechanic randomness; engine noise draws from a named Stream instead, so it
    // can't shift these rolls. Replaced per run by Game (see Reseed).
    public Rng Rng { get; private set; } = Rng.Detached;
    private readonly Dictionary<string, Rng> streams = new();

    public void Reseed(int seed)
    {
        Rng = new Rng(seed);
        streams.Clear();
    }

    // This run's independent stream for one consumer, created on first use.
    public Rng Stream(string name)
    {
        if (!streams.TryGetValue(name, out var stream))
            streams[name] = stream = Rng.Fork(name);
        return stream;
    }

    // How the bots follow their strat's orders this run.
    public BotHabits BotHabits { get; }

    // Where the strat wants everybody.
    internal StratWalks StratWalks { get; }

    // Whether a bot is to blame when the run goes wrong.
    internal BotFaults BotFaults { get; }

    // What the bots are seen doing to the boss this run.
    public BotAttacks BotAttacks { get; }

    // Reactive bot healing for runs with real party HP.
    public HealerBot HealerBot { get; }
    public PartyRaises Raises { get; }

    // Per-run gate for real party HP.
    public WorldHealth Health { get; } = new();

    // The party's damage and the enrages it has to beat this run.
    public DamageRace Damage { get; }

    // Converts between scenario-local coordinates (the SimXxx public API) and
    // world/global coordinates (the engine's GameObject->Position). Shared by
    // every SimCharacter (injected as a protected field) and used by spawners
    // for the pre-construction native writes. Reads ScenarioOrigin live.
    public Coordinates Coordinates { get; }

    public SimWorld(EventScheduler events)
    {
        Events = events;
        StratWalks = new StratWalks(events);
        BotFaults = new BotFaults(this);
        BotHabits = new BotHabits(this);
        BotAttacks = new BotAttacks(this);
        HealerBot = new HealerBot(this);
        Raises = new PartyRaises(this);
        Damage = new DamageRace(this);
        Coordinates = new Coordinates(() => ScenarioOrigin);
    }

    // A fixed end is just the character; dynamic ends are End.Passable(...) /
    // End.FarthestPlayer(). `from` hosts the channeling VFX (drawn from → to), so
    // argument order picks the visual direction. The overload pair enforces "at
    // least one fixed end" at compile time: two dynamic ends match neither overload
    // (nor the both-character convenience) and won't compile — no runtime guard.
    public SimTether Tether(SimCharacter? from, ITetherEnd to, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(End.Fixed(from), to, tetherId, duration, debuffStatusId);
    public SimTether Tether(DynamicEnd from, SimCharacter? to, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(from, End.Fixed(to), tetherId, duration, debuffStatusId);
    public SimTether Tether(SimCharacter? a, SimCharacter? b, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(End.Fixed(a), End.Fixed(b), tetherId, duration, debuffStatusId);
    public SimTether TetherFarestPlayer(SimCharacter? a, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(End.Fixed(a), End.FarthestPlayer(), tetherId, duration, debuffStatusId);


    private bool IsTethered(SimCharacter who, ushort tetherId)
        => children.OfType<SimTether>().Any(t => t.IsActive && t.TetherId == tetherId && (t.A == who || t.B == who));

    private SimTether CreateTether(ITetherEnd from, ITetherEnd to, ushort tetherId, float duration, ushort debuffStatusId)
    {
        var tether = new SimTether(from, to, new TetherContext(Party.Find, tetherId, Rng, IsTethered), debuffStatusId, duration, SimEvents);
        children.Add(tether);
        return tether;
    }

    
    public SimEnemy? SpawnEnemy(EnemySpawnConfig config)
    {
        var enemy = SimEnemy.Spawn(config, this);
        if (enemy != null) children.Add(enemy);
        return enemy;
    }

    // In place of the one before.
    internal SimPet? SpawnPet(uint baseId, uint nameId)
    {
        DismissPet();
        var pet = SimPet.Spawn(baseId, nameId, this);
        if (pet != null) children.Add(pet);
        return pet;
    }

    internal void DismissPet()
    {
        foreach (var pet in children.OfType<SimPet>().Where(p => !p.StandsStill).ToList()) pet.Despawn();
    }

    // Earthly Star or a White Mage's bell: it stands where it was put, beside whatever pet there is.
    internal SimPet? SpawnStandingPet(uint baseId, uint nameId, System.Numerics.Vector3 at)
    {
        var pet = SimPet.Spawn(baseId, nameId, this, at);
        if (pet != null) children.Add(pet);
        return pet;
    }

    // One that no phase takes with it as it ends.
    internal SimEnemy? SpawnFixture(EnemySpawnConfig config)
    {
        var enemy = SimEnemy.Spawn(config, this, fixture: true);
        if (enemy != null) children.Add(enemy);
        return enemy;
    }

    private const uint VoidzoneFades = 7;
    private const float VoidzoneFadeSeconds = 3f;

    // A phase is over before its time: what was under way does nothing more to anybody, and what the mechanics put on
    // the field and on the party goes. staying: who still has a part in what follows. The timeline is the caller's.
    public void CallOffMechanics(params SimEnemy?[] staying)
    {
        foreach (var child in children.ToList())
            switch (child)
            {
                case SimEnemy enemy:
                    enemy.CallOffActions();
                    if (!enemy.IsActive || enemy.IsFixture || enemy.Dead || enemy.FadingOut || staying.Contains(enemy)) break;
                    enemy.Follow(null);
                    enemy.StopMoving();
                    if (enemy.Targetable) enemy.SetTargetable(false);
                    enemy.FadeOut();
                    break;
                case SimTether tether:
                    tether.Despawn();
                    break;
                // Those of the territory's own layout are scenery.
                case SimEventObject { IsActive: true, SpawnConfig: { LayoutId: 0, ObjectKind: EventObjectSpawnConfig.EventObject } } thing:
                    thing.DirectorEObjMod(VoidzoneFades);
                    Events.AddLasting(VoidzoneFadeSeconds, thing.Despawn);
                    break;
            }
        Obstacles.Clear();
        Party.CallOffMechanics();
        BotHabits.LetGo();
        StratWalks.Clear();
        SimEvents.Drop();
    }

    // The zone's helpers, spawned at the start of every run as retail spawns them at every pull's.
    internal void SpawnHelperPool(HelperPool pool)
    {
        var config = new EnemySpawnConfig(BNpcBaseId: pool.BNpcBaseId, Level: 1, EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.InvisibleHelper);
        var helpers = Enumerable.Range(0, pool.Count).Select(_ => SpawnFixture(config)).OfType<SimEnemy>().ToList();
        children.SetSingleton(new SimHelperPool(helpers));
    }

    // A pooled cast dropped because every helper was still busy: the zone's pool is too small for
    // what the scenario casts at once.
    public event Action<uint>? HelperPoolExhausted;

    internal void CastFromHelper(SimEnemy parent, EnemyAction action, CastTarget target, Placement at, byte animationVariation)
    {
        if (children.Singleton<SimHelperPool>()?.Cast(parent, action, target, at, animationVariation) == true) return;
        Plugin.Log.Warning($"Helper pool exhausted: {Natives.Data.ActionName(action.ActionId)} ({action.ActionId}) for {parent.DisplayName} dropped.");
        HelperPoolExhausted?.Invoke(action.ActionId);
    }

    // Whose hit it is: the enemy a pooled helper acts for, or the one asked about.
    internal SimEnemy ActingFor(SimEnemy enemy) => children.Singleton<SimHelperPool>()?.ParentOf(enemy) ?? enemy;

    internal void HelperCastCancelled(SimEnemy helper) => children.Singleton<SimHelperPool>()?.Unlink(helper);

    // Allocates an EventObject actor in EventObjectManager's 40-slot pool and
    // wires it to the given EObj sheet row. Mirror of SpawnEnemy for the EObj
    // side of the engine — see SimEventObject / EventObjectSpawn for details.
    public SimEventObject? SpawnEventObject(EventObjectSpawnConfig config)
    {
        var eo = SimEventObject.Spawn(config, Coordinates, Events);
        if (eo != null) children.Add(eo);
        return eo;
    }

    // EventObject tower variant — picks `states[count]` each tick based on how
    // many party members stand within `radius` of the EObj (counts past the
    // array length clamp to the last entry). Bound to the current Party so AI
    // and scenario movement drive the visual.
    public SimTower? SpawnTower(EventObjectSpawnConfig config, ushort[] states, uint stateUnk, float radius)
    {
        var tower = SimTower.Spawn(config, Coordinates, Events, states, stateUnk, radius, Party);
        if (tower != null) children.Add(tower);
        return tower;
    }

    // Places the scenario's waymark layout (scenario-local offsets), replacing any markers already
    // placed.
    public void PlaceWaymarks(IReadOnlyList<Waymark> layout)
        => children.GetOrAdd(() => new SimWaymarks(Coordinates)).Place(layout);

    // Per-frame arena fence centered on ScenarioOrigin. Kills any active
    // party member (player included) who leaves `shape`.
    public void EnforceArenaBoundary(IArenaShape shape, string cause = "Walked out of arena")
        => children.SetSingleton(new SimArenaBoundary(Party, shape, cause));

    // Where the server stops an NPC a knockback pushes: a circle this far from ScenarioOrigin. Set by
    // the zone for the run; without it a push goes its full distance.
    public float? NpcKnockbackStopRadius { get; private set; }

    public void StopNpcKnockbacksAt(float radius) => NpcKnockbackStopRadius = radius;

    // How far an NPC at `position` (scenario-local) pushed away from `from` goes, at most `distance`.
    public float NpcPushDistance(Vector3 position, Vector3 from, float distance)
    {
        if (NpcKnockbackStopRadius is not { } radius) return distance;
        var start = new Vector2(position.X, position.Z);
        var away = start - new Vector2(from.X, from.Z);
        if (away == Vector2.Zero) return distance;
        var direction = Vector2.Normalize(away);
        var along = Vector2.Dot(start, direction);
        var discriminant = along * along - (start.LengthSquared() - radius * radius);
        var toCircle = discriminant <= 0f ? 0f : MathF.Max(0f, -along + MathF.Sqrt(discriminant));
        return MathF.Min(distance, toCircle);
    }

    // Plays for the rest of the run, replacing any track already playing.
    public void PlayBgm(ushort bgmId, float secondsIn = 0f)
        => children.SetSingleton(new SimBgm()).Play(bgmId, secondsIn);

    // What the duty syncs everyone to; the level cap for one that doesn't.
    public byte DutyLevel => Natives.Data.DutyLevel(Map.TerritoryId) ?? MaxLevel;
    public const byte MaxLevel = 100;

    // The fight's own change of track (IBgm.Switch); nothing while music is suppressed. Each client
    // plays its own music, so it belongs in RunInstanceEvents.
    public void SwitchBgm(ushort bgmId) => children.Singleton<SimBgm>()?.Switch(bgmId);

    // True when `local` (scenario-local) is outside the active arena fence; false
    // when the current scenario enforces no boundary.
    public bool IsOutsideArena(Vector3 local)
        => children.Singleton<SimArenaBoundary>()?.Shape.IsOutside(local) ?? false;

    // A scenario message the whole party should see (which arrow was missed, why everyone just
    // died). Printed here and mirrored to peers, which have no other channel for mid-run text.
    public event Action<string>? Announced;

    public void Announce(string text)
    {
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] {text}" });
        Announced?.Invoke(text);
    }

    // The run failed without anyone dying, e.g. a puzzle retail only punishes minutes later. Play
    // the mechanic out as retail does; `freeze` when the scenario can't go on from here, which
    // freezes the run 5s later as a death does.
    public event Action<string, bool>? Failed;

    public void Fail(string reason, bool freeze = false) => Failed?.Invoke(reason, freeze);

    internal SimEvents SimEvents { get; } = new();

    // A one-shot VFX sheet row at a scenario-local point, e.g. FRU's Return marker (1013) under each
    // player. Shown on this client only.
    public void PlaceGroundVfx(uint vfxId, Vector3 position)
        => Party.Player?.ActorControl.PlaceGroundVfx(vfxId, Coordinates.ToGlobal(position));

    // Seats the run's roster, spawning only the seats that changed since the last run. Must be
    // called after ScenarioOrigin is set and the run reseeded: the spawn ring draws from it.
    public void ApplyParty(IReadOnlyList<PartySlot?> roster)
    {
        SeatParty(roster);
        Party.SetInCombat(true);
    }

    // ApplyParty without entering combat: the party standing in the zone before a run starts.
    public void SeatParty(IReadOnlyList<PartySlot?> roster) => Party.Apply(roster, this);

    public void Tick(float deltaSeconds)
    {
        Map.Tick();
        Party.Tick(deltaSeconds);
        children.Update(deltaSeconds);
        BotFaults.Tick();
        Damage.Tick(deltaSeconds);
        foreach (var enemy in children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Dead: false }).ToList()) enemy.Enmity?.Tick();
        BotAttacks.Tick(deltaSeconds);
        HealTicker.Tick(deltaSeconds);
        enemyList.Tick(children.OfType<SimEnemy>(), Party.Player, deltaSeconds);
        SimEvents.Dispatch();
    }

    // The run's teardown; the party stays. The listener goes first, so the teardown raises nothing.
    public void Despawn()
    {
        Teardown.Run("clear sim events", SimEvents.Clear);
        Teardown.Run("damage reset", Damage.Reset);
        Teardown.Run("bot attacks reset", BotAttacks.Reset);
        Teardown.Run("healer bot reset", HealerBot.Reset);
        Teardown.Run("raises reset", Raises.Reset);
        Teardown.Run("heal ticker reset", HealTicker.Reset);
        Teardown.Run("children despawn", children.Despawn);
        Teardown.Run("enemy list clear", enemyList.Clear);
        Teardown.Run("obstacles clear", Obstacles.Clear);
        NpcKnockbackStopRadius = null;
        Teardown.Run("party end run", Party.EndRun);
    }

    public void DespawnParty()
    {
        Party.Despawn();
        Health.Reset();
    }

    public void Dispose()
    {
        Teardown.Run("world despawn", Despawn);
        Teardown.Run("party despawn", DespawnParty);
    }
}
