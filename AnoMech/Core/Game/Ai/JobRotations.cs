using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Ai;

// One weaponskill or spell and what is woven after it. CastSeconds: where the job's procs make it another than the sheet's.
public sealed record RotationStep(uint Action, uint[] Weaves)
{
    public float? CastSeconds { get; init; }
}

// What a bot of one job plays (BotAttacks): the opener, a burst straight after it and then every BurstEvery seconds, each in
// its turn, and in between the strings of the loop over and over. A string is played to its end before a burst cuts in.
// Reach: yalms the job's own weapon reaches. OnTheMove: instants for when the next step can't be had, each once until it can.
public sealed record JobRotation(float Gcd, float Reach, RotationStep[] Opener, float BurstEvery, RotationStep[][] Bursts, RotationStep[][] Loop, uint[] OnTheMove);

// Shown only, so gauges, procs and combos are kept believable by the order alone. Nothing here moves whoever uses it
// (Onslaught, Stardiver, ...), and nothing mitigates.
public static class JobRotations
{
    private const float Melee = 3f, Ranged = 25f;

    // Seconds the leap out and back takes; its user has to stay put for them.
    public static readonly IReadOnlyDictionary<uint, float> Leaps = new Dictionary<uint, float> { [HighJump] = 1.5f };

    public static JobRotation? Of(byte classJob, byte level = SimWorld.MaxLevel)
        => Jobs.GetValueOrDefault((JobId)classJob) is not { } rotation ? null : level >= SimWorld.MaxLevel ? rotation : AtLevel(rotation, level);

    private const int MostWeaves = 2;

    // What the button was before a trait turned it into this. An action with nothing before it is left out.
    private static readonly Dictionary<uint, uint> Before = new()
    {
        [PrimalRuination] = FellCleave, [Expiacion] = 29, [Imperator] = 7383, [BladeOfFaith] = HolySpirit, [BladeOfTruth] = HolySpirit, [BladeOfValor] = HolySpirit,
        [GlareIii] = 16533, [GlareIv] = 16533, [MedicaIii] = 133, [BroilIv] = 16541, [Concitation] = 186,
        [HeavensThrust] = 84, [ChaoticSpring] = 88, [LanceBarrage] = 78, [SpiralBlow] = 87,
        [LeapingOpo] = 53, [RisingRaptor] = 54, [PouncingCoeurl] = 56, [ElixirBurst] = 3545, [RisingPhoenix] = 25882, [PhantomRush] = 3543,
        [HeartbreakShot] = 110, [HighThunder] = 153,
    };

    private static uint? KnownAt(uint action, byte level)
    {
        for (uint? known = action; known is { } id; known = Before.TryGetValue(id, out var older) ? older : null)
            if (Natives.Data.Action(id)?.ClassJobLevel <= level) return id;
        return null;
    }

    private static JobRotation AtLevel(JobRotation rotation, byte level) => rotation with
    {
        Opener = AtLevel(rotation.Opener, level),
        Bursts = rotation.Bursts.Select(steps => AtLevel(steps, level)).Where(steps => steps.Length > 0).ToArray(),
        Loop = rotation.Loop.Select(steps => AtLevel(steps, level)).Where(steps => steps.Length > 0).ToArray(),
        OnTheMove = rotation.OnTheMove.Select(action => KnownAt(action, level)).OfType<uint>()
            .Where(action => Natives.Data.Action(action)?.CastSeconds == 0f).ToArray(),
    };

    // The weaves of a round that is left out go to the one before it.
    private static RotationStep[] AtLevel(RotationStep[] steps, byte level)
    {
        var known = new List<RotationStep>();
        foreach (var step in steps)
        {
            var weaves = step.Weaves.Select(weave => KnownAt(weave, level)).OfType<uint>();
            if (KnownAt(step.Action, level) is { } action)
                // Requiescat's Holy Spirits have no cast.
                known.Add(step with { Action = action, Weaves = weaves.ToArray(), CastSeconds = action == HolySpirit ? 0f : step.CastSeconds });
            else if (known.Count > 0)
                known[^1] = known[^1] with { Weaves = known[^1].Weaves.Concat(weaves).Distinct().Take(MostWeaves).ToArray() };
        }
        return known.ToArray();
    }

    private static RotationStep Use(uint action, params uint[] weaves) => new(action, weaves);
    private static RotationStep Instantly(uint action, params uint[] weaves) => new(action, weaves) { CastSeconds = 0f };
    private static RotationStep Halved(uint action, params uint[] weaves) => new(action, weaves) { CastSeconds = 1.75f };

    private const uint HeavySwing = 31, Maim = 37, StormsPath = 42, StormsEye = 45, Tomahawk = 46, Infuriate = 52, FellCleave = 3549, Upheaval = 7387,
        InnerRelease = 7389, InnerChaos = 16465, PrimalWrath = 36924, PrimalRuination = 36925;

    private static readonly RotationStep[] InnerReleaseWindow =
    [
        Use(InnerChaos, InnerRelease, Upheaval), Use(PrimalRuination), Use(FellCleave), Use(FellCleave), Use(FellCleave, PrimalWrath, Infuriate), Use(InnerChaos),
    ];

    private static readonly JobRotation Warrior = new(2.5f, Melee,
        Opener: [Use(HeavySwing, Infuriate), Use(Maim), Use(StormsEye)],
        BurstEvery: 60f, Bursts: [InnerReleaseWindow],
        Loop:
        [
            [Use(HeavySwing), Use(Maim), Use(StormsPath, Upheaval)],
            [Use(FellCleave)],
            [Use(HeavySwing), Use(Maim), Use(StormsEye, Upheaval)],
            [Use(HeavySwing), Use(Maim), Use(StormsPath)],
            [Use(FellCleave)],
        ],
        OnTheMove: [Tomahawk, Tomahawk]);

    private const uint FastBlade = 9, RiotBlade = 15, FightOrFlight = 20, CircleOfScorn = 23, ShieldLob = 24, GoringBlade = 3538, RoyalAuthority = 3539,
        HolySpirit = 7384, Confiteor = 16459, Atonement = 16460, Expiacion = 25747, BladeOfFaith = 25748, BladeOfTruth = 25749, BladeOfValor = 25750,
        Supplication = 36918, Sepulchre = 36919, Imperator = 36921, BladeOfHonor = 36922;

    private static readonly JobRotation Paladin = new(2.5f, Melee,
        Opener: [Use(FastBlade), Use(RiotBlade)],
        BurstEvery: 60f, Bursts:
        [
            [
                Use(RoyalAuthority, FightOrFlight), Use(GoringBlade, Imperator, Expiacion), Use(Confiteor, CircleOfScorn), Use(BladeOfFaith), Use(BladeOfTruth),
                Use(BladeOfValor, BladeOfHonor),
            ],
        ],
        Loop:
        [
            [Use(Atonement), Use(Supplication), Use(Sepulchre), Instantly(HolySpirit)],
            [Use(FastBlade), Use(RiotBlade), Use(RoyalAuthority, Expiacion, CircleOfScorn)],
            [Use(Atonement), Use(Supplication), Use(Sepulchre), Instantly(HolySpirit)],
            [Use(FastBlade), Use(RiotBlade)],
        ],
        OnTheMove: [ShieldLob, ShieldLob]);

    private const uint PresenceOfMind = 136, Assize = 3571, LucidDreaming = 7562, AfflatusSolace = 16531, Dia = 16532, AfflatusRapture = 16534, AfflatusMisery = 16535,
        GlareIii = 25859, GlareIv = 37009, MedicaIii = 37010;

    private static readonly JobRotation WhiteMage = new(2.4f, Ranged,
        Opener: [Use(GlareIii), Use(Dia)],
        BurstEvery: 120f, Bursts: [[Use(GlareIii, PresenceOfMind), Use(GlareIv, Assize), Use(GlareIv), Use(GlareIv), Use(AfflatusMisery)]],
        Loop:
        [
            [Use(GlareIii), Use(GlareIii), Use(GlareIii, LucidDreaming), Use(GlareIii)],
            [Use(Dia, Assize), Use(GlareIii), Use(GlareIii), Use(GlareIii)],
            [Use(GlareIii), Use(AfflatusRapture), Use(GlareIii), Use(GlareIii)],
            [Use(GlareIii), Use(GlareIii), Use(GlareIii), Use(AfflatusSolace)],
            [Use(Dia, Assize), Use(GlareIii), Use(GlareIii), Use(GlareIii)],
            [Use(GlareIii), Use(MedicaIii), Use(GlareIii), Use(GlareIii)],
        ],
        OnTheMove: [GlareIv, AfflatusRapture]);

    private const uint Aetherflow = 166, EnergyDrain = 167, ChainStratagem = 7436, Biolysis = 16540, RuinIi = 17870, BroilIv = 25865, BanefulImpaction = 37012,
        Concitation = 37013;

    private static readonly JobRotation Scholar = new(2.28f, Ranged,
        Opener: [Use(BroilIv), Use(Biolysis)],
        BurstEvery: 120f, Bursts:
        [
            [
                Use(BroilIv, ChainStratagem), Use(BroilIv, BanefulImpaction), Use(BroilIv, EnergyDrain), Use(BroilIv, EnergyDrain), Use(BroilIv, EnergyDrain),
                Use(BroilIv, Aetherflow),
            ],
        ],
        Loop:
        [
            [Use(BroilIv, EnergyDrain), Use(BroilIv), Use(BroilIv), Use(BroilIv)],
            [Use(Biolysis), Use(BroilIv), Use(BroilIv, LucidDreaming), Use(BroilIv)],
            [Use(BroilIv), Use(Concitation), Use(BroilIv), Use(BroilIv, EnergyDrain)],
            [Use(BroilIv), Use(BroilIv), Use(BroilIv), Use(BroilIv)],
            [Use(Biolysis, Aetherflow), Use(BroilIv), Use(BroilIv), Use(BroilIv, EnergyDrain)],
            [Use(BroilIv), Use(BroilIv), Use(Concitation), Use(BroilIv)],
        ],
        OnTheMove: [RuinIi, RuinIi, RuinIi]);

    private const uint TrueThrust = 75, LifeSurge = 83, LanceCharge = 85, PiercingTalon = 90, FangAndClaw = 3554, Geirskogul = 3555, WheelingThrust = 3556,
        BattleLitany = 3557, MirageDive = 7399, Nastrond = 7400, HighJump = 16478, RaidenThrust = 16479, HeavensThrust = 25771, ChaoticSpring = 25772,
        WyrmwindThrust = 25773, Drakesbane = 36952, RiseOfTheDragon = 36953, LanceBarrage = 36954, SpiralBlow = 36955, Starcross = 36956;

    private static readonly JobRotation Dragoon = new(2.5f, Melee,
        Opener: [],
        BurstEvery: 60f, Bursts:
        [
            [
                Use(TrueThrust), Use(SpiralBlow, LanceCharge, BattleLitany), Use(ChaoticSpring, Geirskogul, HighJump), Use(WheelingThrust, MirageDive, LifeSurge),
                Use(Drakesbane, Nastrond, RiseOfTheDragon), Use(RaidenThrust, Nastrond), Use(LanceBarrage, Nastrond, Starcross), Use(HeavensThrust), Use(FangAndClaw),
                Use(Drakesbane, WyrmwindThrust),
            ],
            [
                Use(TrueThrust), Use(SpiralBlow, LanceCharge), Use(ChaoticSpring, Geirskogul, HighJump), Use(WheelingThrust, MirageDive, LifeSurge),
                Use(Drakesbane, Nastrond), Use(RaidenThrust, Nastrond), Use(LanceBarrage, Nastrond, Starcross), Use(HeavensThrust), Use(FangAndClaw),
                Use(Drakesbane, WyrmwindThrust),
            ],
        ],
        Loop:
        [
            [Use(RaidenThrust), Use(SpiralBlow), Use(ChaoticSpring), Use(WheelingThrust), Use(Drakesbane, WyrmwindThrust)],
            [Use(RaidenThrust), Use(LanceBarrage, HighJump), Use(HeavensThrust, MirageDive, LifeSurge), Use(FangAndClaw), Use(Drakesbane, WyrmwindThrust)],
        ],
        OnTheMove: [PiercingTalon, PiercingTalon]);

    private const uint TwinSnakes = 61, Demolish = 66, PerfectBalance = 69, DragonKick = 74, ForbiddenChakra = 3547, RiddleOfFire = 7395, Brotherhood = 7396,
        RiddleOfWind = 25766, RisingPhoenix = 25768, PhantomRush = 25769, LeapingOpo = 36945, RisingRaptor = 36946, PouncingCoeurl = 36947, ElixirBurst = 36948,
        WindsReply = 36949, FiresReply = 36950;

    private static readonly JobRotation Monk = new(1.95f, Melee,
        Opener: [],
        BurstEvery: 60f, Bursts:
        [
            [
                Use(DragonKick, PerfectBalance), Use(LeapingOpo, ForbiddenChakra), Use(DragonKick, Brotherhood, RiddleOfFire), Use(LeapingOpo, ForbiddenChakra),
                Use(PhantomRush, RiddleOfWind), Use(DragonKick, ForbiddenChakra), Use(FiresReply), Use(WindsReply), Use(LeapingOpo, PerfectBalance, ForbiddenChakra),
                Use(DragonKick), Use(LeapingOpo, ForbiddenChakra), Use(DragonKick), Use(ElixirBurst, ForbiddenChakra), Use(LeapingOpo),
            ],
            [
                Use(DragonKick, PerfectBalance), Use(LeapingOpo), Use(RisingRaptor, RiddleOfFire), Use(PouncingCoeurl), Use(RisingPhoenix, ForbiddenChakra),
                Use(DragonKick), Use(FiresReply), Use(LeapingOpo, ForbiddenChakra),
            ],
        ],
        Loop:
        [
            [Use(DragonKick), Use(TwinSnakes), Use(Demolish)],
            [Use(LeapingOpo, ForbiddenChakra), Use(RisingRaptor), Use(PouncingCoeurl)],
            [Use(DragonKick), Use(TwinSnakes), Use(PouncingCoeurl)],
            [Use(LeapingOpo), Use(RisingRaptor), Use(Demolish, ForbiddenChakra)],
            [Use(DragonKick), Use(TwinSnakes), Use(PouncingCoeurl)],
            [Use(LeapingOpo, ForbiddenChakra), Use(RisingRaptor), Use(PouncingCoeurl)],
        ],
        OnTheMove: []);

    private const uint RagingStrikes = 101, Barrage = 107, MagesBallad = 114, ArmysPaeon = 116, BattleVoice = 118, EmpyrealArrow = 3558, WanderersMinuet = 3559,
        IronJaws = 3560, Sidewinder = 3562, PitchPerfect = 7404, CausticBite = 7406, Stormbite = 7407, RefulgentArrow = 7409, BurstShot = 16495, ApexArrow = 16496,
        BlastArrow = 25784, RadiantFinale = 25785, HeartbreakShot = 36975, ResonantArrow = 36976, RadiantEncore = 36977;

    private static readonly JobRotation Bard = new(2.5f, Ranged,
        Opener: [Use(Stormbite, HeartbreakShot), Use(CausticBite)],
        BurstEvery: 120f, Bursts:
        [
            [
                Use(RefulgentArrow, WanderersMinuet, RagingStrikes), Use(BurstShot, RadiantFinale, BattleVoice), Use(RadiantEncore, Barrage, EmpyrealArrow),
                Use(ResonantArrow, HeartbreakShot, PitchPerfect), Use(RefulgentArrow, Sidewinder), Use(ApexArrow, HeartbreakShot), Use(BlastArrow), Use(BurstShot, PitchPerfect),
            ],
        ],
        Loop:
        [
            [Use(BurstShot, EmpyrealArrow), Use(RefulgentArrow, HeartbreakShot), Use(BurstShot), Use(BurstShot)],
            [Use(BurstShot), Use(RefulgentArrow), Use(BurstShot, EmpyrealArrow), Use(BurstShot, HeartbreakShot)],
            [Use(IronJaws, MagesBallad), Use(BurstShot), Use(RefulgentArrow), Use(BurstShot, HeartbreakShot)],
            [Use(BurstShot, EmpyrealArrow), Use(BurstShot, HeartbreakShot), Use(RefulgentArrow), Use(BurstShot, Sidewinder)],
            [Use(ApexArrow, HeartbreakShot), Use(BlastArrow), Use(BurstShot, EmpyrealArrow), Use(RefulgentArrow)],
            [Use(BurstShot, HeartbreakShot), Use(BurstShot), Use(RefulgentArrow), Use(BurstShot, EmpyrealArrow)],
            [Use(IronJaws, ArmysPaeon), Use(BurstShot), Use(RefulgentArrow), Use(BurstShot, HeartbreakShot)],
            [Use(BurstShot, EmpyrealArrow), Use(BurstShot), Use(RefulgentArrow, HeartbreakShot), Use(BurstShot)],
        ],
        OnTheMove: []);

    private const uint FireIii = 152, BlizzardIii = 154, Manafont = 158, BlizzardIv = 3576, FireIv = 3577, Triplecast = 7421, Despair = 16505, Xenoglossy = 16507,
        Amplifier = 25796, Paradox = 25797, HighThunder = 36986, FlareStar = 36989;

    private static readonly RotationStep[] AstralFire =
    [
        Halved(FireIii), Use(FireIv), Use(FireIv), Use(FireIv), Instantly(Paradox), Use(FireIv), Use(FireIv), Use(FireIv), Use(FlareStar), Instantly(Despair),
    ];

    private static readonly JobRotation BlackMage = new(2.4f, Ranged,
        Opener: [Use(FireIii), Use(HighThunder)],
        BurstEvery: 120f, Bursts:
        [
            [
                Use(Xenoglossy, Amplifier, Triplecast), Instantly(FireIv), Instantly(FireIv), Instantly(FireIv), Use(FireIv), Use(FireIv), Use(FireIv), Use(FlareStar),
                Instantly(Despair, Manafont), Use(FireIv), Use(FireIv), Use(FireIv), Use(FlareStar), Instantly(Despair),
            ],
        ],
        Loop:
        [
            [Halved(BlizzardIii), Use(BlizzardIv), Instantly(Paradox), Use(HighThunder)],
            AstralFire,
            [Halved(BlizzardIii), Use(BlizzardIv), Instantly(Paradox), Use(Xenoglossy)],
            AstralFire,
        ],
        OnTheMove: [Xenoglossy, Paradox]);

    // Last, so that everything it lists is there.
    private static readonly Dictionary<JobId, JobRotation> Jobs = new()
    {
        [JobId.Warrior] = Warrior,
        [JobId.Paladin] = Paladin,
        [JobId.WhiteMage] = WhiteMage,
        [JobId.Scholar] = Scholar,
        [JobId.Dragoon] = Dragoon,
        [JobId.Monk] = Monk,
        [JobId.Bard] = Bard,
        [JobId.BlackMage] = BlackMage,
    };
}
