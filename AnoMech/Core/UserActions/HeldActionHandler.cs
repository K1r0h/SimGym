using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions.Jobs;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// The actions that last until the player moves, turns or acts: Passage of Arms, Collective Unconscious, Improvisation,
// Meditate and Flamethrower. The server ends them, and until then gives in pulses what they do.
internal sealed class HeldActionHandler : IUserActionHandler
{
    public const ushort ArmsUp = 1176;
    private const float ArmsUpSeconds = 5f;
    private const float PulseEvery = 3f;
    private const float ArmsUpRange = 8f;
    // UNVERIFIED: the cone's exact width; the sheet has none.
    private const float HalfAngle = 80f * MathF.PI / 180f;

    public const ushort CollectiveUnconscious = 848, Improvisation = 1827, Meditate = 1231, Flamethrower = 1205;
    private const ushort WheelOfFortune = 956, ImprovisationRegen = 2695, RisingRhythm = 2696;
    private const float RegenSeconds = 15f, RegenRange = 8f;

    // The status each one is held by. Its duration and param are in the JobActions table.
    private static readonly Dictionary<uint, ushort> Held = new()
    {
        [JobActions.PassageOfArms] = JobActions.PassageOfArmsStatus,
        [3613] = CollectiveUnconscious,
        [16014] = Improvisation,
        [7497] = Meditate,
        [7418] = Flamethrower,
    };

    // The client fires it by itself.
    private const uint EngageAutoAttack = 1;

    // A step or turn still settling as the action goes off isn't a new one: under a simulated ping the
    // position trails the player's stop.
    private const float SettleSeconds = 0.5f;
    private const float TurnTolerance = 0.1f;
    private const float StepTolerance = 0.15f;

    private SimStatus? held;
    private Vector3 position;
    private float rotation;
    private float heldFor;
    private float pulseIn;
    private int pulses;

    public static bool Holds(SimPlayer player) => Held.Values.Any(player.HasStatus);

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType == ActionType.GeneralAction && actionId == EngageAutoAttack) return;
        End(except: actionType == ActionType.Action ? Held.GetValueOrDefault(actionId) : (ushort)0);
    }

    public void OnCastStart(ActionType actionType, uint actionId) => End();

    public void OnScenarioStart() => held = null;

    public void OnTick(float deltaSeconds)
    {
        if (Plugin.Game?.Player is not { } player || Held.Values.Select(id => player.FindStatus(id)).FirstOrDefault(s => s is not null) is not { } status)
        {
            held = null;
            return;
        }
        if (held != status)
        {
            held = status;
            heldFor = 0f;
            pulseIn = 0f;
            pulses = 0;
        }
        heldFor += deltaSeconds;
        if (heldFor < SettleSeconds) (position, rotation) = (player.Position, player.Rotation);
        if (Moved(player))
        {
            End();
            return;
        }
        pulseIn -= deltaSeconds;
        if (pulseIn > 0f) return;
        pulseIn += PulseEvery;
        Pulse(player, status.StatusId, first: pulses++ == 0);
    }

    private bool Moved(SimPlayer player)
        => Natives.PlayerInput.MovementInputActive || Natives.PlayerInput.IsJumping
           || Vector3.Distance(player.Position, position) > StepTolerance
           || MathF.Abs(MathF.IEEERemainder(player.Rotation - rotation, MathF.Tau)) > TurnTolerance;

    private static void Pulse(SimPlayer player, ushort status, bool first)
    {
        switch (status)
        {
            case JobActions.PassageOfArmsStatus:
                foreach (var member in Plugin.Game!.World.Party.ActiveMembers())
                    if (member != player && Covers(player.Placement(), member.Position))
                        member.AddStatus(ArmsUp, ArmsUpSeconds).ShownAsFrom(player);
                break;
            case CollectiveUnconscious:
                foreach (var member in ActionTargets.PartyWithin(player.Position, RegenRange)) member.AddStatus(WheelOfFortune, RegenSeconds);
                break;
            case Improvisation:
                foreach (var member in ActionTargets.PartyWithin(player.Position, RegenRange)) member.AddStatus(ImprovisationRegen, RegenSeconds);
                if (!first) player.AddStatus(RisingRhythm, RegenSeconds, 1);
                break;
            case Meditate when !first:
                SamuraiStateHandler.Meditated();
                break;
        }
    }

    internal static bool Covers(Placement paladin, Vector3 at)
    {
        var offset = new Vector2(at.X - paladin.Position.X, at.Z - paladin.Position.Z);
        if (offset.Length() > ArmsUpRange) return false;
        if (offset.LengthSquared() < 1e-4f) return true;
        var behind = MathF.Atan2(offset.X, offset.Y) - paladin.Rotation - MathF.PI;
        return MathF.Abs(MathF.IEEERemainder(behind, MathF.Tau)) <= HalfAngle;
    }

    private void End(ushort except = 0)
    {
        held = null;
        if (Plugin.Game?.Player is not { } player) return;
        foreach (var status in Held.Values)
            if (status != except) player.RemoveStatus(status);
        if (except != Improvisation) player.RemoveStatus(RisingRhythm);
    }
}
