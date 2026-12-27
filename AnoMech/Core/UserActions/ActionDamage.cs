using System.Collections.Generic;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What one press does to a boss: critical hits, direct hits and the party's buffs averaged in.
// Buffed: under the job's own damage buff (JobDamage.Buff). Splash: the share each further boss in its area takes.
// Uncomboed: the share left when it doesn't follow ComboFrom. Placed: aimed at no boss, and lands on one all the same.
public readonly record struct ActionHit(
    float Damage, float? Buffed = null, float Splash = 0f, DamageOverTime? Dot = null, uint ComboFrom = 0, float Uncomboed = 1f, bool Placed = false);

public readonly record struct DamageOverTime(float Tick, int Ticks)
{
    public const float Interval = 3f;
}

// Buff: the status that raises the job's own damage, by BuffFactor where an action's Buffed doesn't say.
public sealed record JobDamage(IReadOnlyDictionary<uint, ActionHit> Actions, ushort Buff = 0, float BuffFactor = 1f)
{
    // An action's hit while one of these is up, where that makes it another one.
    public IReadOnlyDictionary<uint, (ushort[] Statuses, ActionHit Hit)> Enhanced { get; init; } = new Dictionary<uint, (ushort[], ActionHit)>();

    // The actions that keep a combo going or break it.
    public IReadOnlySet<uint> ComboActions { get; init; } = new HashSet<uint>();

    public float Amount(ActionHit hit, bool buffed) => !buffed ? hit.Damage : hit.Buffed ?? hit.Damage * BuffFactor;
}

// Only Paladin tells its buffed hits, combos and procs apart; the rest are plain averages of every use.
// The ticks are worked out from their potency.
public static class ActionDamage
{
    public const ushort FightOrFlight = 76, DivineMight = 2673, Requiescat = 1368;

    // A duty synced below the cap has numbers only for the levels measured; a job without any counts as an average player.
    public static JobDamage? Of(uint classJob, byte level = SimWorld.MaxLevel)
        => (level switch { SimWorld.MaxLevel => Jobs, 80 => JobsAt80, _ => null })?.GetValueOrDefault((JobId)classJob);

    // Averages of every use, Fight or Flight's included.
    private static readonly Dictionary<JobId, JobDamage> JobsAt80 = new()
    {
        [JobId.Paladin] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(836),   // Attack
            [9] = new(1687),   // Fast Blade
            [15] = new(3132, ComboFrom: 9, Uncomboed: 0.52f),   // Riot Blade
            [3539] = new(4209, ComboFrom: 15, Uncomboed: 0.43f),   // Royal Authority
            [7381] = new(767, Splash: 1f),   // Total Eclipse, UNVERIFIED: from its potency
            [16457] = new(1303, Splash: 1f, ComboFrom: 7381, Uncomboed: 0.59f),   // Prominence, UNVERIFIED: from its potency
            [16] = new(767),   // Shield Bash, UNVERIFIED: from its potency
            [24] = new(1571),   // Shield Lob
            [23] = new(1575, Splash: 1f, Dot: new(382, 5)),   // Circle of Scorn
            [29] = new(3547),   // Spirits Within
            [3538] = new(10123),   // Goring Blade
            [7383] = new(4837),   // Requiescat
            [7384] = new(6806),   // Holy Spirit
            [16458] = new(4058, Splash: 1f),   // Holy Circle
            [16459] = new(10655, Splash: 0.42f),   // Confiteor
            [16460] = new(4383),   // Atonement
            [36918] = new(4000),   // Supplication
            [36919] = new(4895),   // Sepulchre
            [16461] = new(1852),   // Intervene
        }) { ComboActions = new HashSet<uint> { 9, 15, 3539, 7381, 16457 } },
    };

    private static readonly Dictionary<JobId, JobDamage> Jobs = new()
    {
        // The buffed numbers are more than the buff's 25% above the others: the party's own buffs fall in the same window.
        [JobId.Paladin] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(3672, 5194),   // Attack
            [9] = new(11888),   // Fast Blade
            [15] = new(17758, ComboFrom: 9, Uncomboed: 0.52f),   // Riot Blade
            [3539] = new(25122, 33498, ComboFrom: 15, Uncomboed: 0.43f),   // Royal Authority
            [7381] = new(5420, Splash: 1f),   // Total Eclipse, UNVERIFIED: from its potency
            [16457] = new(9214, Splash: 1f, ComboFrom: 7381, Uncomboed: 0.59f),   // Prominence, UNVERIFIED: from its potency
            [16] = new(5420),   // Shield Bash, UNVERIFIED: from its potency
            [24] = new(4609),   // Shield Lob
            [23] = new(7082, 10969, Splash: 1f, Dot: new(1626, 5)),   // Circle of Scorn
            [3538] = new(41590, 52575),   // Goring Blade
            [7384] = new(22132),   // Holy Spirit
            [16458] = new(10255, Splash: 1f),   // Holy Circle
            [16460] = new(25084, 36761),   // Atonement
            [36918] = new(27354, 38587),   // Supplication
            [36919] = new(30733, 40898),   // Sepulchre
            [16461] = new(8310, 11733),   // Intervene
            [25747] = new(23046, 34505, Splash: 0.41f),   // Expiacion
            [36921] = new(31150, 44469, Splash: 0.42f),   // Imperator
            [16459] = new(54775, 78196, Splash: 0.42f),   // Confiteor
            [25748] = new(42002, 59962, Splash: 0.45f),   // Blade of Faith
            [25749] = new(48911, 69824, Splash: 0.43f),   // Blade of Truth
            [25750] = new(41011, 77732, Splash: 0.47f),   // Blade of Valor
            [36922] = new(44100, 77677, Splash: 0.45f),   // Blade of Honor
        }, FightOrFlight, 1.43f)
        {
            Enhanced = new Dictionary<uint, (ushort[], ActionHit)> { [7384] = ([DivineMight, Requiescat], new(28809, 40002)) },
            ComboActions = new HashSet<uint> { 9, 15, 3539, 7381, 16457 },
        },
        [JobId.Gunbreaker] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(5339),   // Attack
            [16137] = new(16964),   // Keen Edge
            [16139] = new(22218),   // Brutal Shell
            [16141] = new(5391, Splash: 1.00f),   // Demon Slice
            [16143] = new(8632),   // Lightning Shot
            [16145] = new(26534),   // Solid Barrel
            [16146] = new(27881),   // Gnashing Fang
            [16147] = new(33321),   // Savage Claw
            [16149] = new(8604, Splash: 1.00f),   // Demon Slaughter
            [16150] = new(36571),   // Wicked Talon
            [16153] = new(25873, Dot: new(3390, 10)),   // Sonic Break
            [16156] = new(14344),   // Jugular Rip
            [16157] = new(17266),   // Abdomen Tear
            [16158] = new(19777),   // Eye Gouge
            [16159] = new(11023, Splash: 1.00f, Dot: new(3390, 5)),   // Bow Shock
            [16162] = new(22563),   // Burst Strike
            [16163] = new(19882, Splash: 1.00f),   // Fated Circle
            [16165] = new(49385),   // Blasting Zone
            [25759] = new(9688),   // Hypervelocity
            [25760] = new(74816, Splash: 0.93f),   // Double Down
            [36936] = new(7586, Splash: 1.00f),   // Fated Brand
            [36937] = new(60136, Splash: 0.45f),   // Reign of Beasts
            [36938] = new(67987, Splash: 0.41f),   // Noble Blood
            [36939] = new(67212, Splash: 0.42f),   // Lion Heart
        }),
        [JobId.Astrologian] = new(new Dictionary<uint, ActionHit>
        {
            [7439] = new(45246, Placed: true),   // Earthly Star, which goes off on its own
            [7444] = new(46599, Splash: 1.00f),   // Lord of Crowns
            [25871] = new(26151),   // Fall Malefic
            [16554] = new(0, Dot: new(6783, 10)),   // Combust III
            [25872] = new(12509, Splash: 1.00f),   // Gravity II
            [25874] = new(23843, Splash: 0.58f),   // Macrocosmos
            [37029] = new(101981, Splash: 0.52f),   // Oracle
        }),
        [JobId.Scholar] = new(new Dictionary<uint, ActionHit>
        {
            [16540] = new(0, Dot: new(7897, 10)),   // Biolysis
            [167] = new(10194),   // Energy Drain
            [17870] = new(20564),   // Ruin II
            [25865] = new(29730),   // Broil IV
            [25866] = new(13953, Splash: 1.00f),   // Art of War II
        }),
        [JobId.Viper] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(6983),   // Attack
            [34606] = new(22020),   // Steel Fangs
            [34607] = new(21696),   // Reaving Fangs
            [34608] = new(23403),   // Hunter's Sting
            [34609] = new(23575),   // Swiftskin's Sting
            [34610] = new(37470),   // Flanksting Strike
            [34611] = new(38436),   // Flanksbane Fang
            [34612] = new(34538),   // Hindsting Strike
            [34613] = new(36663),   // Hindsbane Fang
            [34620] = new(43661),   // Vicewinder
            [34621] = new(52851),   // Hunter's Coil
            [34622] = new(54988),   // Swiftskin's Coil
            [34624] = new(17831, Splash: 1.00f),   // Hunter's Den
            [34625] = new(23316, Splash: 1.00f),   // Swiftskin's Den
            [34626] = new(74610, Splash: 0.27f),   // Reawaken
            [34627] = new(66291, Splash: 0.27f),   // First Generation
            [34628] = new(68215, Splash: 0.28f),   // Second Generation
            [34629] = new(70606, Splash: 0.26f),   // Third Generation
            [34630] = new(70865, Splash: 0.25f),   // Fourth Generation
            [34631] = new(119629, Splash: 0.27f),   // Ouroboros
            [34632] = new(14878),   // Writhing Snap
            [34633] = new(67079, Splash: 0.26f),   // Uncoiled Fury
            [34634] = new(22030),   // Death Rattle
            [34636] = new(13873),   // Twinfang Bite
            [34637] = new(13745),   // Twinblood Bite
            [34638] = new(6374, Splash: 1.00f),   // Twinfang Thresh
            [34639] = new(6310, Splash: 1.00f),   // Twinblood Thresh
            [34640] = new(31643, Splash: 0.26f),   // First Legacy
            [34641] = new(32443, Splash: 0.27f),   // Second Legacy
            [34642] = new(33143, Splash: 0.24f),   // Third Legacy
            [34643] = new(33236, Splash: 0.26f),   // Fourth Legacy
            [34644] = new(16342, Splash: 0.26f),   // Uncoiled Twinfang
            [34645] = new(15984, Splash: 0.27f),   // Uncoiled Twinblood
        }),
        [JobId.Monk] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(6451),   // Attack
            [61] = new(29952),   // Twin Snakes
            [66] = new(28390),   // Demolish
            [74] = new(27580),   // Dragon Kick
            [201] = new(684260),   // Bladedance
            [202] = new(1054128),   // Final Heaven
            [3547] = new(39518),   // The Forbidden Chakra
            [16476] = new(65832),   // Six-sided Star
            [25768] = new(71832, Splash: 0.60f),   // Rising Phoenix
            [25769] = new(158475, Splash: 0.67f),   // Phantom Rush
            [36945] = new(56021),   // Leaping Opo
            [36946] = new(37135),   // Rising Raptor
            [36947] = new(35459),   // Pouncing Coeurl
            [36948] = new(99149, Splash: 0.71f),   // Elixir Burst
            [36949] = new(95012, Splash: 1.00f),   // Wind's Reply
            [36950] = new(142868, Splash: 0.65f),   // Fire's Reply
        }),
        [JobId.Dancer] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(7878),   // Attack
            [15989] = new(19121),   // Cascade
            [15990] = new(24348),   // Fountain
            [15991] = new(24882),   // Reverse Cascade
            [15992] = new(32225),   // Fountainfall
            [16005] = new(58210, Splash: 0.43f),   // Saber Dance
            [16007] = new(20461),   // Fan Dance
            [16009] = new(25343, Splash: 0.43f),   // Fan Dance III
            [16192] = new(76531, Splash: 0.42f),   // Double Standard Finish
            [16196] = new(138860, Splash: 0.47f),   // Quadruple Technical Finish
            [25790] = new(75915, Splash: 0.63f),   // Tillana
            [25791] = new(52897, Splash: 1.00f),   // Fan Dance IV
            [25792] = new(143716, Splash: 1.00f),   // Starfall Dance
            [36983] = new(61873, Splash: 0.42f),   // Last Dance
            [36984] = new(101574, Splash: 0.54f),   // Finishing Move
            [36985] = new(135885, Splash: 0.45f),   // Dance of the Dawn
        }),
        [JobId.RedMage] = new(new Dictionary<uint, ActionHit>
        {
            [7506] = new(12304),   // Corps-a-corps
            [7510] = new(34463),   // Verfire
            [7511] = new(34397),   // Verstone
            [7515] = new(18625),   // Displacement
            [7517] = new(46368),   // Fleche
            [7519] = new(41026, Splash: 1.00f),   // Contre Sixte
            [7525] = new(72533, Splash: 0.48f),   // Verflare
            [7526] = new(79595, Splash: 0.48f),   // Verholy
            [7527] = new(32254),   // Enchanted Riposte
            [7528] = new(38001),   // Enchanted Zwerchhau
            [7529] = new(57525),   // Enchanted Redoublement
            [16527] = new(17881),   // Engagement
            [16530] = new(86890, Splash: 0.48f),   // Scorch
            [25855] = new(40147),   // Verthunder III
            [25856] = new(42632),   // Veraero III
            [25858] = new(93748, Splash: 1.00f),   // Resolution
            [37004] = new(32388),   // Jolt III
            [37005] = new(124702, Splash: 0.42f),   // Vice of Thorns
            [37006] = new(57967, Splash: 0.48f),   // Grand Impact
            [37007] = new(160202, Splash: 0.46f),   // Prefulgence
            [45960] = new(42408),   // Enchanted Riposte
            [45961] = new(47766),   // Enchanted Zwerchhau
            [45962] = new(70217),   // Enchanted Redoublement
        }),
    };
}
