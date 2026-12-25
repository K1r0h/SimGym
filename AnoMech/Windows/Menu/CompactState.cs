using AnoMech.Core.Game;

namespace AnoMech.Windows.Menu;

// Whether the native window is shrunk out of the fight's way: only while a run is up, and undone
// when the run stops for the player to look at.
public sealed class CompactState
{
    private bool wasActive;
    private SessionStatus lastStatus;

    public bool IsCompact { get; private set; }

    public void Tick(bool runActive, SessionStatus status, bool autoCollapse)
    {
        if (runActive && !wasActive) IsCompact = autoCollapse;
        // Not on a failure the run plays on from: growing mid-fight gets in the way.
        if (!runActive || status >= SessionStatus.Frozen && status != lastStatus) IsCompact = false;
        wasActive = runActive;
        lastStatus = status;
    }

    public void Set(bool compact) => IsCompact = compact && wasActive;
}
