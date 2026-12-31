using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace AnoMech.Core.Native.Implementations;

// The agent counts TimeRemaining down by itself while Active and shows the numbers. Nothing is sent.
internal sealed unsafe class Countdown : ICountdown
{
    private bool started;

    public void Start(float seconds)
    {
        var agent = AgentCountDownSettingDialog.Instance();
        if (agent == null) return;
        agent->InitiatorId = Plugin.ObjectTable.LocalPlayer?.EntityId ?? 0;
        agent->TimeRemaining = seconds;
        agent->PrevTimeRemaining = seconds;
        agent->Active = true;
        started = true;
        DiagnosticLog.Info($"[Countdown] Started at {seconds:F0}s.");
    }

    // The agent leaves out the first multiple of five and marks here that it did; without the mark it leaves out every one.
    private const int TextsMarkOffset = 0x3A;

    public void HoldBackTexts()
    {
        if (!started) return;
        var agent = AgentCountDownSettingDialog.Instance();
        if (agent != null) *((byte*)agent + TextsMarkOffset) = 0;
    }

    // Only one started here.
    public void Stop()
    {
        if (!started) return;
        started = false;
        var agent = AgentCountDownSettingDialog.Instance();
        if (agent == null) return;
        DiagnosticLog.Info($"[Countdown] Stopped: active={agent->Active} remaining={agent->TimeRemaining:F2} shown={agent->ShowingCountdown}.");
        agent->Active = false;
    }
}
