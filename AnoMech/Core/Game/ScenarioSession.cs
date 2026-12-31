using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using Dalamud.Game.Text;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Core.Game;

public enum SessionMode
{
    // Single player.
    Local,
    // Runs the scenario for a multiplayer lobby.
    Host,
    // Sets the same stage but never runs or ticks the scenario's own logic; the host's packets
    // drive the run.
    Peer,
}

// One scenario run inside an InstanceSession, from Start to the reset, restart or leave that Ends
// it. Owns everything a restart has to redo: seating the party, the scenario's spawns and
// timeline, the run's death/mistake bookkeeping and its music.
public sealed class ScenarioSession
{
    // How long Events has to stay empty before it counts as "reached the end cleanly". Covers a
    // death whose failure check trails a few frames behind the scenario's own last scheduled
    // action.
    private const float MechanicResultSettleSeconds = 1f;
    private const float MistakeMarkCooldownSeconds = 1f;

    // Bardam's Mettle's Success/Failure marks (Checkmark/X): unnamed actions whose AnimationEnd
    // gimmick timeline plays the mark on the target. Every player in the party gets the run's.
    public const uint MechanicSuccessActionId = 9450;
    public const uint MechanicFailureActionId = 9451;

    // The dungeon's invisible helper, which casts both marks at each player.
    public const uint MarkHelperBNpcBase = 0x18D6;
    private const float FreezeDelaySeconds = 5f;
    // The first hits go out this long before the countdown's zero, and take the party into combat.
    private const float CombatBeforePull = 0.6f;
    // The game takes its countdown away by itself; this only cleans up after one that stayed.
    private const float CountdownEndsAfterPull = 1.5f;
    // Yalms around its waiting spot that somebody may stand.
    private const float WaitScatter = 0.8f;
    private const float ResumeSeconds = 3f;
    // Further than this from where the pause caught the player, they are put back.
    private const float HeldLeeway = 0.1f;
    private static readonly EnemySpawnConfig MarkHelper = new(BNpcBaseId: MarkHelperBNpcBase, Level: 1,
        EnemyList: EnemyListMode.Never, Visibility: SpawnVisibility.InvisibleHelper);

    private readonly SimWorld world;
    private readonly InstanceSession instance;
    private readonly RunScenarioParams run;
    private readonly IReadOnlyList<PartySlot?> roster;

    // Negative while a countdown runs: the timeline waits for zero.
    private float elapsed;
    private float startsAfterPull;
    private bool countingDown;
    private float? finishedElapsed;
    private bool resultReported;
    // The result stands: whatever happens to the party after it is no part of the run.
    public bool Over => resultReported;
    private bool firstDeathShown;
    private bool freezeScheduled;
    // Godmode deaths never set deathOccurred, so this is the only mistake signal spanning both modes.
    private float? lastMistakeElapsed;
    // With mechanicFailed, the source of truth for "did this run fail": a queue running dry says
    // nothing about either.
    private bool deathOccurred;
    private bool mechanicFailed;
    private readonly List<RunIssue> issues = [];
    private readonly List<CheckResult> checks = [];
    private SimEnemy? markHelper;

    public IScenario Scenario => run.Scenario;
    public SessionMode Mode { get; }
    // An index into the scenario's AiStrats; null for none.
    public int? Strat => run.SelectedAi;
    public IReadOnlyList<PartySlot?> Roster => roster;
    public uint PlayerJob { get; }

    // Set once the post-first-death freeze timer fires; Game stops ticking the sim while true.
    public bool Paused { get; private set; }

    // The player's own pause, as opposed to the freeze after a death. Their client runs on, but for their actions.
    public bool Held => heldAt is not null;
    // Seconds until a held run goes on, once told to.
    public float? ResumesIn { get; private set; }
    public bool WasHeld { get; private set; }
    public bool CanHold => Mode == SessionMode.Local && !Ended && !Paused && !resultReported && !deathOccurred && !world.Raises.Waiting && PullsIn is null;
    private Placement? heldAt;
    // What is left of a forced move the pause caught the player in: their client carries them on through it.
    private float carriedFor;

    // Set from the first death: its fault excuses the player, so a failure that follows is no reset.
    public bool Excused { get; private set; }

    // Deaths (godmode's too) and failed mechanics, in the order they happened, after the bot that caused the first one if any.
    public IReadOnlyList<RunIssue> Issues => issues;
    // The damage checks decided so far, in the order they came.
    public IReadOnlyList<CheckResult> Checks => checks;
    public bool Ended { get; private set; }
    // Seconds to the pull while the countdown runs.
    public float? PullsIn => countingDown && -startsAfterPull - elapsed is > 0f and var left ? left : null;

    private bool HasFailed => deathOccurred || mechanicFailed;

    public SessionStatus Status =>
        Paused ? SessionStatus.Frozen
        : HasFailed ? (resultReported ? SessionStatus.CompletedFailed : SessionStatus.Failed)
        : resultReported ? (lastMistakeElapsed is null ? SessionStatus.Succeeded : SessionStatus.CompletedWithMistake)
        : lastMistakeElapsed is null ? SessionStatus.Running
        : SessionStatus.RunningWithMistake;

    // Raised once, when the timeline ran dry and stayed so with the run not failed. clean: no
    // mistake marked either, and never paused.
    public event Action<bool>? Finished;
    // Raised once, when a failed run is over: frozen after a death, or its timeline ran dry.
    public event Action? FailureSettled;
    public event Action<string>? MechanicFailed;

    private ScenarioSession(SimWorld world, InstanceSession instance, RunScenarioParams run, IReadOnlyList<PartySlot?> roster)
    {
        this.world = world;
        this.instance = instance;
        this.run = run;
        this.roster = roster;
        Mode = instance.Mode;
        PlayerJob = Natives.BattleCharas.LocalPlayer.ClassJob;
    }

    // Null, with why, when the run can't start in `instance`. Touches nothing, so a refused restart
    // leaves the current run playing.
    public static ScenarioSession? Create(SimWorld world, InstanceSession instance, RunScenarioParams run, out string? refusal)
    {
        refusal = Refusal(instance, run, out var roster);
        if (refusal is null) return new ScenarioSession(world, instance, run, roster!);
        Plugin.Log.Warning($"ScenarioSession: refusing to start {run.Scenario.Name} -- {refusal}.");
        return null;
    }

    private static string? Refusal(InstanceSession instance, RunScenarioParams run, out IReadOnlyList<PartySlot?>? roster)
    {
        roster = null;
        var scenario = run.Scenario;
        if (!instance.IsLoaded || instance.Zone != scenario.Phase.Zone) return $"not in {scenario.Phase.Zone.Name}";
        // A deferred start may land in a state the click didn't see.
        if (Natives.Zone.StartBlockedReason(out _) is { } blocked) return blocked;

        // Per-player settings the fight can't produce together. Empty for a peer and for solo,
        // so only a host's own setup is refused here; this is the funnel every entry point
        // (both windows, /ano start) passes through.
        if (scenario.SettingsConflicts is { Count: > 0 } conflicts)
        {
            foreach (var conflict in conflicts)
                Plugin.Log.Warning($"ScenarioSession: {scenario.Name} settings conflict -- {conflict}");
            return "impossible scenario settings";
        }

        var player = Natives.BattleCharas.LocalPlayer;
        if (!player.Exists) return "no local player";

        roster = run.Party.ArmedRoster(instance.Zone.TerritoryId, player.ClassJob);
        if (instance.Mode != SessionMode.Peer && roster.Any(slot => slot is null))
        {
            if (!scenario.SupportsSolo) return $"{scenario.Name} does not support Solo mode";
            if (run.SelectedAi is not null) return "a strat needs a full party";
        }
        return null;
    }

    public void Start()
    {
#if DEBUG
        // Here rather than in scenario.Run (which peers skip).
        DiagnosticLog.Clear();
#else
        DiagnosticLog.MarkRun();
#endif
        // The run's clock starts at 0, as EventScheduler.FromRunStart's offsets assume: a stay's
        // first run follows no End to have cleared it.
        world.Events.Clear();
        var phase = Scenario.StartPhase;
        var zone = phase.Zone;
        world.PlaceWaymarks(ResolveWaymarks(zone, run.SelectedWaymark));
        var seed = run.Seed ?? Random.Shared.Next();
        world.Reseed(seed);
        world.StratWalks.Clear();
        world.BotFaults.Clear();
        world.BotHabits.StartRun(Plugin.Config.BotMovement);
        world.Failed += OnMechanicFailed;
        world.Damage.Decided += checks.Add;
        // An empty seat has nobody to do its share.
        world.Damage.StartRun(Plugin.Config.DamageChecks && Mode == SessionMode.Local && roster.All(slot => slot is not null));
        world.BotAttacks.StartRun(Mode == SessionMode.Local);
        // A player whose buttons do nothing could neither mitigate nor heal.
        world.Health.StartRun(Mode == SessionMode.Local && (Natives.UserActions.Enabled || DebugBotControl.Enabled));
        world.HealerBot.StartRun(Mode == SessionMode.Local);
        world.Raises.StartRun(Mode == SessionMode.Local);
        world.Raises.GaveUp += OnKilled;
        world.Raises.Raised += OnRaised;
        Natives.PlayerInput.RaiseAccepted += world.Raises.Accept;
        Plugin.Log.Info($"Game: {Scenario.Name} seed {seed}");
        world.ApplyParty(roster);
        instance.ApplyPhase(phase);
        Natives.Director.Commence();
        // zone.Run also creates the arena boundary PlacePlayer's out-of-arena check reads, so that
        // check no-ops for a peer.
        if (Mode != SessionMode.Peer)
        {
            // Log-and-rethrow, so the exception reaches our own log too.
            world.SimEvents.Listener = Scenario;
            world.SpawnHelperPool(zone.DutyInitData.HelperPool);
            try
            {
                zone.Run(world);
                phase.Run(world);
                Scenario.Run(world, run.SelectedAi);
            }
            catch (Exception e)
            {
                DiagnosticLog.Warn($"[ScenarioSession.Start] zone/phase/scenario.Run threw -- scenario load aborted here: {e}");
                throw;
            }
            if (Plugin.Config.EnableMechanicResultMarks) markHelper = world.SpawnFixture(MarkHelper);
        }
        // Both host and peer: RunInstanceEvents carries no RNG/AI/damage-check dependency.
        Scenario.RunInstanceEvents(world);
        instance.PlacePlayer();
        Natives.UserActions.OnScenarioStart();
        HoldForCountdown();
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] Starting: {Scenario.FullName()}{(Mode != SessionMode.Peer && roster.Any(slot => slot is null) ? " (Solo)" : "")}" });
    }

    // The bosses stand there and the party may act, out of combat, while the whole timeline waits.
    private void HoldForCountdown()
    {
        var seconds = Plugin.Config.PullCountdownSeconds;
        if (Mode != SessionMode.Local || seconds <= 0 || Scenario.StartsAfterPull is not { } after)
        {
            StartMusic();
            world.Damage.Engage();
            world.BotAttacks.Engage();
            return;
        }
        countingDown = true;
        startsAfterPull = after;
        elapsed = -(seconds + after);
        world.Events.HoldStart(seconds + after);
        world.Party.SetInCombat(false);
        Scenario.OnCountdown(world, seconds);
        if (Scenario.PullFormation is { } formation) LineUpForThePull(formation, seconds);
        world.Events.Add(Judging.None, seconds - CombatBeforePull, () =>
        {
            world.Party.SetInCombat(true);
            world.Damage.Engage();
            world.BotAttacks.Engage();
            StartMusic();
        });
        world.Events.Add(Judging.None, seconds + CountdownEndsAfterPull, Natives.Countdown.Stop);
        Natives.Countdown.Start(seconds);
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] Pull in {seconds} seconds." });
    }

    private void LineUpForThePull(PullFormation formation, float pullsIn)
    {
        var rng = world.Stream("pull-spots");
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var angle = (float)rng.NextDouble() * MathF.Tau;
            var spot = formation.Waits[(int)role] + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (float)rng.NextDouble() * WaitScatter;
            world.Party.Get(role)?.SetPosition(new Placement(new Vector3(spot.X, 0f, spot.Y), 0f).Face(Vector3.Zero));
        }
        new AiManager(world).Move(pullsIn, () => AiMove.Create(formation.Opens.Select(spot => (Vector2?)spot).ToArray()).NaturalOrder());
    }

    // Pauses, or starts the count back in; during that count it pauses again.
    public void ToggleHold()
    {
        if (!Held)
        {
            if (!CanHold || world.Party.Player is not { } player) return;
            heldAt = new Placement(player.BodyPosition, player.Rotation);
            carriedFor = player.ForcedMoveLeft;
            WasHeld = true;
            Natives.PlayerInput.FreezeActions = true;
            world.BotAttacks.Interrupt();
            DiagnosticLog.Info($"[ScenarioSession] Paused at t={elapsed:F2}.");
            return;
        }
        ResumesIn = ResumesIn is null ? ResumeSeconds : null;
        if (ResumesIn is null) return;
        PutBack();
        Plugin.ToastGui.ShowNormal($"Resuming in {ResumeSeconds:F0}");
    }

    // True while the run is held. In real time, whatever the event speed.
    public bool TickHold(float deltaSeconds)
    {
        if (!Held) return false;
        HoldEverybody();
        if (carriedFor > 0f && world.Party.Player is { } carried)
        {
            carriedFor -= deltaSeconds;
            heldAt = new Placement(carried.BodyPosition, carried.Rotation);
        }
        if (ResumesIn is not { } left) return true;
        var next = left - deltaSeconds;
        if (next > 0f)
        {
            if (MathF.Ceiling(next) < MathF.Ceiling(left)) Plugin.ToastGui.ShowNormal($"{MathF.Ceiling(next):F0}");
            ResumesIn = next;
            return true;
        }
        PutBack();
        heldAt = null;
        ResumesIn = null;
        Natives.PlayerInput.FreezeActions = false;
        DiagnosticLog.Info($"[ScenarioSession] Resumed at t={elapsed:F2}.");
        return false;
    }

    private void HoldEverybody()
    {
        foreach (var who in world.Party.ActiveMembers().Concat(world.Children.OfType<SimEnemy>()))
        {
            who.HoldStatusTimes();
            // The player may look around; UserActions holds their cast.
            if (who != world.Party.Player) who.Proxy?.HoldStill();
        }
    }

    private void PutBack()
    {
        if (carriedFor <= 0f && heldAt is { } at && world.Party.Player is { } player && Vector3.Distance(player.BodyPosition, at.Position) > HeldLeeway) player.SetPosition(at);
    }

    public void Tick(float deltaSeconds)
    {
        if (Mode == SessionMode.Peer) return;
        elapsed += deltaSeconds;
        if (elapsed >= 0f) Scenario.Tick(deltaSeconds, elapsed);
        UpdateMechanicResult(deltaSeconds);
    }

    // Infers a clean run from Events running dry and staying empty, rather than needing each
    // scenario to report its own completion.
    private void UpdateMechanicResult(float deltaSeconds)
    {
        if (resultReported) return;
        if (!world.Events.IsEmpty)
        {
            finishedElapsed = null;
            return;
        }
        finishedElapsed = (finishedElapsed ?? 0f) + deltaSeconds;
        if (finishedElapsed < MechanicResultSettleSeconds) return;
        resultReported = true;
        if (HasFailed)
        {
            SettleFailure();
            return;
        }
        var clean = lastMistakeElapsed is null;
        if (clean) PlayMark(MechanicSuccessActionId);
        // A run with a pause in it doesn't count for the streak.
        Finished?.Invoke(clean && !WasHeld);
    }

    // A death reported in this run, godmode or not: the first one's overlay, and the mistake mark.
    public void OnDeathReported(ISimPartyMember target, string describedTarget, string cause, uint? actionId, bool godMode = false)
    {
        if (Over) return;
        issues.Add(new RunIssue(elapsed, $"{describedTarget} died: {cause}"));
        if (!firstDeathShown)
        {
            firstDeathShown = true;
            // A mechanic that failed before anyone died is what went wrong first.
            var fault = mechanicFailed ? null : world.BotFaults.OfFirstDeath((SimCharacter)target, actionId);
            Excused = !godMode && fault is { Excuses: true };
            Plugin.ToastGui.ShowError(fault is null ? $"{describedTarget} died: {cause}" : $"{describedTarget} died: {WithoutExplanation(cause)}. {fault}");
            if (fault is not null)
            {
                // Ahead of the deaths, so whoever reads why the run failed reads it first.
                issues.Insert(0, new RunIssue(elapsed, fault.ToString()));
                Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] {fault}" });
            }
        }
        MarkMistake();
    }

    private static string WithoutExplanation(string cause) => cause.IndexOf(" (", StringComparison.Ordinal) is > 0 and var at ? cause[..at] : cause;

    private void OnMechanicFailed(string reason, bool freeze)
    {
        if (Over) return;
        mechanicFailed = true;
        issues.Add(new RunIssue(elapsed, reason));
        DiagnosticLog.Warn($"[ScenarioSession] Mechanic failed at t={elapsed:F2}: {reason}");
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] Mechanic failed: {reason}" });
        MarkMistake();
        MechanicFailed?.Invoke(reason);
        if (freeze) ScheduleFreeze();
    }

    private void MarkMistake()
    {
        if (lastMistakeElapsed is { } last && elapsed - last <= MistakeMarkCooldownSeconds) return;
        lastMistakeElapsed = elapsed;
        PlayMark(MechanicFailureActionId);
    }

    private void SettleFailure()
    {
        var lines = string.Join("; ", issues.Select(i => $"{i.Description} ({i.Time:F1}s)"));
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[SimGym] Run failed: {lines}" });
        FailureSettled?.Invoke();
    }

    private void PlayMark(uint actionId)
    {
        if (Plugin.Config.EnableMechanicResultMarks && markHelper is { IsActive: true } helper)
            foreach (var player in world.Party.Players()) helper.Cast(actionId, player, animationLock: 0f);
    }

    // The next death is a new story.
    private void OnRaised(SimCharacter who) => firstDeathShown = false;

    // A death that took a member down for good; the first one freezes the run 5s later.
    public void OnKilled()
    {
        if (Over) return;
        deathOccurred = true;
        ScheduleFreeze();
    }

    private void ScheduleFreeze()
    {
        if (freezeScheduled) return;
        freezeScheduled = true;
#if DEBUG
        AnoMech.Windows.DamageDebugWindow.Instance?.Freeze();
#endif
        world.Events.AddLasting(FreezeDelaySeconds, () =>
        {
            Paused = true;
            world.BotAttacks.Interrupt();
            SettleFailure();
        });
    }

    public void End()
    {
        Ended = true;
        heldAt = null;
        ResumesIn = null;
        Teardown.Run("release actions", () => Natives.PlayerInput.FreezeActions = false);
        if (countingDown) Teardown.Run("countdown stop", Natives.Countdown.Stop);
        Teardown.Run("unsubscribe failure", () => world.Failed -= OnMechanicFailed);
        world.Raises.GaveUp -= OnKilled;
        world.Raises.Raised -= OnRaised;
        Natives.PlayerInput.RaiseAccepted -= world.Raises.Accept;
        Teardown.Run("unsubscribe damage", () => world.Damage.Decided -= checks.Add);
        Teardown.Run("clear events", world.Events.Clear);
        Teardown.Run("world despawn", world.Despawn);
        // The party stays, so its ClearRunState has already put the status lists back at full MP.
        Teardown.Run("user actions run end", Natives.UserActions.OnRunEnd);
#if DEBUG
        AnoMech.Windows.DamageDebugWindow.Instance?.ResetFreeze();
#endif
    }

    private void StartMusic()
    {
        var phase = Scenario.StartPhase;
        DiagnosticLog.Info($"[Bgm] Suppress scenario BGM: {(Plugin.Config.SuppressBgm ? "on" : "off")}.");
        if (!Plugin.Config.SuppressBgm && phase.Bgm != 0)
            world.PlayBgm(phase.Bgm, Scenario.BgmSecondsAtStart);
    }

    // The selected preset, or [0] as the default.
    private static IReadOnlyList<Waymark> ResolveWaymarks(IZone zone, int selectedWaymark)
    {
        var presets = zone.WaymarkPresets;
        if (selectedWaymark >= 0 && selectedWaymark < presets.Count)
            return presets[selectedWaymark].Markers;
        return presets[0].Markers;
    }
}

public sealed record RunIssue(float Time, string Description);
