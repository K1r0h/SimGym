using System.Collections.Generic;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What one press does to a boss: critical hits, direct hits and the party's buffs averaged in.
// Buffed: under the job's own damage buff (JobDamage.Buff). Splash: the share each further boss in its area takes.
// Uncomboed: the share left when it doesn't follow ComboFrom. Placed: aimed at no boss, and lands on one all the same.
public readonly record struct ActionHit(
    float Damage, float? Buffed = null, float Splash = 0f, DamageOverTime? Dot = null, uint ComboFrom = 0, float Uncomboed = 1f, bool Placed = false);

// Ends: the actions whose ticks it takes the place of, its own aside.
public readonly record struct DamageOverTime(float Tick, int Ticks, IReadOnlyList<uint>? Ends = null)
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
// Paladin, and at level 100 Gunbreaker, Astrologian, Monk, Dancer and Red Mage: ticks worked out from their potency.
// All others: hits and ticks averaged over ordinary kills of patch 7.5, Splash as the tooltips have it, which the kills agree with.
// What a pet, a shadow or a turret does counts for the button that calls it, all of it at once.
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
        [JobId.Warrior] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1211),   // Attack
            [31] = new(1761),   // Heavy Swing
            [37] = new(2938),   // Maim
            [41] = new(1325, Splash: 1.00f),   // Overpower
            [42] = new(4525),   // Storm's Path
            [44] = new(1503, Placed: true),   // Vengeance
            [45] = new(4556),   // Storm's Eye
            [46] = new(1723),   // Tomahawk
            [3549] = new(9233),   // Fell Cleave
            [3550] = new(2168, Splash: 1.00f),   // Decimate, UNVERIFIED: from its potency
            [7386] = new(1813),   // Onslaught
            [7387] = new(4849),   // Upheaval
            [16462] = new(1663, Splash: 1.00f),   // Mythril Tempest
            [16463] = new(4380, Splash: 1.00f),   // Chaotic Cyclone, UNVERIFIED: from its potency
            [16465] = new(15330),   // Inner Chaos
        }),
        [JobId.DarkKnight] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1072),   // Attack
            [3617] = new(1799),   // Hard Slash
            [3621] = new(1435, Splash: 1.00f),   // Unleash
            [3623] = new(2873),   // Syphon Strike
            [3624] = new(1855),   // Unmend
            [3632] = new(3811),   // Souleater
            [3639] = new(0, Splash: 1.00f, Dot: new(616, 5)),   // Salted Earth
            [3641] = new(2540, Splash: 1.00f),   // Abyssal Drain, UNVERIFIED: from its potency
            [3643] = new(6289),   // Carve and Spit
            [7391] = new(2862, Splash: 1.00f),   // Quietus
            [7392] = new(6350),   // Bloodspiller
            [16468] = new(1706, Splash: 1.00f),   // Stalwart Soul
            [16469] = new(2311, Splash: 1.00f),   // Flood of Shadow
            [16470] = new(5800),   // Edge of Shadow
            [16472] = new(28132, Placed: true),   // Living Shadow
        }),
        [JobId.Gunbreaker] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(980),   // Attack
            [16137] = new(1594),   // Keen Edge
            [16139] = new(2601),   // Brutal Shell
            [16141] = new(1075, Splash: 1.00f),   // Demon Slice
            [16143] = new(1517),   // Lightning Shot
            [16145] = new(3474),   // Solid Barrel
            [16146] = new(4158),   // Gnashing Fang
            [16147] = new(5249),   // Savage Claw
            [16149] = new(1694, Splash: 1.00f),   // Demon Slaughter
            [16150] = new(6398),   // Wicked Talon
            [16153] = new(4507, Dot: new(1595, 5)),   // Sonic Break
            [16156] = new(2303),   // Jugular Rip
            [16157] = new(2887),   // Abdomen Tear
            [16158] = new(3304),   // Eye Gouge
            [16159] = new(1946, Splash: 1.00f, Dot: new(794, 5)),   // Bow Shock
            [16162] = new(3799),   // Burst Strike
            [16163] = new(3424, Splash: 1.00f),   // Fated Circle
            [16165] = new(8651),   // Blasting Zone
        }),
        [JobId.WhiteMage] = new(new Dictionary<uint, ActionHit>
        {
            [139] = new(2471, Splash: 1.00f),   // Holy, UNVERIFIED: from its potency
            [3571] = new(7867, Splash: 1.00f),   // Assize
            [16532] = new(1251, Dot: new(1284, 10)),   // Dia
            [16533] = new(5719),   // Glare
            [16535] = new(24708, Splash: 0.50f),   // Afflatus Misery
        }),
        [JobId.Scholar] = new(new Dictionary<uint, ActionHit>
        {
            [167] = new(2173),   // Energy Drain
            [16539] = new(3241, Splash: 1.00f),   // Art of War
            [16540] = new(0, Dot: new(1411, 10)),   // Biolysis
            [16541] = new(5086),   // Broil III
            [17870] = new(3892),   // Ruin II
        }),
        [JobId.Astrologian] = new(new Dictionary<uint, ActionHit>
        {
            [3615] = new(2426, Splash: 1.00f),   // Gravity
            [7439] = new(7505, Placed: true),   // Earthly Star
            [7444] = new(8840, Splash: 1.00f),   // Lord of Crowns
            [16554] = new(0, Dot: new(1316, 10)),   // Combust III
            [16555] = new(4568),   // Malefic IV
        }),
        [JobId.Sage] = new(new Dictionary<uint, ActionHit>
        {
            [24297] = new(3324, Splash: 1.00f),   // Dyskrasia
            [24304] = new(5885, Splash: 0.50f),   // Toxikon
            [24306] = new(6271),   // Dosis II
            [24307] = new(9998, Splash: 0.50f),   // Phlegma II
            [24308] = new(0, Dot: new(1192, 10)),   // Eukrasian Dosis II
        }),
        [JobId.Monk] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1311),   // Attack
            [53] = new(8990),   // Bootshine
            [54] = new(7360),   // True Strike
            [56] = new(6679),   // Snap Punch
            [61] = new(5413),   // Twin Snakes
            [62] = new(2163, Splash: 1.00f),   // Arm of the Destroyer, UNVERIFIED: from its potency
            [66] = new(5081),   // Demolish
            [70] = new(2949, Splash: 1.00f),   // Rockbreaker, UNVERIFIED: from its potency
            [74] = new(4101),   // Dragon Kick
            [3543] = new(22545, Splash: 0.65f),   // Tornado Kick
            [3545] = new(16430, Splash: 0.65f),   // Elixir Field
            [3547] = new(5582),   // the Forbidden Chakra
            [16473] = new(2753, Splash: 1.00f),   // Four-point Fury, UNVERIFIED: from its potency
            [16474] = new(2776, Splash: 1.00f),   // Enlightenment
            [16476] = new(17970),   // Six-sided Star
            [25765] = new(11798),   // Celestial Revolution, UNVERIFIED: from its potency
            [25882] = new(13833, Splash: 0.65f),   // Flint Strike
        }),
        [JobId.Dragoon] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1627),   // Attack
            [75] = new(3683),   // True Thrust
            [78] = new(5533),   // Vorpal Thrust
            [84] = new(8220),   // Full Thrust
            [86] = new(1850, Splash: 1.00f),   // Doom Spike, UNVERIFIED: from its potency
            [87] = new(4701),   // Disembowel
            [88] = new(4877, Dot: new(778, 8)),   // Chaos Thrust
            [90] = new(3663),   // Piercing Talon
            [96] = new(12172, Splash: 0.50f),   // Dragonfire Dive
            [3554] = new(5726),   // Fang and Claw
            [3555] = new(4011, Splash: 0.50f),   // Geirskogul
            [3556] = new(5794),   // Wheeling Thrust
            [7397] = new(2019, Splash: 1.00f),   // Sonic Thrust, UNVERIFIED: from its potency
            [7399] = new(7726),   // Mirage Dive
            [7400] = new(14256, Splash: 0.50f),   // Nastrond
            [16477] = new(2523, Splash: 1.00f),   // Coerthan Torment, UNVERIFIED: from its potency
            [16478] = new(8159),   // High Jump
            [16479] = new(5383),   // Raiden Thrust
            [16480] = new(17172, Splash: 0.60f),   // Stardiver
            [36952] = new(8100),   // Drakesbane
        }),
        [JobId.Ninja] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1227),   // Attack
            [2240] = new(2842),   // Spinning Edge
            [2242] = new(4412),   // Gust Slash
            [2247] = new(1879),   // Throwing Dagger
            [2254] = new(947, Splash: 1.00f),   // Death Blossom, UNVERIFIED: from its potency
            [2255] = new(7336),   // Aeolian Edge
            [2258] = new(6040),   // Trick Attack
            [2265] = new(4737),   // Fuma Shuriken, UNVERIFIED: from its potency
            [2266] = new(6494, Splash: 1.00f),   // Katon
            [2267] = new(11609),   // Raiton
            [2268] = new(3316),   // Hyoton, UNVERIFIED: from its potency
            [2269] = new(2274, Splash: 1.00f),   // Huton, UNVERIFIED: from its potency
            [2270] = new(0, Dot: new(1294, 6), Placed: true),   // Doton
            [2271] = new(7799),   // Suiton
            [3563] = new(5941),   // Armor Crush
            [3566] = new(9960),   // Dream Within a Dream
            [7401] = new(4339, Splash: 1.00f),   // Hellfrog Medium
            [7402] = new(5997),   // Bhavacakra
            [16488] = new(1137, Splash: 1.00f),   // Hakke Mujinsatsu, UNVERIFIED: from its potency
            [16491] = new(19946, Splash: 1.00f),   // Goka Mekkyaku
            [16492] = new(31143),   // Hyosho Ranryu
            [16493] = new(11607, Placed: true),   // Bunshin
            [18873] = new(8752),   // Fuma Shuriken
            [18874] = new(9206),   // Fuma Shuriken
            [18875] = new(4737),   // Fuma Shuriken, UNVERIFIED: from its potency
            [18876] = new(5915, Splash: 1.00f),   // Katon
            [18877] = new(12764),   // Raiton
            [18878] = new(3316),   // Hyoton, UNVERIFIED: from its potency
            [18879] = new(2274, Splash: 1.00f),   // Huton, UNVERIFIED: from its potency
            [18880] = new(0, Dot: new(1294, 6), Placed: true),   // Doton
            [18881] = new(10224),   // Suiton
            [36957] = new(6816, Splash: 1.00f),   // Dokumori
        }),
        [JobId.Samurai] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1422),   // Attack
            [7477] = new(3544),   // Hakaze
            [7478] = new(4876),   // Jinpu
            [7479] = new(4950),   // Shifu
            [7480] = new(4966),   // Yukikaze
            [7481] = new(6207),   // Gekko
            [7482] = new(6321),   // Kasha
            [7483] = new(1820, Splash: 1.00f),   // Fuga
            [7484] = new(1750, Splash: 1.00f),   // Mangetsu
            [7485] = new(1914, Splash: 1.00f),   // Oka
            [7486] = new(1949),   // Enpi
            [7487] = new(15809),   // Midare Setsugekka
            [7488] = new(6227, Splash: 1.00f),   // Tenka Goken, UNVERIFIED: from its potency
            [7489] = new(3653, Dot: new(830, 20)),   // Higanbana
            [7490] = new(4607),   // Hissatsu: Shinten
            [7491] = new(2076, Splash: 1.00f),   // Hissatsu: Kyuten, UNVERIFIED: from its potency
            [7492] = new(1592),   // Hissatsu: Gyoten
            [7493] = new(1671),   // Hissatsu: Yaten
            [7496] = new(7307, Splash: 1.00f),   // Hissatsu: Guren
            [16481] = new(16274),   // Hissatsu: Senei
            [16485] = new(6227, Splash: 1.00f),   // Kaeshi: Goken, UNVERIFIED: from its potency
            [16486] = new(15834),   // Kaeshi: Setsugekka
            [16487] = new(9952, Splash: 0.60f),   // Shoha
        }),
        [JobId.Reaper] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1685),   // Attack
            [24373] = new(5082),   // Slice
            [24374] = new(6534),   // Waxing Slice
            [24375] = new(7856),   // Infernal Slice
            [24376] = new(2298, Splash: 1.00f),   // Spinning Scythe, UNVERIFIED: from its potency
            [24377] = new(2954, Splash: 1.00f),   // Nightmare Scythe, UNVERIFIED: from its potency
            [24378] = new(5017),   // Shadow of Death
            [24379] = new(1455, Splash: 1.00f),   // Whorl of Death
            [24380] = new(8021),   // Soul Slice
            [24381] = new(2954, Splash: 1.00f),   // Soul Scythe, UNVERIFIED: from its potency
            [24382] = new(9010),   // Gibbet
            [24383] = new(8881),   // Gallows
            [24384] = new(3188, Splash: 1.00f),   // Guillotine
            [24386] = new(5081),   // Harpe
            [24389] = new(6982),   // Blood Stalk
            [24390] = new(6965),   // Unveiled Gibbet
            [24391] = new(7122),   // Unveiled Gallows
            [24392] = new(2298, Splash: 1.00f),   // Grim Swathe, UNVERIFIED: from its potency
            [24393] = new(10285, Splash: 0.75f),   // Gluttony
            [24395] = new(9319),   // Void Reaping
            [24396] = new(9339),   // Cross Reaping
            [24397] = new(3611, Splash: 1.00f),   // Grim Reaping, UNVERIFIED: from its potency
        }),
        [JobId.Viper] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1360),   // Attack
            [34606] = new(4953),   // Steel Fangs
            [34607] = new(4959),   // Reaving Fangs
            [34608] = new(4959),   // Hunter's Sting
            [34609] = new(5000),   // Swiftskin's Sting
            [34610] = new(7749),   // Flanksting Strike
            [34611] = new(7628),   // Flanksbane Fang
            [34612] = new(7808),   // Hindsting Strike
            [34613] = new(7497),   // Hindsbane Fang
            [34614] = new(2881, Splash: 1.00f),   // Steel Maw, UNVERIFIED: from its potency
            [34615] = new(2881, Splash: 1.00f),   // Reaving Maw, UNVERIFIED: from its potency
            [34616] = new(3704, Splash: 1.00f),   // Hunter's Bite, UNVERIFIED: from its potency
            [34617] = new(3704, Splash: 1.00f),   // Swiftskin's Bite, UNVERIFIED: from its potency
            [34618] = new(3704, Splash: 1.00f),   // Jagged Maw, UNVERIFIED: from its potency
            [34619] = new(3704, Splash: 1.00f),   // Bloodied Maw, UNVERIFIED: from its potency
            [34620] = new(9442),   // Vicewinder
            [34621] = new(11702),   // Hunter's Coil
            [34622] = new(12035),   // Swiftskin's Coil
            [34623] = new(5144, Splash: 1.00f),   // Vicepit, UNVERIFIED: from its potency
            [34624] = new(6173, Splash: 1.00f),   // Hunter's Den, UNVERIFIED: from its potency
            [34625] = new(6173, Splash: 1.00f),   // Swiftskin's Den, UNVERIFIED: from its potency
            [34632] = new(3233),   // Writhing Snap
            [34634] = new(4675),   // Death Rattle
            [34635] = new(2469, Splash: 1.00f),   // Last Lash, UNVERIFIED: from its potency
            [34636] = new(3070),   // Twinfang Bite
            [34637] = new(2977),   // Twinblood Bite
            [34638] = new(1029, Splash: 1.00f),   // Twinfang Thresh, UNVERIFIED: from its potency
            [34639] = new(1029, Splash: 1.00f),   // Twinblood Thresh, UNVERIFIED: from its potency
        }),
        [JobId.Bard] = new(new Dictionary<uint, ActionHit>
        {
            [8] = new(1349),   // Shot
            [106] = new(2127, Splash: 1.00f),   // Quick Nock
            [110] = new(2606),   // Bloodletter
            [117] = new(2002, Splash: 1.00f),   // Rain of Death
            [3558] = new(4857),   // Empyreal Arrow
            [3560] = new(2071, Dot: new(906, 15, Ends: [7406, 7407])),   // Iron Jaws
            [3562] = new(7398),   // Sidewinder
            [7404] = new(7537, Splash: 0.50f),   // Pitch Perfect
            [7406] = new(2974, Dot: new(403, 15)),   // Caustic Bite
            [7407] = new(2031, Dot: new(503, 15)),   // Stormbite
            [7409] = new(6799),   // Refulgent Arrow
            [16494] = new(4465, Splash: 1.00f),   // Shadowbite
            [16495] = new(3990),   // Burst Shot
            [16496] = new(10595, Splash: 1.00f),   // Apex Arrow
        }),
        [JobId.Machinist] = new(new Dictionary<uint, ActionHit>
        {
            [8] = new(1109),   // Shot
            [2870] = new(2189, Splash: 1.00f),   // Spread Shot, UNVERIFIED: from its potency
            [2874] = new(2513),   // Gauss Round
            [2878] = new(19671),   // Wildfire
            [2890] = new(2492, Splash: 0.70f),   // Ricochet
            [7411] = new(3290),   // Heated Split Shot
            [7412] = new(5207),   // Heated Slug Shot
            [7413] = new(6721),   // Heated Clean Shot
            [7418] = new(0, Splash: 1.00f, Dot: new(5969, 3)),   // Flamethrower, UNVERIFIED: from its potency
            [16497] = new(3581, Splash: 1.00f),   // Auto Crossbow, UNVERIFIED: from its potency
            [16498] = new(13903),   // Drill
            [16499] = new(995, Splash: 1.00f, Dot: new(939, 5)),   // Bioblaster, UNVERIFIED: the hit from its potency
            [16500] = new(13435),   // Air Anchor
            [16501] = new(23095, Placed: true),   // Automaton Queen
            [36978] = new(4665),   // Blazing Shot
        }),
        [JobId.Dancer] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(1637),   // Attack
            [15989] = new(4046),   // Cascade
            [15990] = new(5071),   // Fountain
            [15991] = new(5528),   // Reverse Cascade
            [15992] = new(6698),   // Fountainfall
            [15993] = new(2149, Splash: 1.00f),   // Windmill
            [15994] = new(2740, Splash: 1.00f),   // Bladeshower
            [15995] = new(3204, Splash: 1.00f),   // Rising Windmill
            [15996] = new(4549, Splash: 1.00f),   // Bloodshower
            [16003] = new(7277, Splash: 0.40f),   // Standard Finish, UNVERIFIED: from its potency
            [16004] = new(7051, Splash: 0.40f),   // Technical Finish, UNVERIFIED: from its potency
            [16005] = new(11413, Splash: 0.40f),   // Saber Dance
            [16007] = new(3557),   // Fan Dance
            [16008] = new(2235, Splash: 1.00f),   // Fan Dance II
            [16009] = new(4656, Splash: 0.40f),   // Fan Dance III
            [16191] = new(10915, Splash: 0.40f),   // Single Standard Finish, UNVERIFIED: from its potency
            [16192] = new(17181, Splash: 0.40f),   // Double Standard Finish
            [16193] = new(10879, Splash: 0.40f),   // Single Technical Finish, UNVERIFIED: from its potency
            [16194] = new(14506, Splash: 0.40f),   // Double Technical Finish, UNVERIFIED: from its potency
            [16195] = new(18132, Splash: 0.40f),   // Triple Technical Finish, UNVERIFIED: from its potency
            [16196] = new(26191, Splash: 0.40f),   // Quadruple Technical Finish
        }),
        [JobId.BlackMage] = new(new Dictionary<uint, ActionHit>
        {
            [141] = new(8165),   // Fire
            [142] = new(4180),   // Blizzard
            [147] = new(1786, Splash: 1.00f),   // Fire II, UNVERIFIED: from its potency
            [152] = new(4575),   // Fire III
            [153] = new(2642, Dot: new(1160, 9, Ends: [7420])),   // Thunder III
            [154] = new(4823),   // Blizzard III
            [156] = new(2211),   // Scathe
            [159] = new(2679, Splash: 1.00f),   // Freeze, UNVERIFIED: from its potency
            [162] = new(9940, Splash: 0.70f),   // Flare
            [3576] = new(6446),   // Blizzard IV
            [3577] = new(12183),   // Fire IV
            [7420] = new(1737, Splash: 1.00f, Dot: new(812, 7, Ends: [153])),   // Thunder IV
            [7422] = new(14337, Splash: 0.75f),   // Foul
            [16505] = new(14235),   // Despair
            [16507] = new(20144),   // Xenoglossy
            [25793] = new(1786, Splash: 1.00f),   // Blizzard II, UNVERIFIED: from its potency
        }),
        [JobId.Summoner] = new(new Dictionary<uint, ActionHit>
        {
            [181] = new(7541),   // Fester
            [3578] = new(4799, Splash: 1.00f),   // Painflare
            [3579] = new(6036),   // Ruin III
            [3582] = new(11961, Splash: 0.50f),   // Deathflare
            [7426] = new(8822, Splash: 0.40f),   // Ruin IV
            [7427] = new(9999, Placed: true),   // Summon Bahamut
            [7429] = new(21275, Splash: 0.40f),   // Enkindle Bahamut
            [16508] = new(4186),   // Energy Drain
            [16510] = new(1926, Splash: 1.00f),   // Energy Siphon
            [16514] = new(11077),   // Fountain of Fire
            [16515] = new(3716, Splash: 1.00f),   // Brand of Purgatory, UNVERIFIED: from its potency
            [16516] = new(18523, Splash: 0.40f),   // Enkindle Phoenix
            [25805] = new(8836, Splash: 0.40f),   // Summon Ifrit
            [25806] = new(8860, Splash: 0.40f),   // Summon Titan
            [25807] = new(8712, Splash: 0.40f),   // Summon Garuda
            [25820] = new(9906),   // Astral Impulse
            [25821] = new(2787, Splash: 1.00f),   // Astral Flare, UNVERIFIED: from its potency
            [25823] = new(9558),   // Ruby Rite
            [25824] = new(6473),   // Topaz Rite
            [25825] = new(4354),   // Emerald Rite
            [25826] = new(1858, Splash: 1.00f),   // Tri-disaster, UNVERIFIED: from its potency
            [25827] = new(2942, Splash: 1.00f),   // Ruby Disaster, UNVERIFIED: from its potency
            [25828] = new(2013, Splash: 1.00f),   // Topaz Disaster, UNVERIFIED: from its potency
            [25829] = new(1393, Splash: 1.00f),   // Emerald Disaster, UNVERIFIED: from its potency
            [25831] = new(8799, Placed: true),   // Summon Phoenix
        }),
        [JobId.RedMage] = new(new Dictionary<uint, ActionHit>
        {
            [7504] = new(2563),   // Riposte, UNVERIFIED: from its potency
            [7505] = new(7291),   // Verthunder
            [7506] = new(2725),   // Corps-a-corps
            [7507] = new(7296),   // Veraero
            [7509] = new(2366, Splash: 1.00f),   // Scatter, UNVERIFIED: from its potency
            [7510] = new(6222),   // Verfire
            [7511] = new(6212),   // Verstone
            [7512] = new(2958),   // Zwerchhau, UNVERIFIED: from its potency
            [7513] = new(1183, Splash: 1.00f),   // Moulinet, UNVERIFIED: from its potency
            [7515] = new(3549),   // Displacement, UNVERIFIED: from its potency
            [7516] = new(4535),   // Redoublement, UNVERIFIED: from its potency
            [7517] = new(9257),   // Fleche
            [7519] = new(7932, Splash: 1.00f),   // Contre Sixte
            [7524] = new(5521),   // Jolt II
            [7525] = new(13960, Splash: 0.45f),   // Verflare
            [7526] = new(13386, Splash: 0.45f),   // Verholy
            [7527] = new(4510),   // Enchanted Riposte
            [7528] = new(5879),   // Enchanted Zwerchhau
            [7529] = new(9556),   // Enchanted Redoublement
            [7530] = new(2563, Splash: 1.00f),   // Enchanted Moulinet, UNVERIFIED: from its potency
            [16524] = new(2189, Splash: 1.00f),   // Verthunder II
            [16525] = new(2273, Splash: 1.00f),   // Veraero II
            [16526] = new(4109, Splash: 1.00f),   // Impact
            [16527] = new(3786),   // Engagement
            [16528] = new(4999),   // Enchanted Reprise
            [16529] = new(1972),   // Reprise, UNVERIFIED: from its potency
            [16530] = new(16092, Splash: 0.45f),   // Scorch
            [37002] = new(2760, Splash: 1.00f),   // Enchanted Moulinet Deux, UNVERIFIED: from its potency
            [37003] = new(2958, Splash: 1.00f),   // Enchanted Moulinet Trois, UNVERIFIED: from its potency
            [45960] = new(5364),   // Enchanted Riposte
            [45961] = new(6771),   // Enchanted Zwerchhau
            [45962] = new(11013),   // Enchanted Redoublement
        }),
        [JobId.Pictomancer] = new(new Dictionary<uint, ActionHit>
        {
            [34650] = new(7617),   // Fire in Red
            [34651] = new(8441),   // Aero in Green
            [34652] = new(9263),   // Water in Blue
            [34653] = new(14989),   // Blizzard in Cyan
            [34654] = new(16115),   // Stone in Yellow
            [34655] = new(16623),   // Thunder in Magenta
            [34656] = new(3023, Splash: 1.00f),   // Fire II in Red, UNVERIFIED: from its potency
            [34657] = new(3359, Splash: 1.00f),   // Aero II in Green, UNVERIFIED: from its potency
            [34658] = new(3695, Splash: 1.00f),   // Water II in Blue, UNVERIFIED: from its potency
            [34659] = new(6047, Splash: 1.00f),   // Blizzard II in Cyan, UNVERIFIED: from its potency
            [34660] = new(6383, Splash: 1.00f),   // Stone II in Yellow, UNVERIFIED: from its potency
            [34661] = new(6719, Splash: 1.00f),   // Thunder II in Magenta, UNVERIFIED: from its potency
            [34662] = new(9574, Splash: 0.35f),   // Holy in White
            [34670] = new(15164, Splash: 0.30f),   // Pom Muse
            [34671] = new(15615, Splash: 0.30f),   // Winged Muse
            [34676] = new(18491, Splash: 0.30f),   // Mog of the Ages
            [34678] = new(19170, Splash: 0.30f),   // Hammer Stamp
        }),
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
            [167] = new(10211),   // Energy Drain
            [16540] = new(0, Dot: new(7995, 10)),   // Biolysis
            [17870] = new(20383),   // Ruin II
            [25865] = new(29936),   // Broil IV
            [25866] = new(15849, Splash: 1.00f),   // Art of War II
            [37012] = new(0, Splash: 1.00f, Dot: new(15703, 5)),   // Baneful Impaction
        }),
        [JobId.Viper] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(6328),   // Attack
            [34606] = new(22399),   // Steel Fangs
            [34607] = new(22317),   // Reaving Fangs
            [34608] = new(23057),   // Hunter's Sting
            [34609] = new(23437),   // Swiftskin's Sting
            [34610] = new(36861),   // Flanksting Strike
            [34611] = new(36662),   // Flanksbane Fang
            [34612] = new(36504),   // Hindsting Strike
            [34613] = new(35805),   // Hindsbane Fang
            [34620] = new(41490),   // Vicewinder
            [34621] = new(51452),   // Hunter's Coil
            [34622] = new(52960),   // Swiftskin's Coil
            [34623] = new(15428, Splash: 1.00f),   // Vicepit
            [34624] = new(23873, Splash: 1.00f),   // Hunter's Den
            [34625] = new(19239, Splash: 1.00f),   // Swiftskin's Den
            [34626] = new(63501, Splash: 0.25f),   // Reawaken
            [34627] = new(59178, Splash: 0.25f),   // First Generation
            [34628] = new(59769, Splash: 0.25f),   // Second Generation
            [34629] = new(58886, Splash: 0.25f),   // Third Generation
            [34630] = new(60515, Splash: 0.25f),   // Fourth Generation
            [34631] = new(100644, Splash: 0.25f),   // Ouroboros
            [34632] = new(16639),   // Writhing Snap
            [34633] = new(53255, Splash: 0.25f),   // Uncoiled Fury
            [34634] = new(21516),   // Death Rattle
            [34636] = new(13361),   // Twinfang Bite
            [34637] = new(13476),   // Twinblood Bite
            [34638] = new(5665, Splash: 1.00f),   // Twinfang Thresh
            [34639] = new(5646, Splash: 1.00f),   // Twinblood Thresh
            [34640] = new(27827, Splash: 0.25f),   // First Legacy
            [34641] = new(27402, Splash: 0.25f),   // Second Legacy
            [34642] = new(28156, Splash: 0.25f),   // Third Legacy
            [34643] = new(27703, Splash: 0.25f),   // Fourth Legacy
            [34644] = new(13441, Splash: 0.25f),   // Uncoiled Twinfang
            [34645] = new(13259, Splash: 0.25f),   // Uncoiled Twinblood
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
        [JobId.Warrior] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(6379),   // Attack
            [31] = new(14903),   // Heavy Swing
            [37] = new(21189),   // Maim
            [41] = new(6665, Splash: 1.00f),   // Overpower
            [42] = new(31265),   // Storm's Path
            [45] = new(30077),   // Storm's Eye
            [46] = new(9672),   // Tomahawk
            [3549] = new(55971),   // Fell Cleave
            [3550] = new(11606, Splash: 1.00f),   // Decimate, UNVERIFIED: from its potency
            [7386] = new(9559),   // Onslaught
            [7387] = new(25929),   // Upheaval
            [16462] = new(7258, Splash: 1.00f),   // Mythril Tempest
            [16463] = new(22820, Splash: 1.00f),   // Chaotic Cyclone, UNVERIFIED: from its potency
            [16465] = new(79869),   // Inner Chaos
            [25752] = new(9672, Splash: 1.00f),   // Orogeny, UNVERIFIED: from its potency
            [25753] = new(83236, Splash: 0.50f),   // Primal Rend
            [36923] = new(3672, Placed: true),   // Damnation
            [36924] = new(46526, Splash: 0.50f),   // Primal Wrath
            [36925] = new(91934, Splash: 0.50f),   // Primal Ruination
        }),
        [JobId.DarkKnight] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(5693),   // Attack
            [3617] = new(18758),   // Hard Slash
            [3621] = new(7556, Splash: 1.00f),   // Unleash
            [3623] = new(23728),   // Syphon Strike
            [3624] = new(9481),   // Unmend
            [3632] = new(29936),   // Souleater
            [3639] = new(0, Splash: 1.00f, Dot: new(3246, 5)),   // Salted Earth
            [3641] = new(16748, Splash: 1.00f),   // Abyssal Drain, UNVERIFIED: from its potency
            [3643] = new(37947),   // Carve and Spit
            [7391] = new(16748, Splash: 1.00f),   // Quietus, UNVERIFIED: from its potency
            [7392] = new(39668),   // Bloodspiller
            [16468] = new(9902, Splash: 1.00f),   // Stalwart Soul
            [16469] = new(11165, Splash: 1.00f),   // Flood of Shadow, UNVERIFIED: from its potency
            [16470] = new(31551),   // Edge of Shadow
            [16472] = new(203613, Placed: true),   // Living Shadow
            [25755] = new(36073, Placed: true),   // Salt and Darkness
            [25757] = new(45688, Splash: 0.75f),   // Shadowbringer
            [36928] = new(43750),   // Scarlet Delirium
            [36929] = new(50244),   // Comeuppance
            [36930] = new(58124),   // Torcleaver
            [36931] = new(15221, Splash: 1.00f),   // Impalement
            [36932] = new(77611, Splash: 0.75f),   // Disesteem
        }),
        [JobId.WhiteMage] = new(new Dictionary<uint, ActionHit>
        {
            [3571] = new(36626, Splash: 1.00f),   // Assize
            [16532] = new(7516, Dot: new(7904, 10)),   // Dia
            [16535] = new(131058, Splash: 0.50f),   // Afflatus Misery
            [25859] = new(31569),   // Glare III
            [25860] = new(14470, Splash: 1.00f),   // Holy III
            [37009] = new(68679, Splash: 0.60f),   // Glare IV
        }),
        [JobId.Sage] = new(new Dictionary<uint, ActionHit>
        {
            [24312] = new(35286),   // Dosis III
            [24313] = new(68318, Splash: 0.50f),   // Phlegma III
            [24314] = new(0, Dot: new(8520, 10, Ends: [37032])),   // Eukrasian Dosis III
            [24315] = new(15746, Splash: 1.00f),   // Dyskrasia II
            [24316] = new(35552, Splash: 0.50f),   // Toxikon II
            [24318] = new(35306, Splash: 0.60f),   // Pneuma
            [37032] = new(0, Splash: 1.00f, Dot: new(3758, 10, Ends: [24314])),   // Eukrasian Dyskrasia
            [37033] = new(67112, Splash: 0.50f),   // Psyche
        }),
        [JobId.Dragoon] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(7570),   // Attack
            [75] = new(16155),   // True Thrust
            [90] = new(22500),   // Piercing Talon
            [96] = new(59288, Splash: 0.50f),   // Dragonfire Dive
            [3554] = new(30063),   // Fang and Claw
            [3555] = new(26321, Splash: 0.50f),   // Geirskogul
            [3556] = new(30485),   // Wheeling Thrust
            [7397] = new(10842, Splash: 1.00f),   // Sonic Thrust, UNVERIFIED: from its potency
            [7399] = new(36705),   // Mirage Dive
            [7400] = new(80964, Splash: 0.50f),   // Nastrond
            [16477] = new(13552, Splash: 1.00f),   // Coerthan Torment, UNVERIFIED: from its potency
            [16478] = new(36676),   // High Jump
            [16479] = new(28911),   // Raiden Thrust
            [16480] = new(93550, Splash: 0.60f),   // Stardiver
            [25770] = new(11745, Splash: 1.00f),   // Draconian Fury, UNVERIFIED: from its potency
            [25771] = new(47822),   // Heavens' Thrust
            [25772] = new(30336, Dot: new(4166, 8)),   // Chaotic Spring
            [25773] = new(42070, Splash: 0.50f),   // Wyrmwind Thrust
            [36952] = new(48100),   // Drakesbane
            [36953] = new(64855, Splash: 0.50f),   // Rise of the Dragon
            [36954] = new(30949),   // Lance Barrage
            [36955] = new(26106),   // Spiral Blow
            [36956] = new(112851, Splash: 0.60f),   // Starcross
        }),
        [JobId.Ninja] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(5841),   // Attack
            [2240] = new(21641),   // Spinning Edge
            [2242] = new(28678),   // Gust Slash
            [2247] = new(15986),   // Throwing Dagger
            [2254] = new(7378, Splash: 1.00f),   // Death Blossom, UNVERIFIED: from its potency
            [2255] = new(39296),   // Aeolian Edge
            [2265] = new(40315),   // Fuma Shuriken
            [2266] = new(28019, Splash: 1.00f),   // Katon
            [2267] = new(62993),   // Raiton
            [2268] = new(25822),   // Hyoton, UNVERIFIED: from its potency
            [2269] = new(17707, Splash: 1.00f),   // Huton, UNVERIFIED: from its potency
            [2270] = new(0, Dot: new(5220, 6), Placed: true),   // Doton
            [2271] = new(39748),   // Suiton
            [3563] = new(34881),   // Armor Crush
            [3566] = new(47451),   // Dream Within a Dream
            [7401] = new(18652, Splash: 1.00f),   // Hellfrog Medium
            [7402] = new(31910),   // Bhavacakra
            [16488] = new(8853, Splash: 1.00f),   // Hakke Mujinsatsu, UNVERIFIED: from its potency
            [16491] = new(84869, Splash: 1.00f),   // Goka Mekkyaku
            [16492] = new(150548),   // Hyosho Ranryu
            [16493] = new(54158, Placed: true),   // Bunshin
            [18873] = new(49788),   // Fuma Shuriken
            [18874] = new(36889),   // Fuma Shuriken, UNVERIFIED: from its potency
            [18875] = new(36889),   // Fuma Shuriken, UNVERIFIED: from its potency
            [18876] = new(25822, Splash: 1.00f),   // Katon, UNVERIFIED: from its potency
            [18877] = new(75163),   // Raiton
            [18878] = new(25822),   // Hyoton, UNVERIFIED: from its potency
            [18879] = new(17707, Splash: 1.00f),   // Huton, UNVERIFIED: from its potency
            [18880] = new(0, Dot: new(5220, 6), Placed: true),   // Doton
            [18881] = new(56670),   // Suiton
            [25774] = new(51644, Splash: 0.50f),   // Phantom Kamaitachi
            [25776] = new(5164, Placed: true),   // Hollow Nozuchi, UNVERIFIED: from its potency
            [25777] = new(65126),   // Forked Raiju
            [25778] = new(59474),   // Fleeting Raiju
            [36957] = new(30403, Splash: 1.00f),   // Dokumori
            [36958] = new(53997, Splash: 1.00f),   // Kunai's Bane
            [36959] = new(42981, Splash: 1.00f),   // Deathfrog Medium
            [36960] = new(72877),   // Zesho Meppo
            [36961] = new(109511, Splash: 1.00f),   // Tenri Jindo
        }),
        [JobId.Samurai] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(6848),   // Attack
            [7478] = new(24742),   // Jinpu
            [7479] = new(24820),   // Shifu
            [7480] = new(28360),   // Yukikaze
            [7481] = new(35267),   // Gekko
            [7482] = new(34350),   // Kasha
            [7484] = new(14691, Splash: 1.00f),   // Mangetsu, UNVERIFIED: from its potency
            [7485] = new(14691, Splash: 1.00f),   // Oka, UNVERIFIED: from its potency
            [7486] = new(12573),   // Enpi
            [7487] = new(76989),   // Midare Setsugekka
            [7488] = new(36727, Splash: 1.00f),   // Tenka Goken, UNVERIFIED: from its potency
            [7489] = new(17022, Dot: new(4506, 20)),   // Higanbana
            [7490] = new(21023),   // Hissatsu: Shinten
            [7491] = new(12242, Splash: 1.00f),   // Hissatsu: Kyuten, UNVERIFIED: from its potency
            [7492] = new(8053),   // Hissatsu: Gyoten
            [7493] = new(7876),   // Hissatsu: Yaten
            [7496] = new(35212, Splash: 1.00f),   // Hissatsu: Guren
            [16481] = new(75959),   // Hissatsu: Senei
            [16485] = new(36727, Splash: 1.00f),   // Kaeshi: Goken, UNVERIFIED: from its potency
            [16486] = new(79342),   // Kaeshi: Setsugekka
            [16487] = new(57581, Splash: 0.60f),   // Shoha
            [25780] = new(12242, Splash: 1.00f),   // Fuko, UNVERIFIED: from its potency
            [25781] = new(149394, Splash: 0.60f),   // Ogi Namikiri
            [25782] = new(153768, Splash: 0.60f),   // Kaeshi: Namikiri
            [36963] = new(19700),   // Gyofu
            [36964] = new(97363, Splash: 0.60f),   // Zanshin
            [36965] = new(50193, Splash: 1.00f),   // Tendo Goken, UNVERIFIED: from its potency
            [36966] = new(140983),   // Tendo Setsugekka
            [36967] = new(50193, Splash: 1.00f),   // Tendo Kaeshi Goken, UNVERIFIED: from its potency
            [36968] = new(141920),   // Tendo Kaeshi Setsugekka
        }),
        [JobId.Reaper] = new(new Dictionary<uint, ActionHit>
        {
            [7] = new(8044),   // Attack
            [24373] = new(32315),   // Slice
            [24374] = new(39518),   // Waxing Slice
            [24375] = new(46519),   // Infernal Slice
            [24376] = new(13244, Splash: 1.00f),   // Spinning Scythe, UNVERIFIED: from its potency
            [24377] = new(17028, Splash: 1.00f),   // Nightmare Scythe, UNVERIFIED: from its potency
            [24378] = new(23611),   // Shadow of Death
            [24379] = new(7776, Splash: 1.00f),   // Whorl of Death
            [24380] = new(40142),   // Soul Slice
            [24381] = new(17028, Splash: 1.00f),   // Soul Scythe, UNVERIFIED: from its potency
            [24382] = new(46483),   // Gibbet
            [24383] = new(47675),   // Gallows
            [24384] = new(18920, Splash: 1.00f),   // Guillotine, UNVERIFIED: from its potency
            [24385] = new(100310, Splash: 0.80f),   // Plentiful Harvest
            [24386] = new(22079),   // Harpe
            [24388] = new(64680, Splash: 0.60f),   // Harvest Moon
            [24389] = new(25779),   // Blood Stalk
            [24390] = new(35062),   // Unveiled Gibbet
            [24391] = new(35165),   // Unveiled Gallows
            [24392] = new(13244, Splash: 1.00f),   // Grim Swathe, UNVERIFIED: from its potency
            [24393] = new(47438, Splash: 0.75f),   // Gluttony
            [24395] = new(59645),   // Void Reaping
            [24396] = new(61706),   // Cross Reaping
            [24397] = new(20812, Splash: 1.00f),   // Grim Reaping, UNVERIFIED: from its potency
            [24398] = new(109070, Splash: 0.80f),   // Communio
            [24399] = new(26950),   // Lemure's Slice
            [24400] = new(9460, Splash: 1.00f),   // Lemure's Scythe, UNVERIFIED: from its potency
            [36969] = new(68650, Splash: 0.80f),   // Sacrificium
            [36970] = new(65531),   // Executioner's Gibbet
            [36971] = new(66296),   // Executioner's Gallows
            [36972] = new(24596, Splash: 1.00f),   // Executioner's Guillotine, UNVERIFIED: from its potency
            [36973] = new(122981, Splash: 0.80f),   // Perfectio
        }),
        [JobId.Bard] = new(new Dictionary<uint, ActionHit>
        {
            [8] = new(6437),   // Shot
            [117] = new(9134, Splash: 1.00f),   // Rain of Death
            [3558] = new(24833),   // Empyreal Arrow
            [3560] = new(9800, Dot: new(4398, 15, Ends: [7406, 7407])),   // Iron Jaws
            [3562] = new(44128),   // Sidewinder
            [7404] = new(36659, Splash: 0.50f),   // Pitch Perfect
            [7406] = new(14012, Dot: new(1947, 15)),   // Caustic Bite
            [7407] = new(8799, Dot: new(2451, 15)),   // Stormbite
            [7409] = new(35930),   // Refulgent Arrow
            [16494] = new(19107, Splash: 1.00f),   // Shadowbite
            [16495] = new(19820),   // Burst Shot
            [16496] = new(72843, Splash: 1.00f),   // Apex Arrow
            [25783] = new(11978, Splash: 1.00f),   // Ladonsbite
            [25784] = new(74808, Splash: 0.50f),   // Blast Arrow
            [36975] = new(17772),   // Heartbreak Shot
            [36976] = new(87802, Splash: 0.50f),   // Resonant Arrow
            [36977] = new(150925, Splash: 0.50f),   // Radiant Encore
        }),
        [JobId.Machinist] = new(new Dictionary<uint, ActionHit>
        {
            [8] = new(5201),   // Shot
            [2878] = new(108558),   // Wildfire
            [7411] = new(19031),   // Heated Split Shot
            [7412] = new(27258),   // Heated Slug Shot
            [7413] = new(36184),   // Heated Clean Shot
            [7418] = new(0, Splash: 1.00f, Dot: new(29976, 3)),   // Flamethrower, UNVERIFIED: from its potency
            [16497] = new(17986, Splash: 1.00f),   // Auto Crossbow, UNVERIFIED: from its potency
            [16498] = new(66114),   // Drill
            [16499] = new(4996, Splash: 1.00f, Dot: new(4996, 5)),   // Bioblaster, UNVERIFIED: from its potency
            [16500] = new(66402),   // Air Anchor
            [16501] = new(166911, Placed: true),   // Automaton Queen
            [25786] = new(9424, Splash: 1.00f),   // Scattergun
            [25788] = new(71727, Splash: 0.75f),   // Chain Saw
            [36978] = new(23840),   // Blazing Shot
            [36979] = new(16013, Splash: 0.70f),   // Double Check
            [36980] = new(16192, Splash: 0.70f),   // Checkmate
            [36981] = new(65781, Splash: 0.75f),   // Excavator
            [36982] = new(151469, Splash: 0.75f),   // Full Metal Field
        }),
        [JobId.BlackMage] = new(new Dictionary<uint, ActionHit>
        {
            [141] = new(21761),   // Fire, UNVERIFIED: from its potency
            [142] = new(21761),   // Blizzard, UNVERIFIED: from its potency
            [152] = new(43859),   // Fire III
            [154] = new(29273),   // Blizzard III
            [156] = new(14507),   // Scathe, UNVERIFIED: from its potency
            [159] = new(13952, Splash: 1.00f),   // Freeze
            [162] = new(49471, Splash: 0.70f),   // Flare
            [3576] = new(34409),   // Blizzard IV
            [3577] = new(62039),   // Fire IV
            [7422] = new(72227, Splash: 0.75f),   // Foul
            [16505] = new(72000),   // Despair
            [16507] = new(107595),   // Xenoglossy
            [25794] = new(12089, Splash: 1.00f),   // High Fire II, UNVERIFIED: from its potency
            [25795] = new(12089, Splash: 1.00f),   // High Blizzard II, UNVERIFIED: from its potency
            [25797] = new(60671),   // Paradox
            [36986] = new(16404, Dot: new(6947, 10, Ends: [36987])),   // High Thunder
            [36987] = new(11412, Splash: 1.00f, Dot: new(4620, 8, Ends: [36986])),   // High Thunder II
            [36989] = new(105984, Splash: 0.35f),   // Flare Star
        }),
        [JobId.Summoner] = new(new Dictionary<uint, ActionHit>
        {
            [3578] = new(20278, Splash: 1.00f),   // Painflare
            [3579] = new(37768),   // Ruin III
            [3582] = new(57102, Splash: 0.50f),   // Deathflare
            [7426] = new(50714, Splash: 0.40f),   // Ruin IV
            [7427] = new(40019, Placed: true),   // Summon Bahamut
            [7429] = new(96028, Splash: 0.40f),   // Enkindle Bahamut
            [16508] = new(20428),   // Energy Drain
            [16510] = new(9326, Splash: 1.00f),   // Energy Siphon, UNVERIFIED: from its potency
            [16514] = new(58797),   // Fountain of Fire
            [16515] = new(19748, Splash: 1.00f),   // Brand of Purgatory
            [16516] = new(96000, Splash: 0.40f),   // Enkindle Phoenix
            [25820] = new(50871),   // Astral Impulse
            [25823] = new(57871),   // Ruby Rite
            [25824] = new(33572),   // Topaz Rite
            [25825] = new(26092),   // Emerald Rite
            [25826] = new(11192, Splash: 1.00f),   // Tri-disaster, UNVERIFIED: from its potency
            [25831] = new(43179, Placed: true),   // Summon Phoenix
            [25832] = new(19585, Splash: 1.00f),   // Ruby Catastrophe, UNVERIFIED: from its potency
            [25833] = new(13057, Splash: 1.00f),   // Topaz Catastrophe, UNVERIFIED: from its potency
            [25834] = new(9210, Splash: 1.00f),   // Emerald Catastrophe
            [25835] = new(51841, Splash: 0.40f),   // Crimson Cyclone
            [25836] = new(15564, Splash: 0.40f),   // Mountain Buster
            [25837] = new(47642, Splash: 0.40f, Dot: new(2849, 5)),   // Slipstream
            [25838] = new(57063, Splash: 0.40f),   // Summon Ifrit II
            [25839] = new(62191, Splash: 0.40f),   // Summon Titan II
            [25840] = new(57464, Splash: 0.40f),   // Summon Garuda II
            [25885] = new(51955, Splash: 0.40f),   // Crimson Strike
            [36990] = new(54173),   // Necrotize
            [36991] = new(81348, Splash: 1.00f),   // Searing Flash
            [36992] = new(51335, Placed: true),   // Summon Solar Bahamut
            [36994] = new(65115),   // Umbral Impulse
            [36995] = new(30473, Splash: 1.00f),   // Umbral Flare
            [36996] = new(109164, Splash: 0.50f),   // Sunflare
            [36998] = new(108658, Splash: 0.40f),   // Enkindle Solar Bahamut
        }),
        [JobId.Pictomancer] = new(new Dictionary<uint, ActionHit>
        {
            [34650] = new(45078),   // Fire in Red
            [34651] = new(48604),   // Aero in Green
            [34652] = new(52134),   // Water in Blue
            [34653] = new(90327),   // Blizzard in Cyan
            [34654] = new(92480),   // Stone in Yellow
            [34655] = new(101213),   // Thunder in Magenta
            [34656] = new(18701, Splash: 1.00f),   // Fire II in Red, UNVERIFIED: from its potency
            [34657] = new(20779, Splash: 1.00f),   // Aero II in Green, UNVERIFIED: from its potency
            [34658] = new(22857, Splash: 1.00f),   // Water II in Blue, UNVERIFIED: from its potency
            [34659] = new(37402, Splash: 1.00f),   // Blizzard II in Cyan, UNVERIFIED: from its potency
            [34660] = new(39480, Splash: 1.00f),   // Stone II in Yellow, UNVERIFIED: from its potency
            [34661] = new(41557, Splash: 1.00f),   // Thunder II in Magenta, UNVERIFIED: from its potency
            [34662] = new(53174, Splash: 0.35f),   // Holy in White
            [34663] = new(108292, Splash: 0.35f),   // Comet in Black
            [34670] = new(79394, Splash: 0.30f),   // Pom Muse
            [34671] = new(87952, Splash: 0.30f),   // Winged Muse
            [34672] = new(78493, Splash: 0.30f),   // Clawed Muse
            [34673] = new(78086, Splash: 0.30f),   // Fanged Muse
            [34676] = new(113422, Splash: 0.30f),   // Mog of the Ages
            [34677] = new(121145, Splash: 0.30f),   // Retribution of the Madeen
            [34678] = new(99441, Splash: 0.30f),   // Hammer Stamp
            [34679] = new(104574, Splash: 0.30f),   // Hammer Brush
            [34680] = new(107436, Splash: 0.30f),   // Polishing Hammer
            [34681] = new(133083, Splash: 0.30f),   // Star Prism
            [34688] = new(105564, Splash: 0.15f),   // Rainbow Drip
        }),
    };
}
