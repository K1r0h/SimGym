using AnoMech.Core.Game;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// A raised player can't be hurt for a few seconds, until they do anything: from logs, any press ends it, on an enemy or
// not (Sprint, Technical Step), and so does the start of a cast.
internal sealed class TranscendentHandler : IUserActionHandler
{
    public bool RunsWhenDisabled => true;

    public void OnAction(ActionType actionType, uint actionId) => End();
    public void OnCastStart(ActionType actionType, uint actionId) => End();

    private static void End()
    {
        if (Plugin.Game?.Player is { } player && player.HasStatus(PartyRaises.Transcendent)) player.RemoveStatus(PartyRaises.Transcendent);
    }
}
