using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests;

// The real-damage model's arithmetic and its decisions: the profile's unmitigated number for an
// action and role, the target's reductions, and the shield buckets that soak the rest before HP.
public class DamageModelTests
{
    private const uint CyclonicBreakBait = 40145; // Tank 44,100, Healer 78,300, Dps 73,650
    private const uint ImageCyclonicBreak = 40330; // not in the profile
    private const ushort Rampart = 1191;       // 20%
    private const ushort DarkMind = 746;       // 20% magic, 10% physical
    private const ushort BlackestNight = 1178; // 25% of max HP

    private static readonly DamageType Magic = new(5, 7);
    private static readonly DamageType Physical = new(1, 7);

    [Test]
    public void ReductionsStackMultiplicatively()
    {
        var held = new[] { Mitigation.ByStatusId[Rampart], Mitigation.ByStatusId[DarkMind] };
        Assert.That(DamageModel.Reductions(held, Magic), Is.EqualTo(1f - 0.8f * 0.8f).Within(1e-5f));
        Assert.That(DamageModel.Reductions(held, Physical), Is.EqualTo(1f - 0.8f * 0.9f).Within(1e-5f));
    }

    [Test]
    public void ShieldsAndMaxHpAreNotReductions()
    {
        var held = new[] { Mitigation.ByStatusId[BlackestNight], new Mitigation(MaxHp: 0.20f) };
        Assert.That(DamageModel.Reductions(held, Magic), Is.Zero.Within(1e-5f));
    }

    [Test]
    public void AShieldBucketHoldsItsShareOfMaxHp()
    {
        Assert.That(DamageModel.AbsorbAmount(Mitigation.ByStatusId[BlackestNight], 100_000, tank: true), Is.EqualTo(25_000));
        Assert.That(DamageModel.AbsorbAmount(Mitigation.ByStatusId[Rampart], 100_000, tank: true), Is.Zero);
    }

    [Test]
    public void TheProfileNumberIsTheUnmitigatedHitForTheRole()
    {
        var action = new EnemyAction(CyclonicBreakBait);
        Assert.Multiple(() =>
        {
            Assert.That(FruP1Damage.Profile.Unmitigated(action.ActionId, PartyRoleKind.Tank, 1), Is.EqualTo(44_100));
            Assert.That(FruP1Damage.Profile.Unmitigated(action.ActionId, PartyRoleKind.Healer, 1), Is.EqualTo(78_300));
            Assert.That(FruP1Damage.Profile.Unmitigated(action.ActionId, PartyRoleKind.Dps, 1), Is.EqualTo(73_650));
        });
    }

    [Test]
    public void AnUnprofiledActionHasNoNumber()
    {
        Assert.That(FruP1Damage.Profile.Unmitigated(ImageCyclonicBreak, PartyRoleKind.Dps, 1), Is.Zero);
        Assert.That(FruP1Damage.Profile.Unmitigated(1, PartyRoleKind.Tank, 1), Is.Zero);
    }

    [Test]
    public void ASharedHitReadsItsHeadcount()
    {
        var sinsmoke = new EnemyAction(40147);
        Assert.Multiple(() =>
        {
            Assert.That(FruP1Damage.Profile.Unmitigated(sinsmoke.ActionId, PartyRoleKind.Dps, 4), Is.EqualTo(73_850));
            Assert.That(FruP1Damage.Profile.Unmitigated(sinsmoke.ActionId, PartyRoleKind.Dps, 8), Is.EqualTo(73_050));
            // A count the table never saw, or one it left empty, falls back to the action's own hit.
            Assert.That(FruP1Damage.Profile.Unmitigated(sinsmoke.ActionId, PartyRoleKind.Dps, 3), Is.EqualTo(80_050));
            Assert.That(FruP1Damage.Profile.Unmitigated(sinsmoke.ActionId, PartyRoleKind.Dps, 2), Is.EqualTo(80_050));
            Assert.That(FruP1Damage.Profile.Unmitigated(sinsmoke.ActionId, PartyRoleKind.Dps, 1), Is.EqualTo(80_050));
            Assert.That(FruP1Damage.Profile.Unmitigated(40156, PartyRoleKind.Dps, 4), Is.EqualTo(115_550),
                "FaithSinblaze at a real 4-player stack is not listed by count");
            Assert.That(FruP1Damage.Profile.Unmitigated(40156, PartyRoleKind.Dps, 3), Is.EqualTo(104_050));
        });
    }

    [Test]
    public void AGuaranteedBlockCutsTheHitLikeTheEffectiveCheck()
    {
        var bulwark = Mitigation.ByStatusId[77];
        Assert.Multiple(() =>
        {
            Assert.That(DamageModel.Reductions([bulwark], Physical), Is.EqualTo(0.20f).Within(1e-5f));
            Assert.That(DamageModel.Reductions([bulwark], Magic), Is.EqualTo(0.20f).Within(1e-5f));
            // Two blocks do not stack a second one.
            Assert.That(DamageModel.Reductions([bulwark, Mitigation.ByStatusId[1175]], Physical), Is.EqualTo(0.20f).Within(1e-5f));
            // A block stacks with a percentage reduction.
            Assert.That(DamageModel.Reductions([bulwark, Mitigation.ByStatusId[Rampart]], Physical), Is.EqualTo(1f - 0.8f * 0.8f).Within(1e-5f));
        });
    }

    [Test]
    public void TheRolesGroupTheEightSeats()
    {
        Assert.Multiple(() =>
        {
            Assert.That(DamageModel.RoleOf(PartyRole.MainTank), Is.EqualTo(PartyRoleKind.Tank));
            Assert.That(DamageModel.RoleOf(PartyRole.OffTank), Is.EqualTo(PartyRoleKind.Tank));
            Assert.That(DamageModel.RoleOf(PartyRole.RegenHealer), Is.EqualTo(PartyRoleKind.Healer));
            Assert.That(DamageModel.RoleOf(PartyRole.ShieldHealer), Is.EqualTo(PartyRoleKind.Healer));
            Assert.That(DamageModel.RoleOf(PartyRole.MeleeDpsA), Is.EqualTo(PartyRoleKind.Dps));
            Assert.That(DamageModel.RoleOf(PartyRole.CasterDps), Is.EqualTo(PartyRoleKind.Dps));
        });
    }

    [Test]
    public void ARuleKillIsNotProfiled()
    {
        Assert.That(DamageCheck.IsRuleKill(VulnSpec.None, Severity.Lethal, null), Is.True);
        Assert.That(DamageCheck.IsRuleKill(VulnSpec.None, Severity.InstantDeath, null), Is.True);
        Assert.That(DamageCheck.IsRuleKill(VulnSpec.None, Severity.TankBuster, null), Is.True);
        Assert.That(DamageCheck.IsRuleKill(VulnSpec.None, Severity.Normal, null), Is.False);
        Assert.That(DamageCheck.IsRuleKill(EnemyActionEffects.VulnerableTo(2940, requiredMitigation: 0.5f), Severity.Normal, null), Is.True);
        Assert.That(DamageCheck.IsRuleKill(EnemyActionEffects.VulnerableTo(2940), Severity.Normal, null), Is.False, "a bare vuln is no threshold");
        Assert.That(DamageCheck.IsRuleKill(VulnSpec.None, Severity.Normal.MinMit(0.1f), null), Is.True, "a severity threshold is a rule kill");
    }
}
