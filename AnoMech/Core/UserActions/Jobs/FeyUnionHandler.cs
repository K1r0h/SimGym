using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Aetherpact: Eos ties herself to somebody and heals them for 10 Faerie Gauge every 3 s, until it runs out, she is sent
// elsewhere or the player dissolves it. From FRU kills: the tie is there 1.3 s after the press.
internal sealed unsafe class FeyUnionHandler : IUserActionHandler
{
    internal const uint Aetherpact = 7437, FeyUnion = 7438, DissolveUnion = 7869;
    internal const ushort OnTheHealed = 1223, OnTheFaerie = 1222;
    internal const float ComesAfter = 1.3f, Every = 3f, Potency = 300f;
    internal const int Cost = 10;

    private SimCharacter? healed;
    private float nextIn;
    private bool tied;

    public void OnScenarioStart() => (healed, tied) = (null, false);
    public void OnDeath() => End();
    public void OnRunEnd() => End();
    public void OnStop() => End();

    // Whispering Dawn, Fey Illumination, Fey Blessing, Summon Seraph, Dissipation, Seraphism
    private static bool SendsHerElsewhere(uint actionId) => actionId is 16537 or 16538 or 16543 or 16545 or 3587 or 37014;

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        if (actionType != ActionType.Action) return;
        if (actionId == DissolveUnion || SendsHerElsewhere(actionId)) End();
        if (actionId != Aetherpact || Plugin.Game is not { Player: { } player } game) return;
        End();
        healed = game.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == targetId) ?? player;
        nextIn = ComesAfter;
    }

    public void OnTick(float deltaSeconds)
    {
        if (healed is not { } ally || Plugin.Game is not { Player: { } player } game) return;
        if (!ally.IsAlive() || !player.IsAlive())
        {
            End();
            return;
        }
        nextIn -= deltaSeconds;
        if (nextIn > 0f) return;
        nextIn += Every;
        if (!Pay())
        {
            End();
            return;
        }
        tied = true;
        ally.AddStatus(OnTheHealed, 60f).GrantedBy(player);
        game.World.Children.OfType<SimPet>().FirstOrDefault(p => p is { IsActive: true, StandsStill: false })?.AddStatus(OnTheFaerie).GrantedBy(player);
        HealModel.Give(ally, HealModel.Amount(Potency, player), FeyUnion, player);
    }

    // True where there is no gauge to read (the headless tests).
    private static bool Pay()
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return true;
        if (edit.Gauge->Scholar.FairyGauge < Cost) return false;
        JobActions.SchFaerie.Add(edit.Gauge, -Cost);
        return true;
    }

    private void End()
    {
        var was = healed;
        healed = null;
        if (!tied) return;
        tied = false;
        was?.RemoveStatus(OnTheHealed);
        foreach (var pet in Plugin.Game?.World.Children.OfType<SimPet>().ToList() ?? []) pet.RemoveStatus(OnTheFaerie);
    }

    // The same button; the client may do it by the faerie's status too.
    public uint? AdjustActionId(uint actionId) => healed is not null && actionId == Aetherpact ? DissolveUnion : null;

    public uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast)
        => healed is not null && actionType == ActionType.Action && actionId is (Aetherpact or DissolveUnion) ? 0u : null;
}
