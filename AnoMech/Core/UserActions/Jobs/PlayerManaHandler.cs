using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// The local player's MP for every job but Black Mage, which keeps its own in ElementalGauge. Costs
// come from the Action sheet's MP column (cost type 3); restores are listed per job below.
internal sealed class PlayerManaHandler : IUserActionHandler
{
    private const ushort LucidDreaming = 1204, ThinAir = 1217, BloodWeapon = 742, Freecure = 155;
    private const uint CostTypeMP = 3, CureII = 135;

    private static PlayerMana mana;
    private static float nextTick = PlayerMana.TickSeconds;
    private static bool isOurs;

    internal static int Mana => mana.Mana;

    public void OnScenarioStart()
    {
        mana = Full();
        nextTick = PlayerMana.TickSeconds;
    }

    // The server never heard of the MP spent in here.
    public void OnStop()
    {
        if (!isOurs) return;
        isOurs = false;
        mana = Full();
        Natives.BattleCharas.LocalPlayer.SetMana(Natives.BattleCharas.LocalPlayer.MaxMana);
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current == JobId.BlackMage) return;
        if (Plugin.Game?.Player is not { } player) return;
        var cost = ManaCost(actionId);
        var free = player.HasStatus(ThinAir) || actionId == CureII && player.HasStatus(Freecure);
        if (cost > 0 && !free) mana = mana.Spent(cost);
        if (Restores.TryGetValue(actionId, out var restore) && (!restore.ComboOnly || PlayerCombo.IsActiveContinuation(actionId)))
            mana = mana.Restored(restore.Of(mana.Max));
        // Blood Weapon: a stack per weaponskill or spell that lands, which JobActions' status clear takes.
        if (player.HasStatus(BloodWeapon) && Natives.Data.Action(actionId)?.ActionCategory is 2 or 3)
            mana = mana.Restored(600);
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current == JobId.BlackMage) return;
        if (Plugin.Game?.Player is not { } player) return;
        if (player.Dead)
        {
            // Mirrors BlackMageStateHandler's: UNVERIFIED in game.
            mana = Full();
            return;
        }
        for (nextTick -= deltaSeconds; nextTick <= 0f; nextTick += PlayerMana.TickSeconds)
            mana = mana.Ticked(player.HasStatus(LucidDreaming));
        ShowMana();
    }

    // Every frame: status lists, and a multiplayer host's, carry an MP of their own.
    private void ShowMana()
    {
        var player = Natives.BattleCharas.LocalPlayer;
        isOurs = true;
        if (player.Mana != (uint)mana.Mana) player.SetMana((uint)mana.Mana);
    }

    private static PlayerMana Full()
    {
        var max = (int)Natives.BattleCharas.LocalPlayer.MaxMana;
        return new PlayerMana(max, max);
    }

    private static int ManaCost(uint actionId)
        => Natives.Data.Action(actionId) is { PrimaryCostType: CostTypeMP } row ? row.PrimaryCostValue * 100 : 0;

    // Amount is flat MP, or a share of max MP when Percent is set.
    private readonly record struct RestoreEntry(int Amount, bool ComboOnly = false, bool Percent = false)
    {
        public int Of(int max) => Percent ? max * Amount / 100 : Amount;
    }

    private static readonly Dictionary<uint, RestoreEntry> Restores = new()
    {
        [15] = new(1000, ComboOnly: true),     // Riot Blade (Chivalry)
        [29] = new(500),                       // Spirits Within
        [25747] = new(500),                    // Expiacion
        [16457] = new(500, ComboOnly: true),   // Prominence (Enhanced Prominence)
        [36918] = new(400),                    // Supplication
        [36919] = new(400),                    // Sepulchre
        [3623] = new(600, ComboOnly: true),    // Syphon Strike
        [3643] = new(600),                     // Carve and Spit
        [3641] = new(600),                     // Abyssal Drain
        [3571] = new(5, Percent: true),        // Assize: 5% of max MP
        [166] = new(20, Percent: true),        // Aetherflow: 20% of max MP
    };
}
