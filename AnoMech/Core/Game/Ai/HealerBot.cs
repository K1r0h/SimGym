using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Ai;

// Reactive bot healing for WHM/AST/SCH/SGE when party HP drops.
// Simplification: bots do not model MP, Lilies, Aetherflow, or Addersgall regeneration;
// SGE's Druochole and Ixochole share a flat charge cap per run.
public sealed class HealerBot(SimWorld world)
{
    private const float ReactionDelay = 0.4f;
    private const float GcdCooldown = 2.5f;
    private const float OgcdLock = 0.8f;
    private const float HealThreshold = 0.85f;
    private const float UrgentThreshold = 0.65f;
    private const float EmergencyThreshold = 0.60f;
    private const float HealRange = 30f;
    private const float FairyRange = 20f;
    private const float OutOfRangeRetrySeconds = 1f;
    private const int MaxIdleRetries = 4;
    private const int AddersgallChargesPerRun = 3;

    // WHM
    private const uint CureII = 135;
    private const uint Tetragrammaton = 3570;
    private const uint Assize = 3571;
    private const uint DivineBenison = 7432;
    private const uint PlenaryIndulgence = 7433;
    private const uint AfflatusRapture = 16534;
    private const uint Aquaveil = 25861;
    private const uint MedicaIII = 37010;
    private const ushort DivineBenisonStatus = 1218;
    private const ushort ConfessionStatus = 1219;
    private const ushort AquaveilStatus = 2708;
    private const ushort MedicaIIIStatus = 3880;

    // AST
    private const uint Helios = 3600;
    private const uint BeneficII = 3610;
    private const uint EssentialDignity = 3614;
    private const uint CelestialOpposition = 16553;
    private const uint CelestialIntersection = 16556;
    private const uint Exaltation = 25873;
    private const uint SunSign = 37031;
    private const ushort IntersectionStatus = 1889;
    private const ushort ExaltationStatus = 2717;
    private const ushort SunSignStatus = 3896;

    // SCH
    private const uint Adloquium = 185;
    private const uint Lustrate = 189;
    private const uint Indomitability = 3583;
    private const uint WhisperingDawn = 16537;
    private const uint Consolation = 16546;
    private const uint Concitation = 37013;
    private const ushort WhisperingDawnStatus = 315;
    private const ushort AngelsWhisperStatus = 1874;
    private const ushort SeraphicVeilStatus = 1917;

    // SGE
    private const uint Diagnosis = 24284;
    private const uint Prognosis = 24286;
    private const uint Druochole = 24296;
    private const uint Kerachole = 24298;
    private const uint Ixochole = 24299;
    private const uint PhysisII = 24302;
    private const uint Taurochole = 24303;
    private const uint Holos = 24310;
    private const ushort KeracholeStatus = 2618;
    private const ushort PhysisIIStatus = 2620;
    private const ushort HolosStatus = 3003;

    private sealed class HealerState
    {
        public float NextGcdAt;
        public float NextOgcdAt;
        public readonly Dictionary<uint, float> ReadyAt = new();
        public int AddersgallCharges = AddersgallChargesPerRun;
    }

    private readonly Dictionary<PartyRole, HealerState> states = new();
    private bool plays;
    private bool subscribed;
    private bool reactionScheduled;
    private int generation;
    private int idleRetries;

    public bool Enabled { get; set; }

    // The bots press the fight's party mitigation too (BotMitigation).
    public bool Mitigates { get; set; } = true;

    // Hands off for the next seconds, for a mechanic that punishes pressing anything. They go on healing by themselves after it.
    public void HoldFor(float seconds)
    {
        if (!Active) return;
        heldUntil = world.Events.Elapsed + seconds;
        world.Events.AddLasting(Judging.None, seconds + 0.05f, () => ScheduleReaction(0.05f));
    }

    private float heldUntil = float.NegativeInfinity;

    internal static bool IsActing { get; private set; }

    private bool Active => plays && Enabled && world.Health.Active;

    internal void StartRun(bool plays)
    {
        Reset();
        this.plays = plays;
        if (!plays) return;
        DamageModel.Damaged += OnDamaged;
        subscribed = true;
    }

    internal void ClearRunState()
    {
        states.Clear();
        reactionScheduled = false;
        generation++;
        idleRetries = 0;
        heldUntil = float.NegativeInfinity;
    }

    internal void Reset()
    {
        if (subscribed)
        {
            DamageModel.Damaged -= OnDamaged;
            subscribed = false;
        }
        ClearRunState();
        Enabled = false;
        plays = false;
    }

    private void OnDamaged(SimCharacter target, int hpLoss)
    {
        if (!Active || hpLoss <= 0) return;
        if (target is not ISimPartyMember member || !ReferenceEquals(world.Party.Get(member.Role), target)) return;
        if (target.Health is not { Hp: > 0 } health) return;
        if (HpRatio(health) >= HealThreshold) return;
        ScheduleReaction(ReactionDelay);
    }

    // Reactive AddLasting with Judging.None so heals survive phase cuts without disturbing BotHabits
    // or keeping EventScheduler non-empty once everyone is healed back up.
    private void ScheduleReaction(float delay)
    {
        if (reactionScheduled) return;
        reactionScheduled = true;
        var gen = generation;
        world.Events.AddLasting(Judging.None, MathF.Max(0.05f, delay), () =>
        {
            if (gen != generation) return;
            React();
        });
    }

    private void React()
    {
        reactionScheduled = false;
        if (!Active) return;

        var now = world.Events.Elapsed;
        if (now < heldUntil) return;
        if (!AnyHurt())
        {
            idleRetries = 0;
            return;
        }

        var acted = false;
        var earliestReady = float.PositiveInfinity;
        var anyHealerAlive = false;

        foreach (var healer in BotHealers())
        {
            anyHealerAlive = true;
            var role = ((ISimPartyMember)healer).Role;
            var state = StateFor(role);
            var nextReady = MathF.Min(state.NextGcdAt, state.NextOgcdAt);
            if (now < nextReady)
            {
                earliestReady = MathF.Min(earliestReady, nextReady);
                continue;
            }
            try
            {
                if (TryAct(healer, state, now))
                {
                    acted = true;
                    earliestReady = MathF.Min(earliestReady, MathF.Min(state.NextGcdAt, state.NextOgcdAt));
                }
                else if (now < state.NextGcdAt)
                {
                    earliestReady = MathF.Min(earliestReady, state.NextGcdAt);
                }
            }
            catch (Exception e)
            {
                DiagnosticLog.Warn($"[HealerBot] {role} failed to heal: {e}");
            }
        }

        if (!anyHealerAlive || !AnyHurt())
        {
            idleRetries = 0;
            return;
        }

        if (acted)
        {
            idleRetries = 0;
            var wait = float.IsPositiveInfinity(earliestReady) ? OgcdLock : MathF.Max(0.1f, earliestReady - now);
            ScheduleReaction(wait);
        }
        else if (!float.IsPositiveInfinity(earliestReady) && earliestReady > now)
        {
            ScheduleReaction(earliestReady - now);
        }
        else if (++idleRetries <= MaxIdleRetries)
        {
            ScheduleReaction(OutOfRangeRetrySeconds);
        }
    }

    private bool TryAct(SimCharacter healer, HealerState state, float now)
    {
        if (healer is SimPartyNpc { CanAttack: false } || healer.ActionsLocked) return false;
        var hurt = HurtInRange(healer, HealRange);
        if (hurt.Count == 0) return false;

        var job = (JobId)((ISimPartyMember)healer).ClassJob;
        var lowest = hurt[0];
        var lowestRatio = HpRatio(lowest.Health!);
        var aoe = hurt.Count >= 2;

        if (now >= state.NextOgcdAt && TryOgcd(healer, state, job, lowest, lowestRatio, aoe, now))
            return true;
        if (now >= state.NextGcdAt && TryGcd(healer, state, job, lowest, aoe, now))
            return true;
        return false;
    }

    private bool TryOgcd(SimCharacter healer, HealerState state, JobId job, SimCharacter lowest, float lowestRatio, bool aoe, float now)
    {
        var urgent = lowestRatio < UrgentThreshold;
        var emergency = lowestRatio < EmergencyThreshold;

        if (aoe)
        {
            switch (job)
            {
                case JobId.WhiteMage:
                    if (UseOgcd(healer, state, Assize, healer, 40f, now)) return true;
                    if (urgent && !lowest.HasStatus(ConfessionStatus) && UseOgcd(healer, state, PlenaryIndulgence, healer, 60f, now)) return true;
                    break;
                case JobId.Astrologian:
                    if (UseOgcd(healer, state, CelestialOpposition, healer, 60f, now)) return true;
                    if (urgent && !lowest.HasStatus(SunSignStatus) && UseOgcd(healer, state, SunSign, healer, 120f, now)) return true;
                    break;
                case JobId.Scholar:
                    if (UseOgcd(healer, state, Indomitability, healer, 30f, now)) return true;
                    if (urgent && !lowest.HasStatus(WhisperingDawnStatus) && !lowest.HasStatus(AngelsWhisperStatus)
                        && Vector3.Distance(healer.Position, lowest.Position) <= FairyRange
                        && UseOgcd(healer, state, WhisperingDawn, healer, 60f, now)) return true;
                    if (urgent && !lowest.HasStatus(SeraphicVeilStatus) && UseOgcd(healer, state, Consolation, healer, 30f, now)) return true;
                    break;
                case JobId.Sage:
                    if (state.AddersgallCharges > 0 && UseOgcd(healer, state, Ixochole, healer, 30f, now, spendAddersgall: true)) return true;
                    if (urgent && !lowest.HasStatus(KeracholeStatus) && UseOgcd(healer, state, Kerachole, healer, 30f, now)) return true;
                    if (urgent && !lowest.HasStatus(HolosStatus) && UseOgcd(healer, state, Holos, healer, 120f, now)) return true;
                    if (urgent && !lowest.HasStatus(PhysisIIStatus) && UseOgcd(healer, state, PhysisII, healer, 60f, now)) return true;
                    break;
            }
            if (!emergency) return false;
        }

        return job switch
        {
            JobId.WhiteMage =>
                UseOgcd(healer, state, Tetragrammaton, lowest, 60f, now)
                || (urgent && !lowest.HasStatus(DivineBenisonStatus) && UseOgcd(healer, state, DivineBenison, lowest, 30f, now))
                || (urgent && !lowest.HasStatus(AquaveilStatus) && UseOgcd(healer, state, Aquaveil, lowest, 60f, now)),
            JobId.Astrologian =>
                UseOgcd(healer, state, EssentialDignity, lowest, 40f, now)
                || (urgent && !lowest.HasStatus(IntersectionStatus) && UseOgcd(healer, state, CelestialIntersection, lowest, 30f, now))
                || (urgent && !lowest.HasStatus(ExaltationStatus) && UseOgcd(healer, state, Exaltation, lowest, 60f, now)),
            JobId.Scholar =>
                UseOgcd(healer, state, Lustrate, lowest, 15f, now),
            JobId.Sage =>
                UseOgcd(healer, state, Taurochole, lowest, 45f, now)
                || (state.AddersgallCharges > 0 && UseOgcd(healer, state, Druochole, lowest, 15f, now, spendAddersgall: true)),
            _ => false,
        };
    }

    private bool TryGcd(SimCharacter healer, HealerState state, JobId job, SimCharacter lowest, bool aoe, float now)
    {
        var (actionId, target) = aoe
            ? job switch
            {
                JobId.WhiteMage => (lowest.HasStatus(MedicaIIIStatus) ? AfflatusRapture : MedicaIII, (SimCharacter)healer),
                JobId.Astrologian => (Helios, (SimCharacter)healer),
                JobId.Scholar => (Concitation, (SimCharacter)healer),
                JobId.Sage => (Prognosis, (SimCharacter)healer),
                _ => (0u, (SimCharacter)healer),
            }
            : job switch
            {
                JobId.WhiteMage => (CureII, lowest),
                JobId.Astrologian => (BeneficII, lowest),
                JobId.Scholar => (Adloquium, lowest),
                JobId.Sage => (Diagnosis, lowest),
                _ => (0u, lowest),
            };
        if (actionId == 0) return false;
        Press((ISimPartyMember)healer, actionId, target);
        state.NextGcdAt = now + GcdCooldown;
        state.NextOgcdAt = MathF.Max(state.NextOgcdAt, now + OgcdLock);
        return true;
    }

    private static bool UseOgcd(SimCharacter healer, HealerState state, uint actionId, SimCharacter target, float cooldown, float now, bool spendAddersgall = false)
    {
        if (now < state.ReadyAt.GetValueOrDefault(actionId)) return false;
        if (spendAddersgall) state.AddersgallCharges--;
        Press((ISimPartyMember)healer, actionId, target);
        state.ReadyAt[actionId] = now + cooldown;
        state.NextOgcdAt = now + OgcdLock;
        state.NextGcdAt = MathF.Max(state.NextGcdAt, now + OgcdLock);
        return true;
    }

    internal static void Press(ISimPartyMember healer, uint actionId, SimCharacter target)
    {
        IsActing = true;
        try
        {
            healer.UseAction(actionId, target);
        }
        finally
        {
            IsActing = false;
        }
    }

    private HealerState StateFor(PartyRole role)
    {
        if (!states.TryGetValue(role, out var state)) states[role] = state = new HealerState();
        return state;
    }

    private IEnumerable<SimCharacter> BotHealers()
    {
        foreach (var member in world.Party.ActiveMembers())
            if (member is ISimPartyMember { ClassJob: var job } && IsHealer(job) && world.Party.IsBotDriven(member)) yield return member;
    }

    private static bool IsHealer(byte classJob)
        => (JobId)classJob is JobId.WhiteMage or JobId.Astrologian or JobId.Scholar or JobId.Sage;

    private bool AnyHurt()
    {
        foreach (var member in world.Party.ActiveMembers())
            if (member.Health is { Hp: > 0 } health && HpRatio(health) < HealThreshold) return true;
        return false;
    }

    private List<SimCharacter> HurtInRange(SimCharacter healer, float range)
    {
        var hurt = new List<SimCharacter>();
        foreach (var member in world.Party.ActiveMembers())
        {
            if (member.Health is not { Hp: > 0 } health || HpRatio(health) >= HealThreshold) continue;
            if (Vector3.Distance(healer.Position, member.Position) > range + member.HitboxRadius) continue;
            hurt.Add(member);
        }
        hurt.Sort((a, b) =>
        {
            var cmp = HpRatio(a.Health!).CompareTo(HpRatio(b.Health!));
            if (cmp != 0) return cmp;
            var ra = a is ISimPartyMember ma ? (int)ma.Role : 0;
            var rb = b is ISimPartyMember mb ? (int)mb.Role : 0;
            return ra.CompareTo(rb);
        });
        return hurt;
    }

    private static float HpRatio(HealthState health) => health.MaxHp == 0 ? 1f : (float)health.Hp / health.MaxHp;
}
