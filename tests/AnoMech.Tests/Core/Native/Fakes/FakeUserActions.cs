using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// Off by default, as when the user hasn't enabled the module.
internal sealed class FakeUserActions : IUserActions
{
    public float CooldownsAdvanced { get; private set; }
    public void AdvanceCooldowns(float seconds) => CooldownsAdvanced += seconds;

    public List<string> SessionCalls { get; } = [];

    public bool Enabled { get; set; }
    public event Action<PlayerAction>? Acted;

    // The player's client playing a step of their own action.
    public void Act(PlayerAction action) => Acted?.Invoke(action);
    public void Enable() => Enabled = true;
    public void Disable() => Enabled = false;
    public void OnSessionStart() => SessionCalls.Add("start");
    public void OnScenarioStart() { }
    public void OnRunEnd() { }
    public void OnSessionEnd() => SessionCalls.Add("end");
    public void Tick(float deltaSeconds) { }

    public void Dispose() { }
}
