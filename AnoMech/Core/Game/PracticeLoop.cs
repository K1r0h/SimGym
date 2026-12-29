using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;

namespace AnoMech.Core.Game;

// Solo practice affordances that span runs: the clean-run streak and auto-restart.
public sealed class PracticeLoop
{
    private readonly Game game;
    private RunScenarioParams? lastRun;
    private IScenario? lastScenario;

    public bool AutoRestart { get; set; }
    // Off: a failed run restarts like a clean one instead of turning AutoRestart off.
    public bool AutoDisableAutoRestart { get; set; } = true;
    public int Streak { get; private set; }

    public PracticeLoop(Game game)
    {
        this.game = game;
        game.RunStarted += OnRunStarted;
        game.RunFinished += OnRunFinished;
        game.RunFailed += RestartIfStillOn;
        game.PartyMemberKilled += OnPartyMemberKilled;
        game.MechanicFailed += _ => EndStreakUnlessExcused();
    }

    private void OnRunStarted(RunScenarioParams p, bool local)
    {
        // Restarting the same scenario is the normal way to extend a streak.
        if (p.Scenario != lastScenario)
            Streak = 0;
        lastScenario = p.Scenario;
        // A host rerunning on its own would desync the session.
        lastRun = local ? p : null;
    }

    private void OnRunFinished(bool clean)
    {
        if (clean) Streak++;
        RestartIfStillOn();
    }

    private void RestartIfStillOn()
    {
        if (AutoRestart && lastRun is { } p)
            game.StartScenario(p);
    }

    private void OnPartyMemberKilled(PartyRole role, string cause, uint? actionId, ushort? statusId)
    {
        if (game.LastRun is not { Over: true }) EndStreakUnlessExcused();
    }

    private void EndStreakUnlessExcused()
    {
        // In god mode nobody really goes down and the run goes on, so an excuse must not hide a later failure.
        if (game.LastRun?.Excused == true && !game.GodMode) return;
        EndStreak();
    }

    private void EndStreak()
    {
        Streak = 0;
        if (AutoDisableAutoRestart) AutoRestart = false;
    }
}
