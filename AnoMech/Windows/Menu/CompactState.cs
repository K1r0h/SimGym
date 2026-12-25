using AnoMech.Core.Game;

namespace AnoMech.Windows.Menu;

// Whether the native window is shrunk out of the fight's way: from entering the sim until leaving
// it, unless the player grows it. The next run shrinks it again.
public sealed class CompactState
{
    private bool wasInSim;
    private SessionStatus lastStatus;

    public bool IsCompact { get; private set; }

    public void Tick(bool inSim, SessionStatus status, bool autoShrink)
    {
        var runStarted = status == SessionStatus.Running && lastStatus != SessionStatus.Running;
        if (!inSim) IsCompact = false;
        else if (autoShrink && (!wasInSim || runStarted)) IsCompact = true;
        wasInSim = inSim;
        lastStatus = status;
    }

    public void Set(bool compact) => IsCompact = compact && wasInSim;
}
