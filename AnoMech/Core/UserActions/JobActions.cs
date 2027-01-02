using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using static AnoMech.Core.UserActions.SupportEffects;

namespace AnoMech.Core.UserActions;

internal unsafe delegate int GaugeReader(JobGaugeManager* jgm);
internal unsafe delegate void GaugeWriter(JobGaugeManager* jgm, int value);

// A capped gauge on a job's gauge struct (GNB cartridges, WAR beast, …). Read/Write
// localize the per-job field — its type and offset differ per job. Add clamps into
// [0, Max], or [0, Raised.Max] while the player holds that status.
internal unsafe class ResourceGauge
{
    public required GaugeReader Read;
    public required GaugeWriter Write;
    public required int Max;
    public (ushort Status, int Max)? Raised { get; init; }

    // What was filled under Raised stays when it ends.
    public bool KeepsExcess { get; init; }

    private int Cap => Raised is { } raised && Plugin.Game?.Player?.HasStatus(raised.Status) == true ? raised.Max : Max;

    public virtual void Add(JobGaugeManager* jgm, int amount)
    {
        var value = Read(jgm) + amount;
        var cap = KeepsExcess ? System.Math.Max(Cap, Read(jgm)) : Cap;
        Write(jgm, value < 0 ? 0 : value > cap ? cap : value);
    }
}

// Red Mage's mana: more than 30 behind the other colour, it comes in at half the rate.
internal sealed unsafe class ManaGauge : ResourceGauge
{
    public required GaugeReader Other;

    public override void Add(JobGaugeManager* jgm, int amount) => base.Add(jgm, Gained(amount, Read(jgm), Other(jgm)));

    internal static int Gained(int amount, int mana, int other) => amount > 0 && other - mana > 30 ? amount / 2 : amount;
}

// Per-action client-side effects that stand in for the firewalled server response.
// Each action maps to a list of composable IActionEffects (see ActionEffect.cs):
// Gauge writes (generation, or combo-step deltas — negative amounts clamp to 0), Status
// grants (Status = the caster, TargetStatus / EnemyStatus = whoever the action hits),
// wrapped by Combo(...) (combo-gated) or Random(...) (procs). A separate
// StatusClearedOnAction table removes statuses by action. See reference-resource-generation.
internal static unsafe class JobActions
{
    private static readonly ResourceGauge GnbCartridge = new()
    {
        Read = jgm => jgm->Gunbreaker.Ammo,
        Write = (jgm, v) => jgm->Gunbreaker.Ammo = (byte)v,
        Max = 3,
        Raised = (Bloodfest, 6),
    };

    private const ushort Bloodfest = 5051;

    // Bloodfest's own three count against the raised cap, whose status a simulated ping lets in later.
    private static readonly ResourceGauge GnbBloodfest = new() { Read = GnbCartridge.Read, Write = GnbCartridge.Write, Max = 6 };

    // Not a resource — the step of the two cartridge combos, which drives the button swaps
    // Gnashing Fang→Savage Claw (1)→Wicked Talon (2) and Reign of Beasts→Noble Blood (3)→Lion Heart (4)
    // via the game's GetAdjustedActionId; 0 outside both. UNVERIFIED in game: 3 and 4, from other plugins.
    private static readonly ResourceGauge GnbComboStep = new()
    {
        Read = jgm => jgm->Gunbreaker.AmmoComboStep,
        Write = (jgm, v) => jgm->Gunbreaker.AmmoComboStep = (byte)v,
        Max = 4,
    };

    // Same gauge-driven button-swap pattern as GnbComboStep for the other two route jobs:
    // GetAdjustedActionId reads the step byte, not am->Combo — confirmed by GNB, whose route
    // carries an identical sheet ActionCombo chain yet still needs the gauge to advance the swap.
    // Confiteor→Blade of Faith→Blade of Truth→Blade of Valor: step 0→1→2→3.
    private static readonly ResourceGauge PldConfiteorStep = new()
    {
        Read = jgm => jgm->Paladin.ConfiteorComboStep,
        Write = (jgm, v) => jgm->Paladin.ConfiteorComboStep = (byte)v,
        Max = 3,
    };

    // Scarlet Delirium→Comeuppance→Torcleaver (under Delirium): step 0→1→2. Field is ushort.
    private static readonly ResourceGauge DrkDeliriumStep = new()
    {
        Read = jgm => jgm->DarkKnight.DeliriumStep,
        Write = (jgm, v) => jgm->DarkKnight.DeliriumStep = (ushort)v,
        Max = 2,
    };

    private static readonly ResourceGauge WarBeast = new()
    {
        Read = jgm => jgm->Warrior.BeastGauge,
        Write = (jgm, v) => jgm->Warrior.BeastGauge = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge DrkBlood = new()
    {
        Read = jgm => jgm->DarkKnight.Blood,
        Write = (jgm, v) => jgm->DarkKnight.Blood = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge DrgFocus = new()
    {
        Read = jgm => jgm->Dragoon.FirstmindsFocusCount,
        Write = (jgm, v) => jgm->Dragoon.FirstmindsFocusCount = (byte)v,
        Max = 2,
    };

    private static readonly ResourceGauge NinNinki = new()
    {
        Read = jgm => jgm->Ninja.Ninki,
        Write = (jgm, v) => jgm->Ninja.Ninki = (byte)v,
        Max = 100,
    };

    // Second NIN gauge: Armor Crush stores 2 (cap 5), Aeolian Edge spends 1.
    private static readonly ResourceGauge NinKazematoi = new()
    {
        Read = jgm => jgm->Ninja.Kazematoi,
        Write = (jgm, v) => jgm->Ninja.Kazematoi = (byte)v,
        Max = 5,
    };

    private static readonly ResourceGauge RprSoul = new()
    {
        Read = jgm => jgm->Reaper.Soul,
        Write = (jgm, v) => jgm->Reaper.Soul = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge RprShroud = new()
    {
        Read = jgm => jgm->Reaper.Shroud,
        Write = (jgm, v) => jgm->Reaper.Shroud = (byte)v,
        Max = 100,
    };

    internal static readonly ResourceGauge SamKenki = new()
    {
        Read = jgm => jgm->Samurai.Kenki,
        Write = (jgm, v) => jgm->Samurai.Kenki = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge MchHeat = new()
    {
        Read = jgm => jgm->Machinist.Heat,
        Write = (jgm, v) => jgm->Machinist.Heat = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge MchBattery = new()
    {
        Read = jgm => jgm->Machinist.Battery,
        Write = (jgm, v) => jgm->Machinist.Battery = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge RdmWhite = new ManaGauge
    {
        Read = jgm => jgm->RedMage.WhiteMana,
        Other = jgm => jgm->RedMage.BlackMana,
        Write = (jgm, v) => jgm->RedMage.WhiteMana = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge RdmBlack = new ManaGauge
    {
        Read = jgm => jgm->RedMage.BlackMana,
        Other = jgm => jgm->RedMage.WhiteMana,
        Write = (jgm, v) => jgm->RedMage.BlackMana = (byte)v,
        Max = 100,
    };

    // Filled +1 by each enchanted-melee hit; at 3 the game swaps Verthunder/Veraero(II/III)
    // → Verflare/Verholy (GetAdjustedActionId reads this), which then spend all 3.
    private static readonly ResourceGauge RdmManaStacks = new()
    {
        Read = jgm => jgm->RedMage.ManaStacks,
        Write = (jgm, v) => jgm->RedMage.ManaStacks = (byte)v,
        Max = 3,
    };

    // Aetherflow the action refills to full; Add(+3) clamped to Max=3 gives that.
    private static readonly ResourceGauge SchAetherflow = new()
    {
        Read = jgm => jgm->Scholar.Aetherflow,
        Write = (jgm, v) => jgm->Scholar.Aetherflow = (byte)v,
        Max = 3,
    };

    private static readonly ResourceGauge VprRattlingCoil = new()
    {
        Read = jgm => jgm->Viper.RattlingCoilStacks,
        Write = (jgm, v) => jgm->Viper.RattlingCoilStacks = (byte)v,
        Max = 3,
    };

    private static readonly ResourceGauge VprSerpentOffering = new()
    {
        Read = jgm => jgm->Viper.SerpentOffering,
        Write = (jgm, v) => jgm->Viper.SerpentOffering = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge VprAnguineTribute = new()
    {
        Read = jgm => jgm->Viper.AnguineTribute,
        Write = (jgm, v) => jgm->Viper.AnguineTribute = (byte)v,
        Max = 5,
    };

    // Blood Lily; the healing Lily it's fed from fills passively (a timer, not modelled).
    private static readonly ResourceGauge WhmBloodLily = new()
    {
        Read = jgm => jgm->WhiteMage.BloodLily,
        Write = (jgm, v) => jgm->WhiteMage.BloodLily = (byte)v,
        Max = 3,
    };

    private static readonly ResourceGauge DncFeathers = new()
    {
        Read = jgm => jgm->Dancer.Feathers,
        Write = (jgm, v) => jgm->Dancer.Feathers = (byte)v,
        Max = 4,
    };

    private static readonly ResourceGauge WhmLily = new()
    {
        Read = jgm => jgm->WhiteMage.Lily,
        Write = (jgm, v) => jgm->WhiteMage.Lily = (byte)v,
        Max = 3,
    };

    private static readonly ResourceGauge SgeAddersgall = new()
    {
        Read = jgm => jgm->Sage.Addersgall,
        Write = (jgm, v) => jgm->Sage.Addersgall = (byte)v,
        Max = 3,
    };

    // UNVERIFIED: how far the landscape reaches; no sheet has it.
    private const float StarryMuseRadius = 8f;

    private static readonly IActionEffect HoroscopeHelios = Give(Holding(Target, 1890), 1891, 30f, then: (_, member, _) => member.RemoveStatus(1890));

    // Extra scalar gauges: some are spender-only (ApplyCost targets, no in-sim generation yet, so
    // cost no-ops at 0); DncEsprit / PctPalette / PctPaint below now also generate.
    // Standard / Technical Finish → dmg + Last Dance Ready; dmg + Flourishing Finish + Dance of Dawn Ready.
    private static readonly IActionEffect[] StandardFinish = [Status(1821, 60f), Give(Partner, 2105, 60f), Status(3867, 30f)];
    private static readonly IActionEffect[] TechnicalFinish = [Give(Party(30f), 1822, 20f), Status(2698, 30f), Status(3869, 30f)];

    internal static readonly ResourceGauge MnkChakra = new() { Read = jgm => jgm->Monk.Chakra, Write = (jgm, v) => jgm->Monk.Chakra = (byte)v, Max = 5, Raised = (1182, 10), KeepsExcess = true };
    internal static readonly ResourceGauge DncEsprit = new() { Read = jgm => jgm->Dancer.Esprit, Write = (jgm, v) => jgm->Dancer.Esprit = (byte)v, Max = 100 };
    private static readonly ResourceGauge BrdSoulVoice = new() { Read = jgm => jgm->Bard.SoulVoice, Write = (jgm, v) => jgm->Bard.SoulVoice = (byte)v, Max = 100 };
    internal static readonly ResourceGauge SamMeditation = new() { Read = jgm => jgm->Samurai.MeditationStacks, Write = (jgm, v) => jgm->Samurai.MeditationStacks = (byte)v, Max = 3 };
    private static readonly ResourceGauge RprLemureShroud = new() { Read = jgm => jgm->Reaper.LemureShroud, Write = (jgm, v) => jgm->Reaper.LemureShroud = (byte)v, Max = 5 };
    private static readonly ResourceGauge RprVoidShroud = new() { Read = jgm => jgm->Reaper.VoidShroud, Write = (jgm, v) => jgm->Reaper.VoidShroud = (byte)v, Max = 8 };
    internal static readonly ResourceGauge SgeAddersting = new() { Read = jgm => jgm->Sage.Addersting, Write = (jgm, v) => jgm->Sage.Addersting = (byte)v, Max = 3 };
    // The client swaps in the Eukrasian spells off this gauge byte, not off the Eukrasia status.
    private static readonly ResourceGauge SgeEukrasia = new() { Read = jgm => jgm->Sage.Eukrasia, Write = (jgm, v) => jgm->Sage.Eukrasia = (byte)v, Max = 1 };
    private static readonly ResourceGauge PctPalette = new() { Read = jgm => jgm->Pictomancer.PalleteGauge, Write = (jgm, v) => jgm->Pictomancer.PalleteGauge = (byte)v, Max = 100 };
    private static readonly ResourceGauge PctPaint = new() { Read = jgm => jgm->Pictomancer.Paint, Write = (jgm, v) => jgm->Pictomancer.Paint = (byte)v, Max = 5 };
    private static readonly ResourceGauge BlmPolyglot = new() { Read = jgm => jgm->BlackMage.PolyglotStacks, Write = (jgm, v) => jgm->BlackMage.PolyglotStacks = (byte)v, Max = 3 };
    // Real pulls show no Dark Arts status: the client goes by this alone.
    internal static readonly ResourceGauge DrkDarkArts = new() { Read = jgm => jgm->DarkKnight.DarkArtsState, Write = (jgm, v) => jgm->DarkKnight.DarkArtsState = (byte)v, Max = 1 };
    private static readonly IActionEffect[] Darkside = [Extend(751, 30f, 60f, grants: true), new GaugeEffect(DrkDarkArts, -1)];
    internal static readonly ResourceGauge SchFaerie = new() { Read = jgm => jgm->Scholar.FairyGauge, Write = (jgm, v) => jgm->Scholar.FairyGauge = (byte)v, Max = 100 };
    private static readonly ResourceGauge PldOath = new() { Read = jgm => jgm->Paladin.OathGauge, Write = (jgm, v) => jgm->Paladin.OathGauge = (byte)v, Max = 100 };

    // Gauges with time-based behavior, ticked by TimedGaugeHandler.
    public static readonly TimedGauge[] TimedGauges =
    [
        new(JobId.WhiteMage, WhmLily, 20f, decay: false, writeTimer: (jgm, v) => jgm->WhiteMage.LilyTimer = (short)v),        // Healing Lily: +1 every 20s
        new(JobId.Sage, SgeAddersgall, 20f, decay: false, writeTimer: (jgm, v) => jgm->Sage.AddersgallTimer = (short)v), // Addersgall: +1 every 20s
        new(JobId.Gunbreaker, GnbComboStep, 30f, decay: true),    // Gnashing Fang and Reign of Beasts combos: reset to 0 after 30s (no visual timer field)
        new(JobId.Paladin, PldConfiteorStep, 30f, decay: true), // Confiteor route: safety reset if abandoned mid-combo
        new(JobId.DarkKnight, DrkDeliriumStep, 30f, decay: true),  // Scarlet Delirium route: safety reset if abandoned mid-combo
    ];

    // The server sends these beside the statuses. By the sheets, Stardiver and Starcross cost the Dragoon's state 2, and
    // Geirskogul turns into Nastrond by the gauge. UNVERIFIED in game, as is that Shadowbringer goes by Darkside's timer
    // (real pulls show no such status) and the Reaper's swaps by Enshrouded's.
    public static readonly StatusGauge[] StatusGauges =
    [
        new(JobId.Dragoon, LifeOfTheDragon, (jgm, ms) => { jgm->Dragoon.LotdTimer = (short)ms; jgm->Dragoon.LotdState = (byte)(ms > 0 ? 2 : 0); }),
        new(JobId.DarkKnight, 751, (jgm, ms) => jgm->DarkKnight.DarksideTimer = (ushort)ms),   // Darkside
        new(JobId.Machinist, 2688, (jgm, ms) =>   // Overheated
        {
            jgm->Machinist.OverheatTimeRemaining = (short)ms;
            jgm->Machinist.TimerActive = (byte)(ms > 0 ? jgm->Machinist.TimerActive | 1 : jgm->Machinist.TimerActive & ~1);
        }),
        new(JobId.Reaper, 2593, (jgm, ms) => jgm->Reaper.EnshroudedTimeRemaining = (ushort)ms),   // Enshrouded
    ];

    private const ushort LifeOfTheDragon = 3177, StarcrossReady = 3846;

    public const uint Sprint = 3, ArmsLength = 7548, Surecast = 7559, Provoke = 7533, Shirk = 7537, PassageOfArms = 7385, WardensPaean = 3561;
    public const ushort PassageOfArmsStatus = 1175;
    // Real pulls: 0.62-0.67s from the action to the status. The wings keep the way the player faces then.
    public const float PassageOfArmsDelay = 0.62f;
    public const ushort SprintStatus = 50;

    // Resolved even with the module off: they change how a mechanic plays out, not just a rotation.
    private static readonly HashSet<uint> AlwaysResolved =
        [Sprint, ArmsLength, Surecast, Provoke, Shirk, Esuna.ActionId, WardensPaean, .. TankStances.All.SelectMany(stance => new[] { stance.Action, stance.Release })];

    private static readonly Dictionary<uint, IActionEffect[]> Actions = new()
    {
        // All jobs
        [Sprint]     = [Status(SprintStatus, 10f, 30)],   // Param = speed
        [ArmsLength] = [Status(1209, 6f)],
        [Surecast]   = [Status(160, 6f)],

        // GNB
        [16145] = [Combo(Gauge(GnbCartridge, 1)), SetGauge(GnbComboStep, 0)],   // Solid Barrel (+ breaks Gnashing Fang)
        [16149] = [Combo(Gauge(GnbCartridge, 1)), SetGauge(GnbComboStep, 0)],   // Demon Slaughter (+ breaks)
        // Bloodfest → 3 cartridges with the cap at 6 while it lasts + Ready to Reign
        [16164] = [Give(Self, Bloodfest, 30f, then: (ctx, _, status) => status.RanOut = () => new GaugeEffect(GnbCartridge, 0).Apply(ctx)), Gauge(GnbBloodfest, 3), Status(3840, 30f)],
        // Gnashing Fang route (step 0→1→2→0) + the Ready-to status that lights the Continuation:
        [16146] = [SetGauge(GnbComboStep, 1), Status(1842, 10f)],   // Gnashing Fang → Ready to Rip
        [16147] = [SetGauge(GnbComboStep, 2), Status(1843, 10f)],   // Savage Claw → Ready to Tear
        [16150] = [SetGauge(GnbComboStep, 0), Status(1844, 10f)],  // Wicked Talon → Ready to Gouge
        // GNB's other combos break it (can't run two at once), and Reign of Beasts has steps of its own:
        [16137] = [SetGauge(GnbComboStep, 0)],   // Keen Edge
        [16139] = [Combo(Status(1898, 30f)), SetGauge(GnbComboStep, 0)],   // Brutal Shell (+ its barrier)
        [16141] = [SetGauge(GnbComboStep, 0)],   // Demon Slice
        [36937] = [SetGauge(GnbComboStep, 3)],   // Reign of Beasts → Noble Blood
        [36938] = [SetGauge(GnbComboStep, 4)],   // Noble Blood → Lion Heart
        [36939] = [SetGauge(GnbComboStep, 0)],   // Lion Heart
        // buffs / Continuation procs:
        [16138] = [Status(1831, 20f), Status(3886, 30f)],   // No Mercy (+ Ready to Break)
        [16162] = [Status(2686, 10f)],                      // Burst Strike → Ready to Blast
        [16163] = [Status(3839, 10f)],                      // Fated Circle → Ready to Raze
        // mitigation:
        [16152] = [Status(1836, 10f)],                      // Superbolide
        [16148] = [Status(3838, 15f)], [36935] = [Status(3838, 15f)],   // Nebula / Great Nebula → Great Nebula
        [16140] = [Status(1832, 20f)],                      // Camouflage
        [16160] = [TargetStatus(1839, 15f)],                // Heart of Light
        [16161] = [TargetStatus(2683, 8f), TargetStatus(2684, 4f), TargetStatus(2685, 20f, 50), ShareBrutalShell()],   // Heart of Stone → Heart of Corundum + Clarity + Catharsis
        [25758] = [TargetStatus(2683, 8f), TargetStatus(2684, 4f), TargetStatus(2685, 20f, 50), ShareBrutalShell()],   // Heart of Corundum

        [16151] = [TargetStatus(1835, 18f)],                // Aurora

        // Tank role
        [7531] = [Status(1191, 20f)],   // Rampart
        [7535] = [EnemyStatus(1193, 15f)],   // Reprisal
        [Provoke] = [new ProvokeEffect()],
        [Shirk] = [new ShirkEffect()],

        // Other roles
        [7549] = [EnemyStatus(1195, 15f)],   // Feint
        [7560] = [EnemyStatus(1203, 15f)],   // Addle
        [7542] = [Status(84, 20f)],          // Bloodbath
        [7546] = [Status(1250, 10f)],        // True North
        [7562] = [Status(1204, 21f)],        // Lucid Dreaming

        // Cleanses
        [Esuna.ActionId] = [Dispel()],   // Esuna
        [WardensPaean] = [PaeanBarrier(), Dispel()],   // The Warden's Paean (SimCharacter.AddStatus has the barrier stop the next debuff)

        // Tank LB3
        [199]   = [LimitBreakStatus(196, 8f)],    // Last Bastion
        [4240]  = [LimitBreakStatus(863, 8f)],    // Land Waker
        [4241]  = [LimitBreakStatus(864, 8f)],    // Dark Force
        [17105] = [LimitBreakStatus(1931, 8f)],   // Gunmetal Soul

        // WAR
        [37] = [Combo(Gauge(WarBeast, 10))],   // Maim
        [42] = [Combo(Gauge(WarBeast, 20))],   // Storm's Path
        [45] = [Combo(Gauge(WarBeast, 10), Extend(2677, 30f, 60f, grants: true))],   // Storm's Eye (+ Surging Tempest)
        [52] = [Gauge(WarBeast, 50), Status(1897, 30f)],          // Infuriate (+ Nascent Chaos)
        [16462] = [Combo(Extend(2677, 30f, 60f, grants: true), Gauge(WarBeast, 20))],  // Mythril Tempest → Surging Tempest + 20 Beast
        [7389]  = [Status(1177, 15f, 3), Status(2624, 30f), Status(2663, 15f), Extend(2677, 10f, 60f, grants: false)],  // Inner Release (3 stk) + Primal Rend Ready + Inner Strength
        [3549]  = [Recast(52, 5f)], [3550] = [Recast(52, 5f)], [16465] = [Recast(52, 5f)], [16463] = [Recast(52, 5f)],   // Fell Cleave / Decimate and their upgrades → 5s off Infuriate
        [25753] = [Status(3834, 20f)],         // Primal Rend → Primal Ruination Ready
        // mitigation:
        [43]    = [Status(409, 10f)],          // Holmgang
        [44]    = [Give(Self, 3832, 15f, then: Primeval)], [36923] = [Give(Self, 3832, 15f, then: Primeval)],   // Vengeance / Damnation → Damnation (+ Primeval Impulse)
        [3552]  = [Status(2681, 15f)],         // Equilibrium
        [40]    = [Status(87, 10f)],           // Thrill of Battle
        [7388]  = [ShakeItOff()],   // Shake It Off (+ Over Time)
        [3551]  = [Status(2678, 8f), Status(2679, 4f), Status(2680, 20f)],   // Raw Intuition → Bloodwhetting + Stem the Flow + Stem the Tide
        [25751] = [Status(2678, 8f), Status(2679, 4f), Status(2680, 20f)],   // Bloodwhetting
        [16464] = [Status(1857, 8f), TargetStatus(1858, 8f), TargetStatus(2679, 4f), TargetStatus(2680, 20f)],   // Nascent Flash → Nascent Glint + Stem the Flow + Stem the Tide on the target

        // DRK
        [3632]  = [Combo(Gauge(DrkBlood, 20))],   // Souleater
        [16468] = [Combo(Gauge(DrkBlood, 20))],   // Stalwart Soul
        [7390]  = [Status(3836, 15f, 3), Status(742, 15f, 3)], // Delirium (3 stk) + Blood Weapon (3 stk)
        // Edge/Flood → Darkside, for Dark Arts if there is one
        [16470] = Darkside, [16469] = Darkside, [16467] = Darkside, [16466] = Darkside,
        [3624]  = [Recast(36926, 5f)],            // Unmend → 5s off Shadowstride
        [3639]  = [Status(749, 15f), Drawn(GroundCircles.SaltedEarth, 749, 5f)],   // Salted Earth, which Salt and Darkness needs up
        [16472] = [Status(3837, 30f)],            // Living Shadow → Scorn
        [7393]  = [Give(Target, 1178, 7f, then: DarkArts)],   // The Blackest Night (+ Dark Arts once it is used up)
        // mitigation:
        [3638]  = [Status(810, 10f)],             // Living Dead
        [3636]  = [Status(3835, 15f), Status(3902, 20f, 50)], [36927] = [Status(3835, 15f), Status(3902, 20f, 50)],   // Shadow Wall / Shadowed Vigil (+ Vigilant)
        [3634]  = [Status(746, 10f)],             // Dark Mind
        [16471] = [TargetStatus(1894, 15f)],      // Dark Missionary
        [25754] = [TargetStatus(2682, 10f)],      // Oblation
        // Scarlet Delirium route (under Delirium): step drives Scarlet Delirium→Comeuppance→Torcleaver swap.
        [36928] = [Gauge(DrkDeliriumStep, 1)],    // Scarlet Delirium → step 1 (Comeuppance)
        [36929] = [Gauge(DrkDeliriumStep, 1)],    // Comeuppance → step 2 (Torcleaver)
        [36930] = [Gauge(DrkDeliriumStep, -2)],   // Torcleaver → ends route

        // DRG
        [16479] = [Gauge(DrgFocus, 1)],   // Raiden Thrust
        [25770] = [Gauge(DrgFocus, 1)],   // Draconian Fury
        [85]    = [Status(1864, 20f)],   // Lance Charge
        [3557]  = [TargetStatus(786, 20f)],    // Battle Litany
        [83]    = [Status(116, 5f)],     // Life Surge
        [36955] = [Combo(Status(2720, 30f))], [87] = [Combo(Status(2720, 30f))], [7397] = [Combo(Status(2720, 30f))], // Spiral Blow/Disembowel/Sonic Thrust → Power Surge (combo bonus)
        [36952] = [Combo(Status(1863, 30f))], [16477] = [Combo(Status(1863, 30f))],  // Drakesbane/Coerthan Torment → Draconian Fire (combo bonus)
        [16478] = [Status(1243, 15f)], [92] = [Status(1243, 15f)],     // High Jump/Jump → Dive Ready
        [94]    = [Status(1870, 15f)],   // Elusive Jump → Enhanced Piercing Talon
        [96]    = [Status(3845, 30f)],   // Dragonfire Dive → Dragon's Flight
        // Geirskogul → Life of the Dragon (Starcross Ready ends with it) + Nastrond Ready
        [3555]  = [Give(Self, LifeOfTheDragon, 20f, then: (ctx, _, life) => life.RanOut = () => ctx.Caster.RemoveStatus(StarcrossReady)), Status(3844, 20f)],
        [16480] = [Status(StarcrossReady, 20f)],   // Stardiver → Starcross Ready

        // NIN
        [2240]  = [Gauge(NinNinki, 5)],          // Spinning Edge
        [2242]  = [Combo(Gauge(NinNinki, 5))],   // Gust Slash
        [2247]  = [Gauge(NinNinki, 5)],          // Throwing Dagger
        [2254]  = [Gauge(NinNinki, 5)],          // Death Blossom
        [2255]  = [Combo(Gauge(NinNinki, 15)), Gauge(NinKazematoi, -1)],  // Aeolian Edge (spends 1 Kazematoi)
        [3563]  = [Combo(Gauge(NinNinki, 15), Gauge(NinKazematoi, 2))],   // Armor Crush (+2 Kazematoi, combo)
        [16488] = [Combo(Gauge(NinNinki, 5))],   // Hakke Mujinsatsu
        [16489] = [Gauge(NinNinki, 50), Status(2689, 30f)], // Meisui (+ Meisui status)
        [25774] = [Gauge(NinNinki, 10)],         // Phantom Kamaitachi
        [25777] = [Gauge(NinNinki, 5)],          // Forked Raiju
        [25778] = [Gauge(NinNinki, 5)],          // Fleeting Raiju
        [36957] = [Gauge(NinNinki, 40), Unlocks(36960, Status(3850, 30f))], // Dokumori (+ Higi)
        [2264]  = [Status(497, 15f)],                     // Kassatsu
        [2241]  = [Status(488, 20f)],                     // Shade Shift
        [2266]  = [Recast(2262, 60f)], [2267] = [Recast(2262, 60f)], [2268] = [Recast(2262, 60f)],   // Katon / Raiton / Hyoton → Shukuchi's charge back
        [7403]  = [Status(1186, 6f), Unlocks(36961, Status(3851, 30f))],  // Ten Chi Jin + Tenri Jindo Ready
        [2270]  = [Status(501, 18f), Drawn(GroundCircles.Doton, 501, 5f)], [18880] = [Status(501, 18f), Drawn(GroundCircles.Doton, 501, 5f)],   // Doton
        [16493] = [Status(1954, 30f, 5), Unlocks(25774, Status(2723, 45f))], // Bunshin (5 stk) + Phantom Kamaitachi Ready
        [2269]  = [Status(3848, 20f)],                    // Huton → Shadow Walker
        [2271]  = [Status(3848, 20f)],                    // Suiton → Shadow Walker
        [18879] = [Status(3848, 20f)],                    // Huton (Ten Chi Jin) → Shadow Walker
        [18881] = [Status(3848, 20f)],                    // Suiton (Ten Chi Jin) → Shadow Walker

        // RPR
        [24373] = [Gauge(RprSoul, 10)],          // Slice
        [24374] = [Combo(Gauge(RprSoul, 10))],   // Waxing Slice
        [24375] = [Combo(Gauge(RprSoul, 10))],   // Infernal Slice
        [24376] = [Gauge(RprSoul, 10)],          // Spinning Scythe
        [24377] = [Combo(Gauge(RprSoul, 10))],   // Nightmare Scythe
        [24380] = [Gauge(RprSoul, 50)],          // Soul Slice
        [24381] = [Gauge(RprSoul, 50)],          // Soul Scythe
        [24386] = [Gauge(RprSoul, 10)],          // Harpe
        [24388] = [Gauge(RprSoul, 10)],          // Harvest Moon
        [24382] = [Gauge(RprShroud, 10), Status(2589, 60f)],  // Gibbet (+ Enhanced Gallows)
        [24383] = [Gauge(RprShroud, 10), Status(2588, 60f)],  // Gallows (+ Enhanced Gibbet)
        [24384] = [Gauge(RprShroud, 10)],        // Guillotine
        [36970] = [Gauge(RprShroud, 10), Status(2589, 60f)],  // Executioner's Gibbet (+ Enhanced Gallows)
        [36971] = [Gauge(RprShroud, 10), Status(2588, 60f)],  // Executioner's Gallows (+ Enhanced Gibbet)
        [36972] = [Gauge(RprShroud, 10)],        // Executioner's Guillotine
        // status grants:
        [24389] = [Status(2587, 30f)], [24392] = [Status(2587, 30f)], [24390] = [Status(2587, 30f)], [24391] = [Status(2587, 30f)], // → Soul Reaver
        [24395] = [Gauge(RprVoidShroud, 1), Status(2591, 30f)], [24396] = [Gauge(RprVoidShroud, 1), Status(2590, 30f)], // Void/Cross Reaping → +1 Void Shroud + Enhanced Cross/Void
        [24397] = [Gauge(RprVoidShroud, 1)],   // Grim Reaping → +1 Void Shroud
        [24394] = [Gauge(RprLemureShroud, 5), Status(2593, 30f), Status(3857, 30f)],  // Enshroud → 5 Lemure Shroud + Enshrouded + Oblatio
        [24393] = [Status(3858, 30f, 2)],                  // Gluttony → Executioner (2 stk)
        [24387] = [Status(2594, 0f)],                      // Soulsow (no-expiry)
        [24401] = [Status(2845, 10f), Status(2595, 10f), Drawn(GroundCircles.Hellsgate, 2595, 1f)], [24402] = [Status(2845, 10f), Status(2595, 10f), Drawn(GroundCircles.Hellsgate, 2595, 1f)], // Ingress/Egress → Enhanced Harpe + Threshold
        [24385] = [Take(Self, 2592), Status(3905, 30f), Status(3859, 30f)],  // Plentiful Harvest → Ideal Host + Perfectio Occulta
        [24398] = [Status(3860, 30f)],                     // Communio → Perfectio Parata
        [24405] = [TargetStatus(2599, 20f), TargetStatus(2600, 5f), Status(2972, 6f), ImmortalSacrifices()],   // Arcane Circle + Circle of Sacrifice, Bloodsown Circle
        [24404] = [Give(Self, 2597, 5f, then: CrestReturns)],   // Arcane Crest → Crest of Time Borrowed

        // SAM — Kenki only; Sen is a flag set, handled elsewhere if ever
        [36963] = [Gauge(SamKenki, 5)],          // Gyofu (upgrades from Hakaze)
        [7478]  = [Combo(Gauge(SamKenki, 5), Status(1298, 40f))],   // Jinpu (+ Fugetsu)
        [7479]  = [Combo(Gauge(SamKenki, 5), Status(1299, 40f))],   // Shifu (+ Fuka)
        [7480]  = [Combo(Gauge(SamKenki, 15))],  // Yukikaze
        [7481]  = [Combo(Gauge(SamKenki, 10)), Meikyo(Status(1298, 40f))],  // Gekko (+ Fugetsu under Meikyo Shisui)
        [7482]  = [Combo(Gauge(SamKenki, 10)), Meikyo(Status(1299, 40f))],  // Kasha (+ Fuka under Meikyo Shisui)
        [25780] = [Gauge(SamKenki, 10)],         // Fuko (upgrades from Fuga)
        [7484]  = [Combo(Gauge(SamKenki, 10), Status(1298, 40f))],  // Mangetsu (+ Fugetsu)
        [7485]  = [Combo(Gauge(SamKenki, 10), Status(1299, 40f))],  // Oka (+ Fuka)
        [7486]  = [Gauge(SamKenki, 10)],         // Enpi
        [16482] = [Gauge(SamKenki, 50), Status(2959, 30f), Status(3855, 30f)], // Ikishoten (+ Ogi Namikiri Ready + Zanshin Ready)
        [7493]  = [Status(1236, 15f)],           // Hissatsu: Yaten → Enhanced Enpi
        [7499]  = [Status(1233, 20f, 3), Status(3856, 30f)], // Meikyo Shisui (3 stk) + Tendo
// iaijutsu → Tsubame-gaeshi, one status for each it can repeat + Meditation
        [7488]  = [Status(3852, 30f), Gauge(SamMeditation, 1)], [7487] = [Status(4216, 30f), Gauge(SamMeditation, 1)], [36965] = [Status(4217, 30f), Gauge(SamMeditation, 1)], [36966] = [Status(4218, 30f), Gauge(SamMeditation, 1)],
        [7498]  = [Give(Self, 1232, 4f, then: TakesOne)], [36962] = [Give(Self, 3853, 4f, then: TakesOne)],   // Third Eye / Tengentsu
        [7497]  = [Status(HeldActionHandler.Meditate, 15f, 5176)],   // Meditate; ticks and ends in HeldActionHandler
        [7489]  = [Gauge(SamMeditation, 1), EnemyStatus(1228, 60f)], [25781] = [Gauge(SamMeditation, 1)], // Higanbana / Ogi Namikiri → +1 Meditation

        // MCH — max-level (Heated) ids; combo prereqs upgrade, resolved via PlayerCombo
        [7411]  = [Gauge(MchHeat, 5)],                                 // Heated Split Shot
        [7412]  = [Combo(Gauge(MchHeat, 5))],                          // Heated Slug Shot
        [7413]  = [Combo(Gauge(MchHeat, 5), Gauge(MchBattery, 10))],   // Heated Clean Shot
        [2870]  = [Gauge(MchHeat, 5)],                                 // Spread Shot
        [25786] = [Gauge(MchHeat, 10)],                               // Scattergun
        [16500] = [Gauge(MchBattery, 20)],                            // Air Anchor
        [25788] = [Gauge(MchBattery, 20), Status(3865, 30f)],         // Chain Saw (+ Excavator Ready)
        [36981] = [Gauge(MchBattery, 20)],                            // Excavator
        [2876]  = [Status(851, 5f)],                                  // Reassemble → Reassembled
        [17209] = [Status(2688, 10f, 5)],                             // Hypercharge → Overheated (5 stk)
        [7414]  = [Status(3864, 30f), Status(3866, 30f)],             // Barrel Stabilizer → Hypercharged + Full Metal Machinist
        [16889] = [TargetStatus(1951, 15f)],                          // Tactician
        [2887]  = [EnemyStatus(860, 10f)],                            // Dismantle
        [7418]  = [Status(HeldActionHandler.Flamethrower, 10f)],      // Flamethrower; ends in HeldActionHandler
        [2878]  = [EnemyStatus(861, 10f), Status(1946, 10f)],                                // Wildfire → self-status (enables Detonator)

        // RDM — all flat: mana is "Additional Effect", never combo-gated
        [37004] = [Gauge(RdmWhite, 2), Gauge(RdmBlack, 2)],   // Jolt III
        [7524]  = [Gauge(RdmWhite, 2), Gauge(RdmBlack, 2)],   // Jolt II (below level 84)
        [7503]  = [Gauge(RdmWhite, 2), Gauge(RdmBlack, 2)],   // Jolt (below level 62)
        [7509]  = [Gauge(RdmWhite, 3), Gauge(RdmBlack, 3)],   // Scatter (below level 66)
        [37006] = [Gauge(RdmWhite, 3), Gauge(RdmBlack, 3)],   // Grand Impact
        [16526] = [Gauge(RdmWhite, 3), Gauge(RdmBlack, 3)],   // Impact
        [7511]  = [Gauge(RdmWhite, 5)],                       // Verstone
        [7510]  = [Gauge(RdmBlack, 5)],                       // Verfire
        [25856] = [Gauge(RdmWhite, 6), While(1238, spend: true, [Status(1235, 30f)], Random(0.5f, Status(1235, 30f)))],    // Veraero III (+ Verstone Ready, 50%; certain under Acceleration)
        [25855] = [Gauge(RdmBlack, 6), While(1238, spend: true, [Status(1234, 30f)], Random(0.5f, Status(1234, 30f)))],    // Verthunder III (+ Verfire Ready, 50%; certain under Acceleration)
        [16525] = [Gauge(RdmWhite, 7)],                       // Veraero II
        [16524] = [Gauge(RdmBlack, 7)],                       // Verthunder II
        [7526]  = [new BehindEffect(RdmWhite, RdmBlack, 0.2f, Status(1235, 30f)), Gauge(RdmWhite, 11), Gauge(RdmManaStacks, -3)],   // Verholy (+11 W, -3 stacks, 20% Verstone Ready; certain with less White than Black)
        [7525]  = [new BehindEffect(RdmBlack, RdmWhite, 0.2f, Status(1234, 30f)), Gauge(RdmBlack, 11), Gauge(RdmManaStacks, -3)],   // Verflare (+11 B, -3 stacks, 20% Verfire Ready; certain with less Black than White)
        [16530] = [Gauge(RdmWhite, 4), Gauge(RdmBlack, 4)],   // Scorch
        [25858] = [Gauge(RdmWhite, 4), Gauge(RdmBlack, 4)],   // Resolution
        [7505]  = [Gauge(RdmBlack, 6), Random(0.5f, Status(1234, 30f))],   // Verthunder, below level 62 (+ Verfire Ready, 50%)
        [7507]  = [Gauge(RdmWhite, 6), Random(0.5f, Status(1235, 30f))],   // Veraero, below level 62 (+ Verstone Ready, 50%)
        [7518]  = [Status(1238, 20f), Unlocks(37006, Status(3877, 30f))],  // Acceleration + Grand Impact Ready
        [7520]  = [Status(1239, 20f), Give(Others(30f), 1297, 20f), Unlocks(37005, Status(3876, 30f))],  // Embolden + Thorned Flourish
        [7521]  = [Status(1971, 30f), Status(3875, 30f, 3), Unlocks(37007, Status(3878, 30f))], // Manafication → range + Magicked Swordplay (3 stk) + Prefulgence Ready
        // Enchanted melee each grant 1 Mana Stack (at 3, Verthunder/Veraero → Verflare/Verholy):
        [7527] = [Gauge(RdmManaStacks, 1)], [7528] = [Gauge(RdmManaStacks, 1)], [7529] = [Gauge(RdmManaStacks, 1)], // Enchanted Riposte/Zwerchhau/Redoublement
        [45960] = [Gauge(RdmManaStacks, 1)], [45961] = [Gauge(RdmManaStacks, 1)], [45962] = [Gauge(RdmManaStacks, 1)], // the same under Manafication
        [7530] = [Gauge(RdmManaStacks, 1)], [37002] = [Gauge(RdmManaStacks, 1)], [37003] = [Gauge(RdmManaStacks, 1)], // Enchanted Moulinet/Deux/Trois
        [25857] = [TargetStatus(2707, 10f)],   // Magick Barrier

        // SCH — an Aetherflow action also fills the Faerie Gauge; what the faerie does is given by the press itself
        [166]  = [Gauge(SchAetherflow, 3)],   // Aetherflow
        [3587] = [Gauge(SchAetherflow, 3), Status(791, 30f)],   // Dissipation
        [167]  = [Gauge(SchFaerie, 10)], [189] = [Gauge(SchFaerie, 10), Heal(Target, 600f)], [3583] = [Gauge(SchFaerie, 10), Heal(Party(30f), 400f)],   // Energy Drain, Lustrate, Indomitability
        [188]  = [Gauge(SchFaerie, 10), Area(1944, 15f, 299, 15f, circle: GroundCircles.SacredSoil)],   // Sacred Soil
        [7434] = [Gauge(SchFaerie, 10), TargetStatus(1220, 45f, 50)],   // Excogitation
        [190]  = [Heal(Target, 400f)],                     // Physick
        [185]  = [Heal(Target, 300f), .. Adloquium(540f)], [186] = [Heal(Party(30f), 200f), .. Succor(320f)], [37013] = [Heal(Party(30f), 200f), .. Succor(360f)],   // Adloquium / Succor / Concitation: Recitation makes them critical
        [37015] = [Galvanize(Target, 648f)], [37016] = [Galvanize(Target, 432f)],   // Manifestation / Accession: the Seraphism buttons, not under Recitation
        [3585] = [Deploy()],                  // Deployment Tactics
        [3586] = [Status(792, 15f)], [37037] = [Status(792, 15f)],   // Emergency Tactics
        [16537] = [Fairy(315, 1874, 21f, 20f), Hot(Party(20f))],    // Whispering Dawn / Angel's Whisper
        [16538] = [Fairy(317, 1875, 20f, 30f)],    // Fey / Seraphic Illumination
        [16546] = [Give(Party(30f), 1917, 30f)],   // Consolation → Seraphic Veil
        [7436]  = [EnemyStatus(1221, 20f), Status(3882, 30f)],   // Chain Stratagem (+ Impact Imminent)
        [16542] = [Status(1896, 15f)],        // Recitation
        [25867] = [TargetStatus(2710, 10f)],  // Protraction
        [25868] = [TargetStatus(2711, 20f), TargetStatus(2712, 10f, 30)],   // Expedient → Desperate Measures + Expedience (param = speed)
        [37014] = [Area(3884, 20f, 3885, 50f, follows: true), Status(4327, 20f), Recast(3586, 15f)],   // Seraphism → self-status (Manifestation/Accession/Seraphic Halo swaps)

        // VPR
        [34620] = [Gauge(VprRattlingCoil, 1)],      // Vicewinder
        [34623] = [Gauge(VprRattlingCoil, 1)],      // Vicepit
        [34647] = [Gauge(VprRattlingCoil, 1), Status(3671, 30f)],   // Serpent's Ire (+ Ready to Reawaken)
        [34610] = [Gauge(VprSerpentOffering, 10), Status(3647, 60f)],  // Flanksting Strike (+ Hindstung Venom)
        [34611] = [Gauge(VprSerpentOffering, 10), Status(3648, 60f)],  // Flanksbane Fang (+ Hindsbane Venom)
        [34612] = [Gauge(VprSerpentOffering, 10), Status(3646, 60f)],  // Hindsting Strike (+ Flanksbane Venom)
        [34613] = [Gauge(VprSerpentOffering, 10), Status(3645, 60f)],  // Hindsbane Fang (+ Flankstung Venom)
        [34618] = [Gauge(VprSerpentOffering, 10), Status(3650, 60f)],  // Jagged Maw (+ Grimskin's Venom)
        [34619] = [Gauge(VprSerpentOffering, 10), Status(3649, 60f)],  // Bloodied Maw (+ Grimhunter's Venom)
        [34621] = [Gauge(VprSerpentOffering, 5), Status(3668, 40f), Status(3657, 30f)],   // Hunter's Coil (+ Hunter's Instinct + Hunter's Venom)
        [34622] = [Gauge(VprSerpentOffering, 5), Status(3669, 40f), Status(3658, 30f)],   // Swiftskin's Coil (+ Swiftscaled + Swiftskin's Venom)
        [34624] = [Gauge(VprSerpentOffering, 5), Status(3668, 40f), Status(3659, 30f)],   // Hunter's Den (+ Hunter's Instinct + Fellhunter's Venom)
        [34625] = [Gauge(VprSerpentOffering, 5), Status(3669, 40f), Status(3660, 30f)],   // Swiftskin's Den (+ Swiftscaled + Fellskin's Venom)
        [34626] = [Gauge(VprAnguineTribute, 5), Status(3670, 30f)],  // Reawaken (+ Reawakened)
        [34606] = [Status(3772, 60f)], [34614] = [Status(3772, 60f)],  // Steel Fangs/Maw → Honed Reavers
        [34607] = [Status(3672, 60f)], [34615] = [Status(3672, 60f)],  // Reaving Fangs/Maw → Honed Steel
        [34608] = [Status(3668, 40f)], [34616] = [Status(3668, 40f)],  // Hunter's Sting/Bite → Hunter's Instinct
        [34609] = [Status(3669, 40f)], [34617] = [Status(3669, 40f)],  // Swiftskin's Sting/Bite → Swiftscaled
        [34633] = [Status(3665, 60f)],                               // Uncoiled Fury → Poised for Twinfang

        // WHM — Blood Lily only; casting these needs a Lily (passive gauge, not fed here)
        [16531] = [Gauge(WhmBloodLily, 1), Heal(Target, 800f)],   // Afflatus Solace
        [16534] = [Gauge(WhmBloodLily, 1), Heal(Party(30f), 400f)],   // Afflatus Rapture
        [136]   = [Status(157, 15f), Status(3879, 30f, 3)],   // Presence of Mind → self-haste + Sacred Sight (3 stk)
        [16536] = [Area(1872, 20f, 1873, 50f, follows: true), Status(3881, 30f)],   // Temperance (+ Divine Grace, enabling Divine Caress)
        [37011] = [Give(Target, 3903, 10f, then: ThenDivineAura), Heal(Target, 400f)],   // Divine Caress, then Divine Aura
        [137]   = [TargetStatus(158, 18f), Hot(Target)], [133] = [Heal(Party(30f), 250f), TargetStatus(150, 15f), Hot(Party(30f))], [37010] = [Heal(Party(30f), 250f), TargetStatus(3880, 15f), Hot(Party(30f))],   // Regen / Medica II / Medica III
        [135]   = [Heal(Target, 800f)],       // Cure II
        [120]   = [Heal(Target, 500f), Random(0.15f, Status(155, 15f))],   // Cure (+ Freecure, 15%)
        [3570]  = [Heal(Target, 700f)],       // Tetragrammaton
        [3571]  = [Heal(Party(30f), 400f)],   // Assize
        [3569]  = [Area(1911, 24f, 1912, 15f, circle: GroundCircles.Asylum)],          // Asylum
        [7430]  = [Status(1217, 12f, unchecked((ushort)-100))],   // Thin Air
        [7432]  = [TargetStatus(1218, 15f)],             // Divine Benison
        [7433]  = [TargetStatus(1219, 10f, unchecked((ushort)-10))],   // Plenary Indulgence → Confession
        [25861] = [TargetStatus(2708, 8f)],              // Aquaveil
        [25862] = [PlacedHealers.Bell()], [28509] = [PlacedHealers.EndBell()],   // Liturgy of the Bell, and its second press

        // DNC — Feathers only (50% procs); Esprit is buff-gated, not modelled
        // Esprit +5 per own damage GCD, +10 for the procs (the party's contribution not modelled), +50 from Tillana.
        [15991] = [Random(0.5f, Gauge(DncFeathers, 1)), Gauge(DncEsprit, 10)],   // Reverse Cascade
        [15992] = [Random(0.5f, Gauge(DncFeathers, 1)), Gauge(DncEsprit, 10)],   // Fountainfall
        [15995] = [Random(0.5f, Gauge(DncFeathers, 1)), Gauge(DncEsprit, 10)],   // Rising Windmill
        [15996] = [Random(0.5f, Gauge(DncFeathers, 1)), Gauge(DncEsprit, 10)],   // Bloodshower
        [25790] = [Gauge(DncEsprit, 50)],   // Tillana → +50 Esprit
        [15989] = [Random(0.5f, Status(2693, 30f)), Gauge(DncEsprit, 5)], [15993] = [Random(0.5f, Status(2693, 30f)), Gauge(DncEsprit, 5)],   // Cascade/Windmill → Silken Symmetry (50%)
        [15990] = [Combo(Random(0.5f, Status(2694, 30f))), Gauge(DncEsprit, 5)], [15994] = [Combo(Random(0.5f, Status(2694, 30f))), Gauge(DncEsprit, 5)],   // Fountain/Bladeshower → Silken Flow (50%, combo bonus)
        [16007] = [Random(0.5f, Status(1820, 30f))], [16008] = [Random(0.5f, Status(1820, 30f))],   // Fan Dance I/II → Threefold Fan Dance (50%)
        [16011] = [Status(1825, 20f), Give(Partner, 1825, 20f), Status(2700, 20f)],   // Devilment + Flourishing Starfall
        [16013] = [Status(3017, 30f), Status(3018, 30f), Status(1820, 30f), Status(2699, 30f), Status(3868, 30f)], // Flourish (5 procs)
        [15997] = [Status(1818, 15f)], [15998] = [Status(1819, 15f)],   // Standard/Technical Step
        [16003] = StandardFinish, [16191] = StandardFinish, [16192] = StandardFinish,   // Standard Finish (and by steps danced)
        [16004] = TechnicalFinish, [16193] = TechnicalFinish, [16194] = TechnicalFinish, [16195] = TechnicalFinish, [16196] = TechnicalFinish,
        [16006] = [Take(Party(float.MaxValue), 1824), Status(1823, 0f), TargetStatus(1824, 0f)],   // Closed Position + Dance Partner
        [18073] = [Take(Party(float.MaxValue), 1824), Take(Self, 1823)],   // Ending
        [16012] = [TargetStatus(1826, 15f)],                            // Shield Samba
        [16014] = [Status(HeldActionHandler.Improvisation, 15f, 7001), Drawn(GroundCircles.Improvisation, HeldActionHandler.Improvisation, 8f)], // Improvisation; ticks and ends in HeldActionHandler
        [25789] = [ImprovisedFinish()],
        [36984] = StandardFinish,                                       // Finishing Move → Standard Finish + Last Dance Ready

        // PLD
        [20]    = [Status(76, 20f), Status(3847, 30f)],      // Fight or Flight → dmg buff + Goring Blade Ready
        [3539]  = [Combo(Status(1902, 30f), Status(2673, 30f))],    // Royal Authority → Atonement Ready + Divine Might (combo bonus)
        [16457] = [Combo(Status(2673, 30f))],                       // Prominence → Divine Might (combo bonus)
        [7383]  = [Status(1368, 30f, 4), Status(3019, 30f)], // Requiescat (4 stk) + Confiteor Ready
        [36921] = [Status(1368, 30f, 4), Status(3019, 30f)], // Imperator (Lv100 upgrade)
        [16460] = [Status(3827, 30f)],                       // Atonement → Supplication Ready
        [36918] = [Status(3828, 30f)],                       // Supplication → Sepulchre Ready
        // Confiteor route: step drives the Confiteor→Blade of Faith→Truth→Valor button swap.
        [16459] = [Gauge(PldConfiteorStep, 1)],              // Confiteor → step 1 (Blade of Faith)
        [25748] = [Gauge(PldConfiteorStep, 1)],              // Blade of Faith → step 2 (Blade of Truth)
        [25749] = [Gauge(PldConfiteorStep, 1)],              // Blade of Truth → step 3 (Blade of Valor)
        [25750] = [Status(3831, 30f), Gauge(PldConfiteorStep, -3)], // Blade of Valor → Blade of Honor Ready (+ ends route)
        // mitigation:
        [30]    = [Status(82, 10f)],                         // Hallowed Ground
        [17]    = [Status(3829, 15f), Status(3830, 15f)], [36920] = [Status(3829, 15f), Status(3830, 15f)],   // Sentinel / Guardian → Guardian + Guardian's Will
        [22]    = [Status(77, 10f)],                         // Bulwark
        [3540]  = [TargetStatus(1362, 30f)],                 // Divine Veil
        [7382]  = [Intervention()],                         // Intervention (+ Knight's Resolve + Knight's Benediction)
        [PassageOfArms] = [new LateStatusEffect(PassageOfArmsStatus, 18f, PassageOfArmsDelay, 0x1444)],   // param = the wings; ends and covers the party in HeldActionHandler
        [27]    = [Status(80, 12f), TargetStatus(81, 12f)],  // Cover, see Cover.cs
        [3542]  = [Status(2674, 8f), Status(2675, 4f), Status(2676, 12f)],   // Sheltron → Holy Sheltron + Knight's Resolve + Knight's Benediction
        [25746] = [Status(2674, 8f), Status(2675, 4f), Status(2676, 12f)],   // Holy Sheltron

        // MNK
        [7395]  = [Status(1181, 20f), Unlocks(36950, Status(3843, 20f))],   // Riddle of Fire + Fire's Rumination
        [25766] = [Status(2687, 15f), Unlocks(36949, Status(3842, 15f))],   // Riddle of Wind + Wind's Rumination
        [7396]  = [TargetStatus(1185, 20f), TargetStatus(1182, 20f)],   // Brotherhood + Meditative Brotherhood
        [69]    = [Status(110, 20f, 3)],                    // Perfect Balance (3 stk)
        [4262]  = [Status(2513, 30f)],                      // Form Shift → Formless Fist
        [36950] = [Status(2513, 30f)],                      // Fire's Reply → Formless Fist
        [25764] = [Status(2513, 30f)],                      // Masterful Blitz → Formless Fist
        [25765] = [Status(2513, 30f)], [25768] = [Status(2513, 30f)], [25769] = [Status(2513, 30f)], [36948] = [Status(2513, 30f)], // resolved blitz finishers → Formless Fist
        [3545]  = [Status(2513, 30f)], [25882] = [Status(2513, 30f)], [3543] = [Status(2513, 30f)], // their lower-level forms (Elixir Field, Flint Strike, Tornado Kick)
        [7394]  = [Give(Self, 1179, 10f, then: EarthsResolve), Status(3841, 30f)],   // Riddle of Earth (+ Earth's Rumination)
        [65]    = [TargetStatus(102, 15f)],   // Mantra
        [36940] = [Gauge(MnkChakra, 1)], [36941] = [Gauge(MnkChakra, 1)], [36942] = [Gauge(MnkChakra, 1)], [36943] = [Gauge(MnkChakra, 1)], // Meditation opens 1 Chakra
        [56] = [Status(107, 30f)], [66] = [Status(107, 30f)], [36947] = [Status(107, 30f)], [70] = [Status(107, 30f)],       // Opo-opo Form
        [53] = [Status(108, 30f)], [74] = [Status(108, 30f)], [36945] = [Status(108, 30f)], [62] = [Status(108, 30f)], [25767] = [Status(108, 30f)], // Raptor Form
        [54] = [Status(109, 30f)], [61] = [Status(109, 30f)], [36946] = [Status(109, 30f)], [16473] = [Status(109, 30f)],    // Coeurl Form

        // BRD
        [16495] = [Random(0.35f, Status(3861, 30f))],     // Burst Shot → Hawk's Eye (35%)
        // Every other job's damage over time, as the boss shows it; the damage itself is in ActionDamage.
        [23]    = [EnemyStatus(248, 15f)],    // Circle of Scorn
        [16153] = [EnemyStatus(1837, 30f)], [16159] = [EnemyStatus(1838, 15f)],   // Sonic Break, Bow Shock
        [16532] = [EnemyStatus(1871, 30f)],   // Dia
        [16540] = [EnemyStatus(1895, 30f)], [37012] = [EnemyStatus(3883, 15f)],   // Biolysis, Baneful Impaction
        [16554] = [EnemyStatus(1881, 30f)],   // Combust III
        [88]    = [EnemyStatus(118, 24f)], [25772] = [EnemyStatus(2719, 24f)],    // Chaos Thrust, Chaotic Spring
        [16499] = [EnemyStatus(1866, 15f)],   // Bioblaster
        // One Thunder at a time, and one Eukrasian spell (below): the newer takes the older's place.
        [153]   = [EnemyStatus(163, 27f, replaces: 1210)], [7420] = [EnemyStatus(1210, 21f, replaces: 163)],       // Thunder III / IV
        [36986] = [EnemyStatus(3871, 30f, replaces: 3872)], [36987] = [EnemyStatus(3872, 24f, replaces: 3871)],   // High Thunder / II
        [3560]  = [EnemyStatus(1200, 45f, onlyRefreshes: true), EnemyStatus(1201, 45f, onlyRefreshes: true), Random(0.35f, Status(3861, 30f))],     // Iron Jaws → Hawk's Eye (35%)
        [7406]  = [EnemyStatus(1200, 45f), Random(0.35f, Status(3861, 30f))],   // Caustic Bite (+ Hawk's Eye 35%)
        [7407]  = [EnemyStatus(1201, 45f), Random(0.35f, Status(3861, 30f))],   // Stormbite (+ Hawk's Eye 35%)
        [100]   = [EnemyStatus(124, 45f)], [113] = [EnemyStatus(129, 45f)],      // Venomous Bite / Windbite
        [25783] = [Random(0.35f, Status(3861, 30f))],                            // Ladonsbite → Hawk's Eye (35%)
        [107]   = [Status(128, 10f), Status(3862, 30f)], // Barrage → Barrage + Resonant Arrow Ready
        [25785] = [Status(2722, 20f), TargetStatus(2964, 20f), Status(3863, 30f)], // Radiant Finale → Radiant Finale + Radiant Encore Ready
        [101]   = [Status(125, 20f)],                     // Raging Strikes
        [118]   = [TargetStatus(141, 20f)],               // Battle Voice
        [7405]  = [TargetStatus(1934, 15f)],              // Troubadour
        [7408]  = [TargetStatus(1202, 15f)],              // Nature's Minne
        [114]   = [Status(2217, 45f)],                    // Mage's Ballad
        [116]   = [Status(2218, 45f)],                    // Army's Paeon
        [3559]  = [Status(2216, 45f)],                    // the Wanderer's Minuet

        // BLM
        [141]  = [Random(0.4f, Status(165, 0f)), NewAspect()],   // Fire → Firestarter (40%)
        [147] = [NewAspect()], [25794] = [NewAspect()], [152] = [NewAspect()],   // Fire II / High Fire II / Fire III
        [142] = [NewAspect()], [25793] = [NewAspect()], [25795] = [NewAspect()], [154] = [NewAspect()],   // Blizzard / Blizzard II / High Blizzard II / Blizzard III
        [149]  = [NewAspect()],   // Transpose
        [158]  = [Status(3870, 0f)],  // Manafont → Thunderhead
        [3573] = [Area(737, 20f, 738, 3f, selfOnly: true, endsTogether: true, circle: GroundCircles.LeyLines)],   // Ley Lines → Circle of Power inside
        [36988] = [Area(737, 0f, 738, 3f, selfOnly: true, endsTogether: true, circle: GroundCircles.LeyLines)],   // Retrace moves them
        [157]  = [Status(168, 20f)],   // Manaward

        // SMN
        [25801] = [TargetStatus(2703, 20f), Status(3873, 30f)],  // Searing Light + Ruby's Glimmer
        [36992] = [Status(3874, 30f)],                     // Summon Solar Bahamut → Refulgent Lux
        [16508] = [Status(2701, 60f)],                     // Energy Drain → Further Ruin
        [16510] = [Status(2701, 60f)],                     // Energy Siphon → Further Ruin
        [25838] = [Status(2724, 0f)],                      // Summon Ifrit II → Ifrit's Favor
        [25840] = [Status(2725, 0f)],                      // Summon Garuda II → Garuda's Favor
        [25824] = [Status(2853, 0f)],                      // Topaz Rite → Titan's Favor
        [25833] = [Status(2853, 0f)],                      // Topaz Catastrophe → Titan's Favor
        [25837] = [DrawnUnderTarget(GroundCircles.Slipstream, 15f, 5f)],   // Slipstream
        [25835] = [Status(4403, 0f)],                      // Crimson Cyclone → Crimson Strike Ready
        [25831] = [Status(3229, 15f), Give(Party(15f), 1868, 21f)],   // Summon Phoenix → Firebird Trance + Everlasting Flight
        [25830] = [Give(Target, 2704, 30f, 75, ThenUndyingFlame)],   // Rekindle, then Undying Flame
        [25799] = [Status(2702, 30f)],                     // Radiant Aegis
        [7427]  = [Status(3228, 15f)],                     // Summon Bahamut → Dreadwyrm Trance
        [3581]  = [Status(3228, 15f)],                     // Dreadwyrm Trance

        // AST
        [16552] = [TargetStatus(1878, 20f), Status(3893, 30f)],  // Divination + Divining
        [3606]  = [Status(841, 15f, unchecked((ushort)-25))],   // Lightspeed (param = tenths of a second off a cast)
        [16559] = [Status(1892, 20f), Status(3895, 30f)],   // Neutral Sect + Suntouched (enables Sun Sign)
        [37031] = [TargetStatus(3896, 15f)],   // Sun Sign
        [25874] = [TargetStatus(2718, 15f)], [25875] = [Macrocosmos.Release()],   // Macrocosmos (enables Microcosmos)
        [3594]  = [Heal(Target, 400f), Random(0.15f, Status(815, 15f))],   // Benefic (+ Enhanced Benefic II, 15%)
        [3610]  = [Heal(Target, 700f)],   // Benefic II
        [3600]  = [HoroscopeHelios, Heal(Party(30f), 400f)],   // Helios
        [3601]  = [HoroscopeHelios, TargetStatus(836, 15f), Hot(Party(30f)), While(1892, spend: false, [TargetStatus(1921, 30f)])],   // Aspected Helios
        [37030] = [HoroscopeHelios, TargetStatus(3894, 15f), Hot(Party(30f)), While(1892, spend: false, [TargetStatus(1921, 30f)])],   // Helios Conjunction
        [3614]  = [Heal(Target, 700f)],   // Essential Dignity
        [7439]  = [PlacedHealers.EarthlyStar()],   // Earthly Star → Earthly, then Giant Dominance (enable Stellar Detonation)
        [8324]  = [PlacedHealers.Detonate()],   // Stellar Detonation
        [3595]  = [Heal(Target, 250f), TargetStatus(835, 15f), Hot(Target), While(1892, spend: false, [Give(Target, 1921, 30f, new Mitigation(HealerPotency: 625f))])],   // Aspected Benefic (+ Neutral Sect's barrier)
        [16557] = [TargetStatus(1890, 10f)], [16558] = [Heal(Holding(Party(30f), 1890), 200f), Heal(Holding(Party(30f), 1891), 400f), Take(Target, 1890, 1891)],   // Horoscope, and reading it
        [3612]  = [Status(845, 20f), TargetStatus(846, 20f)],   // Synastry
        [3613]  = [Status(HeldActionHandler.CollectiveUnconscious, 18f, 3898), Drawn(GroundCircles.CollectiveUnconscious, HeldActionHandler.CollectiveUnconscious, 8f), TargetStatus(849, 10f), Hot(Party(10f))],   // Collective Unconscious; its circle is HeldActionHandler's
        [16553] = [TargetStatus(1879, 15f), Heal(Party(30f), 200f), Hot(Party(30f))],   // Celestial Opposition
        [16556] = [TargetStatus(1889, 30f)],   // Celestial Intersection
        [25873] = [TargetStatus(2717, 8f)],    // Exaltation
        [37023] = [TargetStatus(3887, 15f)], [37026] = [TargetStatus(3889, 15f)],   // The Balance / The Spear
        [37024] = [TargetStatus(3888, 15f)], [37027] = [TargetStatus(3890, 15f)],   // The Arrow / The Bole
        [37025] = [TargetStatus(3892, 30f)], [37028] = [TargetStatus(3891, 15f)],   // The Spire / The Ewer

        // PCT
        [34650] = [Status(3675, 30f), Hyperphantasia()], [34656] = [Status(3675, 30f), Hyperphantasia()], [34653] = [Status(3675, 30f), Hyperphantasia()], [34659] = [Status(3675, 30f), Hyperphantasia()], // → Aetherhues
        [34651] = [Status(3676, 30f), Hyperphantasia()], [34657] = [Status(3676, 30f), Hyperphantasia()], [34654] = [Status(3676, 30f), Hyperphantasia()], [34660] = [Status(3676, 30f), Hyperphantasia()], // → Aetherhues II
        [34652] = [Gauge(PctPalette, 25), Gauge(PctPaint, 1), Hyperphantasia()], [34658] = [Gauge(PctPalette, 25), Gauge(PctPaint, 1), Hyperphantasia()], // Water in Blue (I/II): +25 palette, +1 paint
        [34655] = [Gauge(PctPaint, 1), Hyperphantasia()], [34661] = [Gauge(PctPaint, 1), Hyperphantasia()], [34688] = [Gauge(PctPaint, 1)], // Thunder in Magenta (I/II) + Rainbow Drip: +1 paint
        [34662] = [Gauge(PctPaint, -1), Hyperphantasia()], [34663] = [Gauge(PctPaint, -1), Hyperphantasia()],   // Holy in White / Comet in Black: spend 1 paint
        [34683] = [Status(3674, 0f, 3), Status(3691, 0f)],  // Subtractive Palette (3 stk) + Monochrome Tones
        [34674] = [Status(3680, 30f, 3)],                   // Striking Muse → Hammer Time (3 stk)
        [34675] = [Give(Party(30f), 3685, 20f), Status(3690, 30f), Area(3688, 30f, 3689, StarryMuseRadius, selfOnly: true, param: 5, circle: GroundCircles.StarryMuse), Unlocks(34681, Status(3681, 20f))], // Starry Muse suite
        [34671] = [Status(4103, 0f)],                       // Winged Muse → Moogle Portrait
        [34673] = [Status(4104, 0f)],                       // Fanged Muse → Madeen Portrait
        [34685] = [Give(Self, 3686, 10f, then: HastensTempera)],   // Tempera Coat (enables Tempera Grassa)
        [34686] = [Give(Target, 3687, 10f, then: HastensTempera)],   // Tempera Grassa
        [34684] = [Status(3684, 5f, 30)],                   // Smudge (param = speed)
        [34681] = [Hyperphantasia()],                       // Star Prism

        // SGE
        [24290] = [Status(2606, 0f), Gauge(SgeEukrasia, 1)], // Eukrasia (toggle, no-expiry)
        [24291] = [Give(Target, 2607, 30f, then: Stings), Gauge(SgeEukrasia, -1)],               // Eukrasian Diagnosis
        [24292] = [Give(Target, 2609, 30f, then: Stings), Gauge(SgeEukrasia, -1)],               // Eukrasian Prognosis
        [24293] = [Gauge(SgeEukrasia, -1)],               // Eukrasian Dosis
        [24308] = [Gauge(SgeEukrasia, -1), EnemyStatus(2615, 30f)],               // Eukrasian Dosis II
        [24314] = [Gauge(SgeEukrasia, -1), EnemyStatus(2616, 30f, replaces: 3897)],               // Eukrasian Dosis III
        [37032] = [Gauge(SgeEukrasia, -1), EnemyStatus(3897, 30f, replaces: 2616)],               // Eukrasian Dyskrasia
        [37034] = [Give(Target, 2609, 30f, then: Stings), Gauge(SgeEukrasia, -1)],               // Eukrasian Prognosis II
        [24284] = [Heal(Target, 450f)],                   // Diagnosis
        [24286] = [Heal(Party(30f), 300f)],               // Prognosis
        [24296] = [Gauge(SgeAddersgall, -1), Heal(Target, 600f)],             // Druochole
        [24299] = [Gauge(SgeAddersgall, -1), Heal(Party(30f), 400f)],         // Ixochole
        [24301] = [Take(Target, 2607, 2608, 2609), Heal(Target, 450f)],       // Pepsis turns the barrier into healing
        [24303] = [TargetStatus(2619, 15f), Heal(Target, 700f)],              // Taurochole
        [37035] = [Status(3898, 20f), TargetStatus(3899, 20f)], // Philosophia + Eudaimonia
        [24285] = [Kardia()],                             // Kardia + Kardion
        [24288] = [TargetStatus(2617, 15f), Hot(Party(30f))], [24302] = [TargetStatus(2620, 15f), TargetStatus(2621, 15f), Hot(Party(30f))],   // Physis / Physis II (+ Autophysis)
        [24294] = [Status(2610, 15f, 4)],                 // Soteria (4 stk)
        [24298] = [TargetStatus(2618, 15f), TargetStatus(2938, 15f), Hot(Party(30f))],   // Kerachole + Kerakeia
        [24300] = [Status(2611, 30f)],                    // Zoe
        [24305] = [Renewing(Target, 2612, 2642)],         // Haima + Haimatinon (5 stk)
        [24310] = [TargetStatus(3003, 20f), TargetStatus(3365, 30f)],   // Holos + Holosakos
        [24311] = [Renewing(Target, 2613, 2643)],         // Panhaima + Panhaimasinon (5 stk)
        [24317] = [TargetStatus(2622, 10f)],              // Krasis
        [24309] = [Gauge(SgeAddersgall, 1)],              // Rhizomata → +1 Addersgall (passive fill in TimedGauges)
    };

    // What one landed auto-attack swing does, per job.
    private static readonly Dictionary<JobId, IActionEffect[]> AutoAttacks = new()
    {
        [JobId.Paladin] = [Gauge(PldOath, 5)],   // Oath Mastery
    };

    // The resources the player holds when a scenario starts. Phases start mid-fight, so the
    // server-built resources a player would walk in with are seeded here.
    private static readonly Dictionary<JobId, IActionEffect[]> StartingResources = new()
    {
        [JobId.Paladin] = [SetGauge(PldOath, 100)],
    };

    // The combo weaponskills; Enpi, Iaijutsu and Ogi Namikiri leave Meikyo Shisui alone.
    private static readonly IActionPredicate[] MeikyoWeaponskills =
        [.. new uint[] { 7477, 36963, 7478, 7479, 7480, 7481, 7482, 7483, 25780, 7484, 7485 }.Select(ActionId)];

    private static readonly uint[] KardiaSpells =
        [24283, 24306, 24312, 24293, 24308, 24314, 24289, 24307, 24313, 24297, 24315, 37032, 24304, 24316, 24318];

    // status → predicates that clear it. OR-semantics: any match removes the status. The
    // dispatcher runs this BEFORE the action's effects, so a line action re-grants after
    // its own weaponskill clear.
    private static readonly Dictionary<ushort, IActionPredicate[]> StatusClearedOnAction = new()
    {
        [1842] = [ActionId(16156), AnyWeaponskill()],   // Ready to Rip:   Jugular Rip   or any WS
        [1843] = [ActionId(16157), AnyWeaponskill()],   // Ready to Tear:  Abdomen Tear  or any WS
        [1844] = [ActionId(16158), AnyWeaponskill()],   // Ready to Gouge: Eye Gouge     or any WS
        [2686] = [ActionId(25759), AnyWeaponskill()],   // Ready to Blast: Hypervelocity or any WS
        [3839] = [ActionId(36936), AnyWeaponskill()],   // Ready to Raze:  Fated Brand   or any WS
        [3840] = [ActionId(36937)],                     // Ready to Reign: Reign of Beasts
        [3886] = [ActionId(16153)],                     // Ready to Break: Sonic Break
        // PLD
        [3847] = [ActionId(3538)], [1902] = [ActionId(16460)], [2673] = [ActionId(HolySpirit), ActionId(HolyCircle)],
        [3827] = [ActionId(36918)], [3828] = [ActionId(36919)], [3019] = [ActionId(16459)], [3831] = [ActionId(36922)],
        // WAR
        [1177] = [ActionId(3549), ActionId(3550)], [1897] = [ActionId(16465), ActionId(16463)],
        [2624] = [ActionId(25753)], [3834] = [ActionId(36925)],
        [3901] = [ActionId(36924)],
        // DRK
        [3836] = [ActionId(36928), ActionId(36929), ActionId(36930), ActionId(36931)], [742] = [AnyGcd()],
        [3837] = [ActionId(36932)],
        // DRG
        [116] = [AnyWeaponskill()], [1863] = [ActionId(16479), ActionId(25770)], [1243] = [ActionId(7399)],
        [1870] = [ActionId(90)], [3845] = [ActionId(36953)], [3844] = [ActionId(7400)], [3846] = [ActionId(36956)],
        // MNK
        [2513] = [AnyWeaponskill()], [3843] = [ActionId(36950)], [3842] = [ActionId(36949)], [3841] = [ActionId(36944)],
        [107] = [AnyWeaponskill()], [108] = [AnyWeaponskill()], [109] = [AnyWeaponskill()], // one form at a time: the weaponskill re-grants its own
        // NIN
        [3851] = [ActionId(36961)], [2690] = [ActionId(25777), ActionId(25778)], [2689] = [ActionId(7402), ActionId(36960)],
        [2723] = [ActionId(25774)], [3850] = [ActionId(36959), ActionId(36960)], [3848] = [ActionId(36958), ActionId(2258), ActionId(16489)],
        // SAM
        [1236] = [ActionId(7486)], [2959] = [ActionId(25781)], [3855] = [ActionId(36964)], [3856] = [ActionId(36966), ActionId(36965)],
        [1233] = MeikyoWeaponskills,
        [3852] = [ActionId(16485)], [4216] = [ActionId(16486)], [4217] = [ActionId(36967)], [4218] = [ActionId(36968)],
        // RPR
        [2587] = [ActionId(24382), ActionId(24383), ActionId(24384)], [2588] = [ActionId(24382), ActionId(36970)],
        [2589] = [ActionId(24383), ActionId(36971)], [2590] = [ActionId(24395)], [2591] = [ActionId(24396)],
        [2593] = [ActionId(24398)], [3857] = [ActionId(36969)], [3858] = [ActionId(36970), ActionId(36971), ActionId(36972)],
        [2594] = [ActionId(24388)], [2845] = [ActionId(24386)], [2595] = [ActionId(24403)], [3905] = [ActionId(24394)],
        [3859] = [ActionId(24398)], [3860] = [ActionId(36973)],
        // RDM
        [1234] = [ActionId(7510)], [1235] = [ActionId(7511)], [1238] = [ActionId(16526)],   // Verthunder III / Veraero III take it in their own rows
        [3877] = [ActionId(37006)], [3876] = [ActionId(37005)], [3878] = [ActionId(37007)],
        // MCH
        [851] = [AnyWeaponskill(but: 36982)], [2688] = [ActionId(36978), ActionId(16497)],
        [3864] = [ActionId(17209)], [3866] = [ActionId(36982)], [3865] = [ActionId(36981)], [1946] = [ActionId(16766)], // Wildfire consumed by Detonator
        // BRD
        [3861] = [ActionId(7409), ActionId(16494), ActionId(36974)], [128] = [ActionId(7409), ActionId(16494), ActionId(36974)],
        [3862] = [ActionId(36976)], [2692] = [ActionId(25784)], [3863] = [ActionId(36977)],
        // One song at a time: starting another ends the one playing.
        [2216] = [ActionId(114), ActionId(116)], [2217] = [ActionId(3559), ActionId(116)], [2218] = [ActionId(3559), ActionId(114)],
        // BLM
        [165] = [ActionId(152)], [3870] = [ActionId(36986), ActionId(36987), ActionId(153), ActionId(7420), ActionId(144), ActionId(7447)],
        // SMN
        [2701] = [ActionId(7426)], [3873] = [ActionId(36991)], [3874] = [ActionId(36997)],
        [2724] = [ActionId(25835)], [2725] = [ActionId(25837)], [2853] = [ActionId(25836)], [4403] = [ActionId(25885)],
        // AST
        [3893] = [ActionId(37029)],
        [3895] = [ActionId(37031)], [2718] = [ActionId(25875)], [815] = [ActionId(3610)], [1224] = [ActionId(8324)], [1248] = [ActionId(8324)], // Sun Sign / Microcosmos / Benefic II / Stellar Detonation consumers
        // DNC
        [2693] = [ActionId(15991), ActionId(15995)], [2694] = [ActionId(15992), ActionId(15996)],
        [3017] = [ActionId(15991), ActionId(15995)], [3018] = [ActionId(15992), ActionId(15996)],
        [1820] = [ActionId(16009)], [2699] = [ActionId(25791)], [2700] = [ActionId(25792)], [2698] = [ActionId(25790)],
        [3867] = [ActionId(36983)], [3868] = [ActionId(36984)], [3869] = [ActionId(36985)],
        [1818] = [ActionId(16003), ActionId(16191), ActionId(16192)],
        [1819] = [ActionId(16004), ActionId(16193), ActionId(16194), ActionId(16195), ActionId(16196)],
        // WHM / SCH / SGE
        [3879] = [ActionId(37009)],
        [3881] = [ActionId(37011)],   // Divine Grace: consumed by Divine Caress
        [155]  = [ActionId(135)],     // Freecure: consumed by Cure II

        [3882] = [ActionId(37012)], [1896] = [ActionId(3583), ActionId(7434)],   // Indomitability, Excogitation: the table takes Recitation here; Adloquium/Succor/Concitation in their own rows (SupportEffects), Manifestation/Accession are not under it
        [2606] = [ActionId(24291), ActionId(24292), ActionId(24293), ActionId(24308), ActionId(24314), ActionId(37032), ActionId(37034)],
        // Soteria: a stack with each Kardia heal; Zoe: the next healing spell; Thin Air: the next that costs MP
        [2610] = [.. KardiaSpells.Select(ActionId)], [2611] = [.. new uint[] { 24284, 24286, 24291, 24292, 37034, 24318 }.Select(ActionId)],
        [1217] = [new CostingSpellPredicate(but: [16531, 16534, 16535])],
        // VPR
        [3772] = [ActionId(34607), ActionId(34615)], [3672] = [ActionId(34606), ActionId(34614)],
        [3645] = [ActionId(34610)], [3646] = [ActionId(34611)], [3647] = [ActionId(34612)], [3648] = [ActionId(34613)],
        [3649] = [ActionId(34618)], [3650] = [ActionId(34619)],
        // The other branch or a fresh Vicewinder / Vicepit ends a coil's or den's venom; the follow-ups
        // that spend them (and the Poised buffs) are ViperStateHandler's, as they depend on press order.
        [3657] = [ActionId(34622), ActionId(34620)], [3658] = [ActionId(34621), ActionId(34620)],
        [3659] = [ActionId(34625), ActionId(34623)], [3660] = [ActionId(34624), ActionId(34623)],
        [3670] = [ActionId(34631)], [3671] = [ActionId(34626)],
        // PCT
        [3675] = [ActionId(34651), ActionId(34657), ActionId(34654), ActionId(34660)],
        [3676] = [ActionId(34652), ActionId(34658), ActionId(34655), ActionId(34661)],
        [3674] = [ActionId(34653), ActionId(34659), ActionId(34654), ActionId(34660), ActionId(34655), ActionId(34661)],
        [3691] = [ActionId(34663)], [3690] = [ActionId(34683)], [3680] = [ActionId(34678), ActionId(34679), ActionId(34680)],
        [3681] = [ActionId(34681)], [3679] = [ActionId(34688)], [4103] = [ActionId(34676)], [4104] = [ActionId(34677)], [3686] = [ActionId(34686)],
        // stack-decrement / any-GCD consumers (rely on the AddStatus(-1) consume above):
        [1368] = [ActionId(7384), ActionId(16458), ActionId(16459), ActionId(25748), ActionId(25749), ActionId(25750)], // Requiescat: empowered casts / Blades
        [1954] = [AnyWeaponskill()],   // Bunshin: one stack per weaponskill
        [3875] = [ActionId(7527), ActionId(7528), ActionId(7529), ActionId(45960), ActionId(45961), ActionId(45962), ActionId(7530), ActionId(37002), ActionId(37003)],  // Magicked Swordplay: enchanted melee
        [110]  = [AnyWeaponskill()],   // Perfect Balance: one stack per weaponskill
    };

    private const uint HolySpirit = 7384, HolyCircle = 16458;
    private const ushort DivineMight = 2673, Requiescat = 1368, MeikyoShisui = 1233;

    // What losing a stack of a status to an action gives in turn.
    private static readonly Dictionary<ushort, IActionEffect[]> WhenSpent = new()
    {
        [742]  = [Gauge(DrkBlood, 10)],   // Blood Weapon
        [1954] = [Gauge(NinNinki, 5)],    // Bunshin: the shadow strikes along
        [1177] = [Unlocks(36924, BuildUp(3833, 30f, 3, into: 3901, 30f))],   // Inner Release → Burgeoning Fury → Wrathful
    };

    static JobActions()
    {
        foreach (var (action, release, status) in TankStances.All)
        {
            Actions[action] = [new StanceEffect(status)];
            Actions[release] = [new StanceEffect(status, release: true)];
        }
    }

    // A Ready status whose every action is learned above the duty's level. Granted anyway, it can turn a button into one the
    // player can't press.
    public static bool IsAboveDutyLevel(ushort statusId)
        => Plugin.Game?.World.DutyLevel is { } level
           && StatusClearedOnAction.TryGetValue(statusId, out var spentBy) && spentBy.Length > 0
           && spentBy.All(p => p is ActionIdPredicate { Id: var id } && Natives.Data.Action(id)?.ClassJobLevel > level);

    // What an action does below the level its trait upgrades it at. UNVERIFIED which of its two statuses Sheltron gives.
    private static readonly Dictionary<uint, (byte UpgradedAt, IActionEffect[] Effects)> BeforeUpgrade = new()
    {
        [17] = (92, [Status(74, 15f)]),   // Sentinel
        [3542] = (82, [Status(728, 6f)]),   // Sheltron
        [44] = (92, [Status(89, 15f)]),   // Vengeance
        [3551] = (82, [Status(735, 6f)]),   // Raw Intuition
        [16464] = (82, [TargetStatus(1858, 6f)]),   // Nascent Flash
        [3636] = (92, [Status(747, 15f)]),   // Shadow Wall
        [16148] = (92, [Status(1834, 15f)]),   // Nebula
        [16161] = (82, [TargetStatus(1840, 7f)]),   // Heart of Stone
        [24393] = (96, [Status(2587, 30f, 2)]),   // Gluttony: Soul Reaver
        [34675] = (82, [Give(Party(30f), 3685, 20f), Status(3690, 30f)]),   // Starry Muse: no landscape
    };

    private static bool TryGetEffects(uint actionId, out IActionEffect[] effects)
    {
        effects = [];
        if (!Actions.TryGetValue(actionId, out var upgraded)) return false;
        effects = BeforeUpgrade.TryGetValue(actionId, out var older) && Plugin.Game?.World.DutyLevel < older.UpgradedAt ? older.Effects : upgraded;
        return true;
    }

    public static bool HealsByKardia(uint actionId) => KardiaSpells.Contains(actionId);

    public static bool Knows(uint actionId) => Actions.ContainsKey(actionId);

    // What the action does, whoever used it. With RealHealth on a bot's press resolves even with the
    // player's own module off: the party's real HP only moves if the bots' heals and shields land.
    public static void ApplyEffects(SimCharacter caster, uint actionId, ulong targetId, System.Random rng)
    {
        if (!Natives.UserActions.Enabled && !AlwaysResolved.Contains(actionId) && !(EnemyActions.DamageModel.Active && Plugin.Game?.World.Party.IsBotDriven(caster) == true)) return;
        if (LimitBreakHandler.IsLimitBreak(actionId) && Plugin.Game?.World.Party is { } party)
            LimitBreakHandler.Resolve(party, caster, actionId);
        var ctx = new ActionContext(actionId, targetId, caster, rng, (caster as SimPlayer)?.Link);
        if (TryGetEffects(actionId, out var effects))
            foreach (var effect in effects) effect.Apply(ctx);
        JobHeals.Apply(ctx);
    }

    // Only the cleanse the action makes, for a copy of the world that holds the statuses but
    // didn't see the rest of the press.
    public static void ApplyDispel(SimCharacter caster, uint actionId, ulong targetId)
        => ApplyOnly<DispelEffect>(caster, actionId, targetId);

    // Only the provoke, for the copy of the world whose enemies run the fight.
    public static void ApplyProvoke(SimCharacter caster, uint actionId, ulong targetId)
        => ApplyOnly<ProvokeEffect>(caster, actionId, targetId);

    private static void ApplyOnly<T>(SimCharacter caster, uint actionId, ulong targetId) where T : IActionEffect
    {
        if (!Actions.TryGetValue(actionId, out var effects)) return;
        var ctx = new ActionContext(actionId, targetId, caster, System.Random.Shared);
        foreach (var effect in effects.OfType<T>()) effect.Apply(ctx);
    }

    public static void ApplyAutoAttack(SimCharacter caster, uint actionId, ulong targetId, System.Random rng)
        => ApplyJobEffects(AutoAttacks, caster, actionId, targetId, rng);

    public static void ApplyStartingResources(SimCharacter caster, System.Random rng)
        => ApplyJobEffects(StartingResources, caster, 0, 0, rng);

    private static void ApplyJobEffects(Dictionary<JobId, IActionEffect[]> table, SimCharacter caster, uint actionId, ulong targetId, System.Random rng)
    {
        if (!table.TryGetValue(PlayerJob.Current, out var effects)) return;
        var ctx = new ActionContext(actionId, targetId, caster, rng);
        foreach (var effect in effects) effect.Apply(ctx);
    }

    // Consumes one stack of every status the given action clears: a stacking buff (Requiescat,
    // Meikyo…) loses one, a plain proc ends.
    // Returns the ones there was something of, for ApplySpent.
    public static IReadOnlyList<ushort> ClearStatuses(SimPlayer player, uint actionId)
    {
        // Divine Might goes first, and alone; Freecure pays for Cure II before Thin Air does, so Thin Air stays.
        // Recitation's Adloquium, Succor and Concitation are not here: their effect row is the only thing that
        // takes it, so the status is still up when the critical barrier is decided.
        var sparesRequiescat = actionId is HolySpirit or HolyCircle && player.HasStatus(DivineMight);
        var sparesThinAir = actionId == 135 && player.HasStatus(155);
        var spent = new List<ushort>();
        foreach (var (statusId, predicates) in StatusClearedOnAction)
        {
            if (!player.HasStatus(statusId) || statusId == Requiescat && sparesRequiescat || statusId == 1217 && sparesThinAir || !predicates.Any(p => p.Matches(actionId))) continue;
            player.RemoveStatus(statusId, stacks: 1);
            spent.Add(statusId);
        }
        return spent;
    }

    // Once the action has landed (WhenSpent).
    public static void ApplySpent(SimPlayer player, IReadOnlyList<ushort> spent, uint actionId, ulong targetId, System.Random rng)
    {
        var ctx = new ActionContext(actionId, targetId, player, rng, player.Link);
        foreach (var statusId in spent)
            if (WhenSpent.TryGetValue(statusId, out var effects))
                foreach (var effect in effects) effect.Apply(ctx);
    }

    public static bool SpendsMeikyo(SimPlayer player, uint actionId)
        => player.HasStatus(MeikyoShisui) && MeikyoWeaponskills.Any(p => p.Matches(actionId));

    // (job, Action-sheet PrimaryCostType) → the gauge(s) an action spends; PrimaryCostValue is
    // the amount. Covers every scalar job gauge, so spenders need NO per-action rows. Keyed on
    // job too because cost-type ids are NOT globally unique: 30 (Aetherflow) is shared by SCH and
    // SMN, 62 (Battery/Faerie) by MCH and SCH. Keying on cost-type alone routed one job's spend
    // into the other job's overlapping gauge field (SMN Fester corrupted the summon timer). Only
    // the job that owns each scalar gauge is listed; the other job's same-cost-type spender no-ops.
    // Non-scalar costs (SAM Sen 40, MNK nadi 79, PCT canvas 94, SMN attunement 71 bitfield) and
    // non-gauge costs (MP/GP/CP, status/HP, AST cards) are intentionally absent → left alone.
    private static readonly Dictionary<(JobId Job, uint CostType), ResourceGauge[]> CostGauges = new()
    {
        [(JobId.Warrior, 22u)] = [WarBeast], [(JobId.DarkKnight, 25u)] = [DrkBlood], [(JobId.Ninja, 27u)] = [NinNinki], [(JobId.Monk, 28u)] = [MnkChakra],
        [(JobId.Scholar, 30u)] = [SchAetherflow], [(JobId.Samurai, 39u)] = [SamKenki], [(JobId.RedMage, 43u)] = [RdmWhite, RdmBlack],  // RDM: N of each colour
        [(JobId.Dancer, 53u)] = [DncFeathers], [(JobId.Dancer, 54u)] = [DncEsprit], [(JobId.Gunbreaker, 55u)] = [GnbCartridge],
        [(JobId.WhiteMage, 56u)] = [WhmBloodLily], [(JobId.WhiteMage, 57u)] = [WhmLily], [(JobId.Bard, 59u)] = [BrdSoulVoice],
        [(JobId.Machinist, 61u)] = [MchHeat], [(JobId.Machinist, 62u)] = [MchBattery], [(JobId.Samurai, 63u)] = [SamMeditation],
        [(JobId.Reaper, 64u)] = [RprSoul], [(JobId.Reaper, 65u)] = [RprShroud], [(JobId.Reaper, 66u)] = [RprLemureShroud], [(JobId.Reaper, 67u)] = [RprVoidShroud],
        [(JobId.Sage, 68u)] = [SgeAddersgall], [(JobId.Sage, 69u)] = [SgeAddersting], [(JobId.Dragoon, 75u)] = [DrgFocus],
        [(JobId.Viper, 87u)] = [VprRattlingCoil], [(JobId.Viper, 88u)] = [VprSerpentOffering], [(JobId.Viper, 89u)] = [VprAnguineTribute], [(JobId.Viper, 90u)] = [VprAnguineTribute], [(JobId.Pictomancer, 91u)] = [PctPalette],
        [(JobId.BlackMage, 23u)] = [BlmPolyglot],   // Foul / Xenoglossy spend 1 Polyglot
        [(JobId.Paladin, 41u)] = [PldOath],         // Sheltron / Holy Sheltron / Intervention / Cover
    };

    // Generic spender pass: subtract an action's gauge cost, read straight from the sheet.
    // Actions a status makes free, read before ClearStatuses ends it.
    private static readonly Dictionary<uint, ushort> FreeUnder = new()
    {
        [34626] = 3671,   // Reawaken under Ready to Reawaken
        [3549] = 1177, [3550] = 1177,   // Fell Cleave / Decimate under Inner Release
        [3583] = 1896, [7434] = 1896,   // Indomitability / Excogitation under Recitation
        [24394] = 3905,   // Enshroud under Ideal Host
        [17209] = 3864,   // Hypercharge under Hypercharged
        [34683] = 3690,   // Subtractive Palette under Subtractive Spectrum
        // Enchanted melee under Magicked Swordplay, which spends a stack instead of the mana:
        [7527] = 3875, [7528] = 3875, [7529] = 3875, [45960] = 3875, [45961] = 3875, [45962] = 3875,
        [7530] = 3875, [37002] = 3875, [37003] = 3875,
    };

    public static bool IsFree(SimPlayer player, uint actionId)
        => FreeUnder.TryGetValue(actionId, out var status) && player.HasStatus(status);

    public static void ApplyCost(uint actionId)
    {
        var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        if (!sheet.TryGetRow(actionId, out var row)) return;
        if (!CostGauges.TryGetValue((PlayerJob.Current, (uint)row.PrimaryCostType), out var gauges)) return;
        int amount = row.PrimaryCostValue;
        if (amount <= 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        foreach (var gauge in gauges) gauge.Add(edit.Gauge, -amount);
    }

    private static IActionEffect Gauge(ResourceGauge gauge, int amount) => new GaugeEffect(gauge, amount);
    private static IActionEffect NewAspect() => new NewAspectEffect(Status(3870, 0f));   // → Thunderhead
    private static IActionEffect SetGauge(ResourceGauge gauge, int value) => new SetGaugeEffect(gauge, value);
    private static IActionEffect Status(ushort statusId, float duration, ushort? statusParam = null) => new StatusEffect(statusId, duration, statusParam);
    private static IActionEffect LimitBreakStatus(ushort statusId, float duration) => new LimitBreakStatusEffect(statusId, duration);
    private static IActionEffect TargetStatus(ushort statusId, float duration, ushort? statusParam = null) => new TargetStatusEffect(statusId, duration, statusParam);
    private static IActionEffect EnemyStatus(ushort statusId, float duration, ushort? statusParam = null, ushort replaces = 0, bool onlyRefreshes = false)
        => new EnemyStatusEffect(statusId, duration, statusParam, replaces, onlyRefreshes);
    private static IActionEffect While(ushort statusId, bool spend, IActionEffect[] held, params IActionEffect[] otherwise) => new HoldingEffect(statusId, spend, held, otherwise);
    private static IActionEffect Meikyo(params IActionEffect[] inner) => new MeikyoEffect(inner);
    private static IActionEffect Dispel() => new DispelEffect();
    private static IActionEffect Combo(params IActionEffect[] inner) => new ComboEffect(inner);
    private static IActionEffect Random(float chance, params IActionEffect[] inner) => new RandomEffect(chance, inner);
    private static IActionEffect Unlocks(uint actionId, params IActionEffect[] inner) => new UnlocksEffect(actionId, inner);

    private static IActionPredicate ActionId(uint id) => new ActionIdPredicate(id);
    private static IActionPredicate AnyWeaponskill(uint but = 0) => new AnyWeaponskillPredicate(but);
    private static IActionPredicate AnyGcd() => new AnyGcdPredicate();
}
