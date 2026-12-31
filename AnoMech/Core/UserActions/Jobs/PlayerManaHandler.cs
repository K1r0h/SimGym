using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// The local player's MP for every job but Black Mage, which keeps its own in ElementalGauge. Costs
// come from the Action sheet's MP column (cost type 3); restores are listed per job below.
internal sealed class PlayerManaHandler : IUserActionHandler
{
    private const ushort LucidDreaming = 1204, ThinAir = 1217, BloodWeapon = 742, Freecure = 155, Recitation = 1896;
    private const uint CostTypeMP = 3, CureII = 135;
    // Divine Magic Mastery (PLD trait 207, learned at 64) halves every Paladin spell's MP cost.
    private const int DivineMagicMasteryLevel = 64, DivineMagicMasteryDivisor = 2;

    private static PlayerMana mana;
    private static float nextTick = PlayerMana.TickSeconds;
    private static bool isOurs;
    private bool wasDead;
    private int raisesSeen;

    internal static int Mana => mana.Mana;

    public void OnScenarioStart() => Start();

    // The module switched on after the run started: the pool is the server's, so the run starts
    // from full.
    public void OnEnabled() => Start();

    // The run's end puts the party's status lists back at full MP; the stay goes on in the zone, so
    // the bar follows rather than waiting for a leave. A zone that has already gone (the live
    // server's bar is back) is left alone.
    public void OnRunEnd()
    {
        if (!isOurs) return;
        isOurs = false;
        mana = Full();
        if (Natives.Zone.IsActive) Natives.BattleCharas.LocalPlayer.SetMana(Natives.BattleCharas.LocalPlayer.MaxMana);
    }

    // The server never heard of the MP spent in here.
    public void OnStop()
    {
        if (!isOurs) return;
        isOurs = false;
        mana = Full();
        if (Natives.Zone.IsActive) Natives.BattleCharas.LocalPlayer.SetMana(Natives.BattleCharas.LocalPlayer.MaxMana);
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current == JobId.BlackMage) return;
        if (Plugin.Game?.Player is not { } player) return;
        if (mana.Max == 0) Start();
        var cost = ManaCost(actionId);
        var free = cost > 0 && (player.HasStatus(ThinAir) || WaivedByStatus(player, actionId) || DarkArtsWaives(actionId));
        if (cost > 0 && !free) mana = mana.Spent(cost);
        if (Restores.TryGetValue(actionId, out var restore) && (!restore.ComboOnly || PlayerCombo.IsActiveContinuation(actionId)))
            mana = mana.Restored(restore.Of(mana.Max));
        // Blood Weapon: a stack per weaponskill or spell that lands, which JobActions' status clear takes.
        if (player.HasStatus(BloodWeapon) && Natives.Data.Action(actionId)?.ActionCategory is 2 or 3)
            mana = mana.Restored(600);
        ShowMana();
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current == JobId.BlackMage) return;
        if (Plugin.Game?.Player is not { } player) return;
        if (mana.Max == 0) Start();
        if (player.Dead)
        {
            // The dead have none, and a raise gives only so much back.
            mana = mana with { Mana = 0 };
            wasDead = true;
            ShowMana();
            return;
        }
        if (wasDead)
        {
            wasDead = false;
            mana = player.TimesRaised != raisesSeen ? mana with { Mana = (int)SimCharacter.RaisedMana } : Full();
            nextTick = PlayerMana.TickSeconds;
        }
        raisesSeen = player.TimesRaised;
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

    private static void Start()
    {
        mana = Full();
        nextTick = PlayerMana.TickSeconds;
        Natives.BattleCharas.LocalPlayer.SetMana(Natives.BattleCharas.LocalPlayer.MaxMana);
    }

    private static PlayerMana Full()
    {
        var max = (int)Natives.BattleCharas.LocalPlayer.MaxMana;
        return new PlayerMana(max, max);
    }

    // The statuses that make a costing action cost no MP: Freecure's Cure II, and Recitation's
    // Adloquium, Succor and Concitation (Indomitability and Excogitation spend Aetherflow instead,
    // waived in JobActions.FreeUnder).
    private static bool WaivedByStatus(SimPlayer player, uint actionId)
        => actionId == CureII && player.HasStatus(Freecure) || RecitationSpells.Contains(actionId) && player.HasStatus(Recitation);

    private static readonly HashSet<uint> RecitationSpells = [185, 186, 37013];

    private static int ManaCost(uint actionId)
    {
        if (Natives.Data.Action(actionId) is not { PrimaryCostType: CostTypeMP } row) return 0;
        var cost = (int)row.PrimaryCostValue * 100;
        return HalvedByDivineMagicMastery ? cost / DivineMagicMasteryDivisor : cost;
    }

    // Dark Arts (the gauge flag The Blackest Night sets when its barrier is used up) pays for the
    // next Edge or Flood of Shadow/Darkness instead of MP; JobActions' Darkside effect consumes it.
    private static bool DarkArtsWaives(uint actionId) => DarkArtsWaives(actionId, HasDarkArts);

    internal static bool DarkArtsWaives(uint actionId, bool darkArts) => darkArts && DarkArtsActions.Contains(actionId);

    private static readonly HashSet<uint> DarkArtsActions = [16470, 16469, 16467, 16466];

    private static bool HasDarkArts
    {
        get
        {
            try
            {
                unsafe
                {
                    var gauge = JobGaugeManager.Instance();
                    return gauge != null && gauge->DarkKnight.DarkArtsState > 0;
                }
            }
            catch (System.InvalidOperationException) { return false; }   // no client, as in the headless tests
        }
    }

    // The PLD trait is learned at 64; PlayerState.Level is the client's own, which the module's
    // property has whenever the game is running it (the test stand-in reads 0).
    private static bool HalvedByDivineMagicMastery => PlayerJob.Current == JobId.Paladin && Level() >= DivineMagicMasteryLevel;

    private static int Level()
    {
        try { return Plugin.PlayerState.Level; }
        catch (System.NullReferenceException) { return 0; }
    }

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
        [16460] = new(400),                    // Atonement
        [36918] = new(400),                    // Supplication
        [36919] = new(400),                    // Sepulchre
        [3623] = new(600, ComboOnly: true),    // Syphon Strike
        [16468] = new(600, ComboOnly: true),   // Stalwart Soul
        [3643] = new(600),                     // Carve and Spit
        [3641] = new(600),                     // Abyssal Drain
        [36928] = new(200),                    // Scarlet Delirium
        [36929] = new(200),                    // Comeuppance
        [36930] = new(200),                    // Torcleaver
        [3571] = new(5, Percent: true),        // Assize: 5% of max MP
        [166] = new(20, Percent: true),        // Aetherflow: 20% of max MP
        [37017] = new(20, Percent: true),      // Astral Draw: 20% of max MP
        [37018] = new(20, Percent: true),      // Umbral Draw: 20% of max MP
        [24296] = new(7, Percent: true),       // Druochole: 7% of max MP
        [24298] = new(7, Percent: true),       // Kerachole: 7% of max MP
        [24299] = new(7, Percent: true),       // Ixochole: 7% of max MP
        [24303] = new(7, Percent: true),       // Taurochole: 7% of max MP
    };
}
