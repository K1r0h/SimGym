using System;
using AnoMech.BugReport;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using Dalamud.Game.Text;

namespace AnoMech.Core.Game;

// High-level orchestrator: owns the World, holds the scenario catalog, and routes UI calls to
// the current InstanceSession (the zone stay) and ScenarioSession (the run inside it).
public sealed class Game : IDisposable
{
    public EventScheduler Events { get; } = new();
    public SimWorld World { get; }  
    public ScenarioCatalog Catalog { get; } = ScenarioCatalog.Create();
    public float EventTimeScale { get; set; } = 1f;
    public bool GodMode { get; set; }
    
    public SimPlayer? Player => World.Party.Player;
    public IZone? Zone => instance?.Zone;
    public SessionMode? Mode => instance?.Mode;
    public IScenario? ActiveScenario => run?.Scenario;
    public bool Paused => run?.Paused ?? false;
    public float? PullsIn => run?.PullsIn;
    public bool Held => run?.Held ?? false;
    public void TogglePause() => run?.ToggleHold();
    public SessionStatus Status => run?.Status ?? (instance is null ? SessionStatus.Offline : SessionStatus.InZone);
    // The current run, else the one that ended last, so its result outlives a Stop.
    public ScenarioSession? LastRun => run ?? endedRun;
    
    // bool: a local run, not a multiplayer one.
    public event Action<RunScenarioParams, bool>? RunStarted;
    public event Action<bool>? RunFinished;
    public event Action? RunFailed;
    public event Action<string>? MechanicFailed;
    // statusId names the status that killed, for a death no action dealt (DieOfStatus).
    public event Action<PartyRole, string, uint?, ushort?>? PartyMemberKilled;
    // Back in the inn: a Leave, or the native zone going away under the stay.
    public event Action? InstanceExited;

    private InstanceSession? instance;
    private ScenarioSession? run;
    private ScenarioSession? endedRun;

    public Game()
    {
        World = new SimWorld(Events);
    }


    // Resolves once the zone has finished loading, so everything after it can talk to the zone
    // directly; a zone still loading after ZoneLoadTimeoutSeconds is left again.
    public void ZoneIn(IZone zone, SessionMode mode, Action<string?>? resolved = null)
        => Deferred(() => ZoneInNow(zone, mode), refusal =>
        {
            if (refusal != null || instance!.IsReady) resolved?.Invoke(refusal);
            else zoneLoad = (resolved, 0f);
        });

    public void StartScenario(RunScenarioParams p, Action<string?>? resolved = null)
        => Deferred(() => StartScenarioNow(p), resolved);

    private const float ZoneLoadTimeoutSeconds = 15f;
    private (Action<string?>? Resolved, float Waited)? zoneLoad;

    private static readonly TimeSpan ZoneInStartDelay = TimeSpan.FromSeconds(2);
    // Counts every start, stop and leave, for the start that waits out the delay.
    private int runsEnded;

    // Zones in first unless already staying in the run's zone in `mode`; a stay entered in another
    // mode refuses the run rather than playing it there. A fresh zone-in prepares the run once the
    // zone has loaded and waits ZoneInStartDelay before it starts.
    public void EnterAndStart(RunScenarioParams p, SessionMode mode, Action<string?>? resolved = null)
    {
        var zone = p.Scenario.Phase.Zone;
        if (Zone == zone && Mode == mode)
        {
            StartScenario(p, resolved);
            return;
        }
        ZoneIn(zone, mode, refusal =>
        {
            if (refusal != null)
            {
                resolved?.Invoke(refusal);
                return;
            }
            PrepareRunNow(p);
            var asked = runsEnded;
            Plugin.Framework.RunOnTick(() =>
            {
                if (asked == runsEnded) StartScenario(p, resolved);
                else resolved?.Invoke("another start, a stop or a leave came first");
            }, ZoneInStartDelay);
        });
    }

    // The stage a run starts on, set before it: the phase applied and the party seated, so the
    // doppels are standing by the time the run talks to them.
    public void PrepareRun(RunScenarioParams p, Action<string?>? resolved = null)
        => Deferred(() =>
        {
            if (instance is null || instance.Zone != p.Scenario.Phase.Zone) return $"not in {p.Scenario.Phase.Zone.Name}";
            if (zoneLoad is not null) return $"{p.Scenario.Phase.Zone.Name} is still loading";
            PrepareRunNow(p);
            return null;
        }, resolved);

    private void PrepareRunNow(RunScenarioParams p)
    {
        instance?.ApplyPhase(p.Scenario.StartPhase);
        var player = Natives.BattleCharas.LocalPlayer;
        if (!player.Exists) return;
        World.SeatParty(p.Party.ArmedRoster(p.Scenario.Phase.Zone.TerritoryId, player.ClassJob));
    }

    public void Reset() => Plugin.Framework.Run(() =>
    {
        if (ActiveScenario is not null)
            instance?.ReturnPlayerIfOutsideArena();
        EndRun();
    });

    public void Leave()
    {
        // Leaving always finalizes its own log segment.
        DiagnosticLog.RotateNow();
        Plugin.Framework.Run(LeaveNow);
    }

    // Framework thread only.
    public void LeaveNow()
    {
        Teardown.Run("run end", EndRun);
        Teardown.Run("leave instance", ExitInstance);
    }


    // Null once in the zone, else why not.
    private string? ZoneInNow(IZone zone, SessionMode mode)
    {
        if (instance is not null)
        {
            Plugin.Log.Warning($"Game: refusing to enter {zone.Name} -- already in {instance.Zone.Name}.");
            return $"already in {instance.Zone.Name}";
        }
        BotLooks.NewStay();
        instance = InstanceSession.Enter(World, zone, mode, out var refusal);
        if (refusal is not null) Plugin.Log.Warning($"InstanceSession: not entering {zone.Name} -- {refusal}.");
        return refusal;
    }

    // Null once the run is up, else why it was refused.
    private string? StartScenarioNow(RunScenarioParams p)
    {
        if (instance is null)
        {
            Plugin.Log.Warning($"Game: refusing to start {p.Scenario.Name} -- not in a zone.");
            return "not in a zone";
        }
        if (zoneLoad is not null) return $"{instance.Zone.Name} is still loading";
        if (ScenarioSession.Create(World, instance, p, out var refusal) is not { } next) return refusal;

        EndRun();
        run = next;
        run.Finished += OnRunFinished;
        run.FailureSettled += OnRunFailed;
        run.MechanicFailed += OnMechanicFailed;
        run.Start();
        RunStarted?.Invoke(p, instance.Mode == SessionMode.Local);
        return null;
    }
    
    private void EndRun()
    {
        runsEnded++;
        if (run is { } ending)
        {
            run = null;
            endedRun = ending;
            ending.Finished -= OnRunFinished;
            ending.FailureSettled -= OnRunFailed;
            ending.MechanicFailed -= OnMechanicFailed;
            ending.End();
        }
    }

    private void ExitInstance()
    {
        if (instance is null) return;
        var leaving = instance;
        Teardown.Run("instance exit", leaving.Exit);
        instance = null;
        Teardown.Run("left marker", () => DiagnosticLog.Info(ReportLog.LeftMarker));
        Teardown.Run("instance exited", () => InstanceExited?.Invoke());
        if (zoneLoad is { } load)
        {
            zoneLoad = null;
            Teardown.Run("zone load resolve", () => load.Resolved?.Invoke("left the zone before it finished loading"));
        }
    }

    private void TickZoneLoad(float deltaSeconds)
    {
        if (zoneLoad is not { } load || instance is null) return;
        if (instance.IsReady)
        {
            zoneLoad = null;
            Plugin.Log.Information($"Game: {instance.Zone.Name} finished loading after {load.Waited:F1}s.");
            load.Resolved?.Invoke(null);
            return;
        }
        if (load.Waited + deltaSeconds < ZoneLoadTimeoutSeconds)
        {
            zoneLoad = (load.Resolved, load.Waited + deltaSeconds);
            return;
        }
        zoneLoad = null;
        Plugin.Log.Warning($"Game: {instance.Zone.Name} didn't finish loading within {ZoneLoadTimeoutSeconds:F0}s; leaving.");
        LeaveNow();
        load.Resolved?.Invoke("the zone didn't finish loading");
    }
    
    public void Tick(float deltaSeconds)
    {
        // The native zone can go away under a live stay.
        if (instance is { IsLoaded: false })
        {
            Plugin.Log.Warning($"Game: {instance.Zone.Name} is no longer loaded; ending the stay.");
            Teardown.Run("run end", EndRun);
            Teardown.Run("leave instance", ExitInstance);
        }
        instance?.Tick(deltaSeconds);
        TickZoneLoad(deltaSeconds);
        if (instance?.CatchFall() == true && run is { Held: false })
            World.Party.Player?.Die(SimCharacterDeathExtensions.Environment, "Fell off the arena");
        if (Paused || run?.TickHold(deltaSeconds) == true) return;
        World.Party.Player?.TickLink(deltaSeconds * EventTimeScale, SimulatedPing);
        Events.Tick(deltaSeconds * EventTimeScale);
        World.Tick(deltaSeconds * EventTimeScale);
        run?.Tick(deltaSeconds * EventTimeScale);
    }

    // None in multiplayer, where the real connection already delays what the host judges, nor for a
    // player the strat drives.
    private float SimulatedPing => Mode == SessionMode.Local && !DebugBotControl.Enabled ? Plugin.Config.PingSeconds : 0f;

    // Reports the death even in godmode, so the user learns what would have killed them; only the
    // actual kill is skipped. Returns false if nothing died (already dead or godmode), so callers
    // gate their own on-death logic on it.
    public bool Kill(ISimPartyMember target, string cause, uint? actionId = null, ushort? statusId = null)
    {
        if (target == null) return false;
        if (target.Dead) return false;
        if (actionId != SimCharacterDeathExtensions.Environment && target is SimCharacter justUp && justUp.HasStatus(PartyRaises.Transcendent))
        {
            KeepUp(justUp);
            return false;
        }

        if (actionId != SimCharacterDeathExtensions.Environment && target is SimCharacter hitAgain && World.Raises.StillTheSameFailure(hitAgain)) return false;

        // Spared for now: Damage Down, and into the wall once there is time.
        if (!GodMode && run is { Over: false } && target is SimCharacter failing && World.Raises.Reprieves(failing, actionId))
        {
            DiagnosticLog.Warn($"[Game] Damage Down: {target.Role} -- {cause}");
            Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] {DescribeName(target)} got Damage Down: {cause}" });
            return false;
        }
        if (target is SimCharacter leaving && World.Raises.WalksOff(leaving) && actionId == SimCharacterDeathExtensions.Environment)
            cause = "walked into the wall to get raised";

        DiagnosticLog.Warn(
            $"[Game] Kill: {target.Role} died at ({(target as IPositioned)?.Position.X:F1},{(target as IPositioned)?.Position.Z:F1}) -- {cause}");
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] {DescribeName(target)} died: {cause}" });
        run?.OnDeathReported(target, DescribeName(target), cause, actionId, GodMode);

        if (GodMode)
        {
            if (target is SimCharacter spared) KeepUp(spared);
            return false;
        }
        if (target is SimCharacter dying) World.Raises.NoteDeath(dying);
        target.OnKilled(byEnvironment: actionId == SimCharacterDeathExtensions.Environment);
        var raised = run is { Over: false } && target is SimCharacter down && World.Raises.Takes(down, actionId == SimCharacterDeathExtensions.Environment);
        PartyMemberKilled?.Invoke(target.Role, cause, actionId, statusId);
        if (!raised) run?.OnKilled();
        return true;
    }

    private static void KeepUp(SimCharacter who)
    {
        if (who.Health is not { Hp: 0 } state) return;
        state.SetHp(1);
        who.HealthChanged();
    }


    // Synchronous: Plugin.Dispose runs on the framework thread during unload, and a
    // Framework.Run wrapper would never fire.
    public void Dispose()
    {
        run = null;
        Events.Clear();
        Teardown.Run("session dispose", () => instance?.Dispose());
        instance = null;
        Teardown.Run("world dispose", World.Dispose);
    }
    
    private void OnRunFinished(bool clean) => RunFinished?.Invoke(clean);
    private void OnRunFailed() => RunFailed?.Invoke();
    private void OnMechanicFailed(string reason) => MechanicFailed?.Invoke(reason);
    

    private static string DescribeName(ISimPartyMember target) => target switch
    {
        SimPlayer => "You",
        SimPartyNpc pm => pm.DisplayName,
        SimNetworkPuppet pm => pm.DisplayName,
        _ => "Character",
    };
    
    // `resolved` runs in the same deferred callback, with why it was refused, or null once done;
    // an exception counts as a refusal.
    private static void Deferred(Func<string?> action, Action<string?>? resolved)
    {
        Plugin.Framework.Run(() =>
        {
            string? refusal;
            try
            {
                refusal = action();
            }
            catch (Exception e)
            {
                resolved?.Invoke($"the scenario threw {e.GetType().Name} while loading");
                throw;
            }
            resolved?.Invoke(refusal);
        });
    }
}

// A null Seed draws a fresh one on every start
// A null SelectedAi runs no strat: solo, or a peer
public sealed record RunScenarioParams(IScenario Scenario, IPartyProvider Party, int? SelectedAi, int SelectedWaymark, int? Seed = null);
