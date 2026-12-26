using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

// The animation lock the server sends with an action, in seconds. No sheet has it.
internal static class ActionLocks
{
    private const float Usual = 0.6f;

    // Recorded on a live client. An action missing here that locks for longer (some jumps) gets Usual.
    private static readonly Dictionary<uint, float> Others = new()
    {
        [197] = 1.93f, // Shield Wall
        [198] = 3.86f, // Stronghold
        [199] = 3.86f, // Last Bastion; UNVERIFIED, taken from Stronghold
        [16146] = 0.7f,
        [16147] = 0.5f,
        [16150] = 0.77f,
        [24401] = 0.8f,
        [24402] = 0.8f,
        [24403] = 0.8f,
        [25753] = 1.15f, // Primal Rend
    };

    // Retail leaves 0.1s after a cast bar; none here, as before: NoClippy takes it for lag unless it
    // saw the cast begin, which the sim doesn't show it.
    public static float Of(uint actionId, bool hardCast)
        => hardCast ? 0f : Others.GetValueOrDefault(actionId, Usual);
}
