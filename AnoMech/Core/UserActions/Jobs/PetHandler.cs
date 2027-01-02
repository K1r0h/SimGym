using System;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Summoner's and Scholar's pet: there from the start of a run, and the client told which one it is. From logs: Seraph is
// somebody new, while the demi-summons are the Carbuncle in another shape, so for them only the client's entry changes.
internal sealed class PetHandler : IUserActionHandler
{
    // Pet sheet rows; BNpcBase and BNpcName from logs.
    internal readonly record struct Pet(byte Id, uint BaseId, uint NameId);

    internal static readonly Pet Carbuncle = new(23, 13498, 10261), Eos = new(6, 1008, 1398), Seraph = new(15, 10487, 8227);
    private const byte DemiBahamut = 10, DemiPhoenix = 14, SolarBahamut = 46;
    private const float SeraphSeconds = 22f, DemiSeconds = 15f, DissipationSeconds = 30f;
    private const uint Dissipation = 3587;
    // UNVERIFIED: PetAction rows, for a player who came in without a pet.
    private const byte Follow = 2, Obey = 4;

    private (byte Pet, byte Order, byte Stance)? before;
    private Pet? home;
    private float awayFor;
    private bool spawned;

    // What a press makes of the pet: its entry, for how long, and whether somebody new comes.
    internal static (byte Id, float Seconds, Pet? Arrives)? CalledBy(uint actionId) => actionId switch
    {
        7427 => (DemiBahamut, DemiSeconds, null),
        25831 => (DemiPhoenix, DemiSeconds, null),
        36992 => (SolarBahamut, DemiSeconds, null),
        16545 => (Seraph.Id, SeraphSeconds, Seraph),
        _ => null,
    };

    private static Pet? Of(JobId job) => job switch
    {
        JobId.Summoner => Carbuncle,
        JobId.Scholar => Eos,
        _ => null,
    };

    public void OnScenarioStart()
    {
        awayFor = 0f;
        home = Of(PlayerJob.Current);
        spawned = false;
        if (home is not null) before ??= PetInfoState.Read();
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || home is not { } mine) return;
        if (actionId is 25798 or 17215) ComeHome(mine);   // Summon Carbuncle, Summon Eos
        if (actionId == Dissipation) SendAway();
        if (CalledBy(actionId) is not { } called) return;
        awayFor = called.Seconds;
        if (called.Arrives is { } other) Plugin.Game.World.SpawnPet(other.BaseId, other.NameId);
        Tell(called.Id);
    }

    public void OnTick(float deltaSeconds)
    {
        if (home is not { } mine) return;
        if (!spawned && Plugin.Game?.World.Party.Player is not null) ComeHome(mine);
        if (awayFor <= 0f) return;
        awayFor -= deltaSeconds;
        if (awayFor <= 0f) ComeHome(mine);
    }

    // Dissipation: no faerie and none of her buttons for 30 s. In kills Eos heals again 31 s after the press.
    private void SendAway()
    {
        awayFor = DissipationSeconds;
        Plugin.Game.World.DismissPet();
        Tell(0);
    }

    private void ComeHome(Pet mine)
    {
        spawned = true;
        awayFor = 0f;
        Plugin.Game.World.SpawnPet(mine.BaseId, mine.NameId);
        Tell(mine.Id);
    }

    private void Tell(byte pet)
    {
        var (order, stance) = before is { Pet: not 0 } had ? (had.Order, had.Stance) : (Follow, Obey);
        Natives.BattleCharas.LocalPlayer.ActorControl(PetInfoState.Category, pet, order, stance);
        DiagnosticLog.Info($"[Pet] The client is told of pet {pet}.");
    }

    // The entry as the player came in with it.
    public void OnStop()
    {
        home = null;
        if (before is not { } was) return;
        before = null;
        Plugin.Game?.World.DismissPet();
        Natives.BattleCharas.LocalPlayer.ActorControl(PetInfoState.Category, was.Pet, was.Order, was.Stance);
    }
}
