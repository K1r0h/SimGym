using System;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// A gauge timer, in ms, that lasts as long as one of the player's statuses.
internal sealed class StatusGauge(JobId job, ushort statusId, GaugeWriter write)
{
    public JobId Job => job;
    public ushort StatusId => statusId;
    public GaugeWriter Write => write;
}

// Keeps JobActions.StatusGauges at their statuses' remaining time, so a timer also ends with a death or a restart.
internal sealed unsafe class StatusGaugeHandler : IUserActionHandler
{
    public void OnTick(float deltaSeconds)
    {
        if (Plugin.Game?.Player is not { } player) return;
        var job = PlayerJob.Current;
        if (!Array.Exists(JobActions.StatusGauges, g => g.Job == job)) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) Follow(edit.Gauge, job, player);
    }

    internal static void Follow(JobGaugeManager* jgm, JobId job, SimCharacter holder)
    {
        foreach (var gauge in JobActions.StatusGauges)
            if (gauge.Job == job)
                gauge.Write(jgm, (int)MathF.Ceiling((holder.FindStatus(gauge.StatusId)?.RemainingTime ?? 0f) * 1000f));
    }
}
