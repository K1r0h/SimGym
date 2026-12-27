using System;
using System.Collections.Generic;
using System.Diagnostics;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace AnoMech.Core.Native.Implementations;

// Stops actors in mid pose and mid cast during a pause. Asked for each frame: whoever isn't asked for any more goes on by
// itself, so nothing stays frozen after a run that ends in any other way.
internal sealed unsafe class ActorFreeze : IDisposable
{
    private static readonly TimeSpan LastsFor = TimeSpan.FromSeconds(0.25);

    private static readonly Dictionary<nint, (long AskedAt, float CastTime)> held = new();

    private readonly Hook<TimelineContainer.Delegates.CalculateAndApplyOverallSpeed> speedHook;

    public ActorFreeze(IGameInteropProvider interop)
    {
        speedHook = interop.HookFromAddress<TimelineContainer.Delegates.CalculateAndApplyOverallSpeed>(
            TimelineContainer.Addresses.CalculateAndApplyOverallSpeed.Value, SpeedDetour);
        speedHook.Enable();
    }

    public static void Hold(BattleChara* actor)
    {
        var known = held.TryGetValue((nint)(&actor->Timeline), out var hold) && !Expired(hold.AskedAt);
        var castTime = known ? hold.CastTime : actor->CastInfo.CurrentCastTime;
        held[(nint)(&actor->Timeline)] = (Stopwatch.GetTimestamp(), castTime);
        if (actor->CastInfo.IsCasting) actor->CastInfo.CurrentCastTime = castTime;
    }

    private static bool Expired(long askedAt) => Stopwatch.GetElapsedTime(askedAt) > LastsFor;

    // The game works out every actor's speed each frame and passes a change on to its animations and attached effects.
    private bool SpeedDetour(TimelineContainer* timeline)
    {
        var changed = speedHook.Original(timeline);
        if (held.Count == 0 || !held.TryGetValue((nint)timeline, out var hold)) return changed;
        if (Expired(hold.AskedAt))
        {
            held.Remove((nint)timeline);
            return true;
        }
        timeline->OverallSpeed = 0f;
        return true;
    }

    public void Dispose()
    {
        held.Clear();
        speedHook.Dispose();
    }
}
