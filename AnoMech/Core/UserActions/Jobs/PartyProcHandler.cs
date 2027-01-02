using System;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// What fills a gauge by chance or by the party's doing: Monk's Chakra from critical weaponskills and from Brotherhood, Dancer's
// Esprit from the dance partner and under Technical Finish. Runs before JobActionHandler, which takes the form the hit was made in.
internal sealed unsafe class PartyProcHandler : IUserActionHandler
{
    private const ushort MeditativeBrotherhood = 1182, StandardFinishPartner = 2105, TechnicalFinish = 1822;
    private const ushort PerfectBalance = 110, OpoOpoForm = 107, FormlessFist = 2513;
    private const uint Bootshine = 53, LeapingOpo = 36945, SixSidedStar = 16476;
    private const uint Weaponskill = 3;
    private const int DeepMeditation = 38, DeepMeditationII = 74, EnhancedBrotherhood = 88, Esprit = 76;
    private const int EspritFromParty = 10;

    // The job guide gives Brotherhood's; Esprit's differs by job and averages the same (The Balance).
    internal const float PartyChance = 0.2f;

    // The bots' attacks are only for show, so their weaponskills and spells are counted by the clock instead.
    private const float PartyGcd = 2.5f, GcdSpread = 0.2f;

    private readonly Random rng = new();
    private readonly float[] nextGcd = new float[8];

    public void OnScenarioStart()
    {
        for (var i = 0; i < nextGcd.Length; i++) nextGcd[i] = rng.NextSingle() * PartyGcd;
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Monk || Plugin.Game is not { Player: { } player } game) return;
        if (Natives.Data.Action(actionId)?.ActionCategory != Weaponskill) return;
        if (actionId == SixSidedStar) Write(JobActions.MnkChakra, -JobActions.MnkChakra.Max * 2);
        // Meditation and Form Shift hit nobody.
        if (ActionDamage.Of((uint)JobId.Monk, game.World.DutyLevel)?.Actions.ContainsKey(actionId) != true || !AnyoneToHit(game)) return;

        var critical = NumberRolls.TakeShown(actionId) ?? NumberRolls.IsCritical(CertainCritical(player, actionId));
        var opened = Opened(Level, actionId, critical, player.HasStatus(MeditativeBrotherhood), rng);
        if (opened > 0) Write(JobActions.MnkChakra, opened);
    }

    // UNVERIFIED: that a critical hit under Brotherhood opens one for each.
    internal static int Opened(int level, uint actionId, bool critical, bool brotherhood, Random rng)
    {
        var opened = 0;
        if (critical && actionId != SixSidedStar && level >= DeepMeditation && (level >= DeepMeditationII || rng.NextSingle() < 0.8f)) opened++;
        if (brotherhood && (level >= EnhancedBrotherhood || rng.NextSingle() < PartyChance)) opened++;
        return opened;
    }

    // Bootshine and Leaping Opo in opo-opo form.
    internal static bool CertainCritical(SimCharacter player, uint actionId)
        => actionId is Bootshine or LeapingOpo && (player.HasStatus(OpoOpoForm) || player.HasStatus(FormlessFist) || player.HasStatus(PerfectBalance));

    public void OnTick(float deltaSeconds)
    {
        var job = PlayerJob.Current;
        if (job is not (JobId.Monk or JobId.Dancer) || Plugin.Game is not { Player: { Dead: false } player } game) return;
        var procs = PartyProcs(game, player, job, deltaSeconds);
        if (procs == 0) return;
        if (job == JobId.Monk) Write(JobActions.MnkChakra, procs);
        else if (Level >= Esprit) Write(JobActions.DncEsprit, procs * EspritFromParty);
    }

    internal int PartyProcs(Game.Game game, SimCharacter player, JobId job, float deltaSeconds)
    {
        var hitting = AnyoneToHit(game);
        var procs = 0;
        for (var i = 0; i < nextGcd.Length; i++)
        {
            nextGcd[i] -= deltaSeconds;
            if (nextGcd[i] > 0f) continue;
            nextGcd[i] += PartyGcd + GcdSpread * (2f * rng.NextSingle() - 1f);
            if (!hitting || game.World.Party.Get(i) is not { } member || ReferenceEquals(member, player) || !member.IsAlive()) continue;
            if (Feeds(job, member) && rng.NextSingle() < PartyChance) procs++;
        }
        return procs;
    }

    private static bool Feeds(JobId job, SimCharacter member)
        => job == JobId.Monk ? member.HasStatus(MeditativeBrotherhood) : member.HasStatus(StandardFinishPartner) || member.HasStatus(TechnicalFinish);

    private static int Level => Plugin.ObjectTable.LocalPlayer?.Level ?? 0;

    private static bool AnyoneToHit(Game.Game game) => game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive && e.Targetable);

    private static void Write(ResourceGauge gauge, int amount)
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) gauge.Add(edit.Gauge, amount);
    }
}
