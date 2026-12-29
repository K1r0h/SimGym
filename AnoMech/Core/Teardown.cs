using System;

namespace AnoMech.Core;

// One teardown step. A throw is logged under the step's name and never stops the steps after it.
internal static class Teardown
{
    public static void Run(string step, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Teardown] {step} threw: {e}");
        }
    }
}
