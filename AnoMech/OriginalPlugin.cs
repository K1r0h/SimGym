using System.Diagnostics;
using System.Linq;

namespace AnoMech;

// AnoMech, which this is a fork of, fakes the same zone and blocks the same packets, so the two
// must not run a fight at once.
internal static class OriginalPlugin
{
    private static long checkedAt;
    private static bool isLoaded;

    public static bool IsLoaded
    {
        get
        {
            if (checkedAt != 0 && Stopwatch.GetElapsedTime(checkedAt).TotalSeconds < 1) return isLoaded;
            checkedAt = Stopwatch.GetTimestamp();
            return isLoaded = Plugin.PluginInterface?.InstalledPlugins.Any(p => p is { InternalName: "AnoMech", IsLoaded: true }) == true;
        }
    }
}
