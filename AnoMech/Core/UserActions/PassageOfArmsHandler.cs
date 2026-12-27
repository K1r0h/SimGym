using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// Passage of Arms while it is held: the server covers whoever stands behind the Paladin in pulses, and
// ends it once they move, turn or act.
internal sealed class PassageOfArmsHandler : IUserActionHandler
{
    public const ushort ArmsUp = 1176;
    private const float ArmsUpSeconds = 5f;
    private const float PulseEvery = 3f;
    private const float Range = 8f;
    // UNVERIFIED: the cone's exact width; the sheet has none.
    private const float HalfAngle = 80f * MathF.PI / 180f;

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

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType == ActionType.GeneralAction && actionId == EngageAutoAttack) return;
        if (actionType != ActionType.Action || actionId != JobActions.PassageOfArms) End();
    }

    public void OnCastStart(ActionType actionType, uint actionId) => End();

    public void OnScenarioStart() => held = null;

    public void OnTick(float deltaSeconds)
    {
        if (Plugin.Game?.Player is not { } player || player.FindStatus(JobActions.PassageOfArmsStatus) is not { } status)
        {
            held = null;
            return;
        }
        if (held != status)
        {
            held = status;
            heldFor = 0f;
            pulseIn = 0f;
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
        Pulse(player);
    }

    private bool Moved(SimPlayer player)
        => Natives.PlayerInput.MovementInputActive || Natives.PlayerInput.IsJumping
           || Vector3.Distance(player.Position, position) > StepTolerance
           || MathF.Abs(MathF.IEEERemainder(player.Rotation - rotation, MathF.Tau)) > TurnTolerance;

    private static void Pulse(SimPlayer player)
    {
        foreach (var member in Plugin.Game!.World.Party.ActiveMembers())
            if (member != player && Covers(player.Placement(), member.Position))
                member.AddStatus(ArmsUp, ArmsUpSeconds).ShownAsFrom(player);
    }

    internal static bool Covers(Placement paladin, Vector3 at)
    {
        var offset = new Vector2(at.X - paladin.Position.X, at.Z - paladin.Position.Z);
        if (offset.Length() > Range) return false;
        if (offset.LengthSquared() < 1e-4f) return true;
        var behind = MathF.Atan2(offset.X, offset.Y) - paladin.Rotation - MathF.PI;
        return MathF.Abs(MathF.IEEERemainder(behind, MathF.Tau)) <= HalfAngle;
    }

    private void End()
    {
        held = null;
        Plugin.Game?.Player?.RemoveStatus(JobActions.PassageOfArmsStatus);
    }
}
