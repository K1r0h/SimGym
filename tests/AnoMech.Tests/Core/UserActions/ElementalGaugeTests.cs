using AnoMech.Core.UserActions.Jobs;
using FFXIVClientStructs.FFXIV.Client.Game;
using static AnoMech.Core.UserActions.Jobs.ElementalGauge;

namespace AnoMech.Tests;

public class ElementalGaugeTests
{
    private const uint HighThunder = 36986, Xenoglossy = 16507, Instant = 7561;

    // One press and the stance, hearts, Astral Soul, Paradox marker and MP it leaves; Ticks: MP ticks before it.
    private readonly record struct Step(uint Action, int Stance, int Hearts, int Soul, bool Paradox, int Mana, int Ticks = 0, bool Free = false);

    private static ElementalGauge Play(ElementalGauge gauge, int level, params Step[] steps)
    {
        for (var i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            for (var k = 0; k < step.Ticks; k++) gauge = gauge.ManaTick(lucidDreaming: false);
            gauge = gauge.After(step.Action, level, step.Free, inCombat: true);
            Assert.That((gauge.Stance, gauge.Hearts, gauge.AstralSoul, gauge.Paradox, gauge.Mana),
                Is.EqualTo((step.Stance, step.Hearts, step.Soul, step.Paradox, step.Mana)), $"step {i}: {step.Action}");
        }
        return gauge;
    }

    private static ElementalGauge Press(ElementalGauge gauge, uint action, int level = 100, bool free = false, bool inCombat = true)
        => gauge.After(action, level, free, inCombat);

    private static ElementalGauge In(int stance, int hearts = 0, int mana = FullMana) => Fresh with { Stance = stance, Hearts = hearts, Mana = mana, NextPolyglot = 30f };

    [Test]
    public void OpenerAt100() => Play(Fresh, 100,
        new(FireIII, 3, 0, 0, false, 8000), new(HighThunder, 3, 0, 0, false, 8000), new(Amplifier, 3, 0, 0, false, 8000),
        new(FireIV, 3, 0, 1, false, 6400), new(FireIV, 3, 0, 2, false, 4800), new(FireIV, 3, 0, 3, false, 3200),
        new(FireIV, 3, 0, 4, false, 1600), new(FireIV, 3, 0, 5, false, 0), new(Manafont, 3, 3, 5, true, 10000),
        new(FireIV, 3, 2, 6, true, 9200), new(FlareStar, 3, 2, 0, true, 9200), new(FireIV, 3, 1, 1, true, 8400),
        new(FireIV, 3, 0, 2, true, 7600), new(FireIV, 3, 0, 3, true, 6000), new(FireIV, 3, 0, 4, true, 4400),
        new(FireIV, 3, 0, 5, true, 2800), new(FireIV, 3, 0, 6, true, 1200), new(FlareStar, 3, 0, 0, true, 1200),
        new(Despair, 3, 0, 0, true, 0), new(Transpose, -1, 0, 0, true, 0), new(UmbralSoul, -2, 1, 0, true, 2700, Ticks: 1));

    [Test]
    public void ACycleAt100HasTwoParadoxes() => Play(In(3) with { AstralSoul = 6, Mana = 1200 }, 100,
        new(FlareStar, 3, 0, 0, false, 1200), new(Despair, 3, 0, 0, false, 0),
        new(BlizzardIII, -3, 0, 0, true, 0), new(BlizzardIV, -3, 3, 0, true, 10000, Ticks: 1), new(ParadoxSpell, -3, 3, 0, false, 10000),
        new(Transpose, 1, 3, 0, true, 10000), new(FireIII, 3, 3, 0, true, 10000, Free: true),
        new(FireIV, 3, 2, 1, true, 9200), new(FireIV, 3, 1, 2, true, 8400), new(FireIV, 3, 0, 3, true, 7600), new(FireIV, 3, 0, 4, true, 6000),
        new(ParadoxSpell, 3, 0, 4, false, 4400), new(FireIV, 3, 0, 5, false, 2800), new(FireIV, 3, 0, 6, false, 1200),
        new(FlareStar, 3, 0, 0, false, 1200), new(Despair, 3, 0, 0, false, 0), new(Transpose, -1, 0, 0, true, 0));

    // The short ice phase: Transpose both ways, never at Umbral Ice III.
    [Test]
    public void TransposingBackEarlyGivesNoSecondParadox() => Play(In(3, mana: 0), 100,
        new(Transpose, -1, 0, 0, true, 0), new(BlizzardIV, -1, 3, 0, true, 2700, Ticks: 1), new(ParadoxSpell, -1, 3, 0, false, 2900, Ticks: 1),
        new(Transpose, 1, 3, 0, false, 2900), new(FireIII, 3, 3, 0, false, 2900, Free: true), new(FireIV, 3, 2, 1, false, 2100),
        new(FireIV, 3, 1, 2, false, 1300), new(Despair, 3, 1, 2, false, 0), new(Transpose, -1, 1, 0, true, 0));

    [Test]
    public void FlareLoop() => Play(In(-3, mana: 10000), 100,
        new(Freeze, -3, 3, 0, false, 10000), new(Transpose, 1, 3, 0, true, 10000), new(Flare, 3, 0, 3, true, 3400),
        new(Flare, 3, 0, 6, true, 0), new(FlareStar, 3, 0, 0, true, 0), new(Transpose, -1, 0, 0, true, 0));

    [Test]
    public void ACycleAt80HasNoParadoxAndNoAstralSoul() => Play(Fresh, 80,
        new(FireIII, 3, 0, 0, false, 8000), new(FireIV, 3, 0, 0, false, 6400), new(FireIV, 3, 0, 0, false, 4800),
        new(FireIV, 3, 0, 0, false, 3200), new(FireIV, 3, 0, 0, false, 1600), new(Despair, 3, 0, 0, false, 0),
        new(Manafont, 3, 3, 0, false, 10000), new(Fire, 3, 2, 0, false, 9200), new(Despair, 3, 2, 0, false, 0),
        new(BlizzardIII, -3, 2, 0, false, 0), new(BlizzardIV, -3, 3, 0, false, 10000), new(FireIII, 3, 3, 0, false, 10000),
        new(FireIV, 3, 2, 0, false, 9200), new(Flare, 3, 0, 0, false, 9200 - 6072), new(BlizzardII, -3, 0, 0, false, 3128));

    // A reported run: the second Transpose has to bring Paradox back, or the button stays Fire.
    [Test]
    public void ParadoxComesBackWhenSwitchingToFire()
    {
        var gauge = Fresh;
        foreach (var action in new[] { FireIII, HighThunder, Amplifier, Instant, FireIV, FireIV, FireIV, FireIV, FireIV, FireIV, FlareStar, Transpose })
            gauge = Press(gauge, action);
        Assert.That((gauge.Stance, gauge.Paradox), Is.EqualTo((-1, true)));
        foreach (var action in new[] { BlizzardIII, BlizzardIV, Xenoglossy, ParadoxSpell }) gauge = Press(gauge, action);
        Assert.That((gauge.Stance, gauge.Hearts, gauge.Paradox), Is.EqualTo((-3, 3, false)));
        gauge = Press(gauge, Transpose);
        Assert.That((gauge.Stance, gauge.Paradox), Is.EqualTo((1, true)));
        gauge = Press(gauge, ParadoxSpell);
        gauge = Press(gauge, Transpose);
        Assert.That((gauge.Stance, gauge.Paradox), Is.EqualTo((-1, false)), "Astral Fire I doesn't bring it");
    }

    [Test]
    public void ParadoxNeedsAllThreeHeartsAndLevel90()
    {
        Assert.That(Press(In(-3, hearts: 2), FireIII).Paradox, Is.False);
        Assert.That(Press(In(-3, hearts: 3), FireIII).Paradox, Is.True);
        Assert.That(Press(In(-3, hearts: 3), FireIII, 89).Paradox, Is.False);
        Assert.That(Press(In(2), BlizzardIII).Paradox, Is.False);
        Assert.That(Press(In(-3), BlizzardIV).Paradox, Is.False, "reaching three hearts isn't enough");
    }

    [Test]
    public void FireAndBlizzardOnlyTakeTheOtherAspectOff()
    {
        var gauge = Press(In(-3, hearts: 3), Fire);
        Assert.That((gauge.Stance, gauge.Hearts, gauge.Paradox, gauge.NextPolyglot, gauge.Enochian), Is.EqualTo((0, 0, false, 0f, false)));
        Assert.That(Press(In(3), Blizzard).Stance, Is.Zero);
        Assert.That(Press(Fresh, Fire).Stance, Is.EqualTo(1));
        Assert.That(Press(Fresh, Blizzard).Stance, Is.EqualTo(-1));
    }

    [TestCase(0, FireIII, true)]
    [TestCase(0, Blizzard, true)]
    [TestCase(3, Transpose, true)]
    [TestCase(-1, Transpose, true)]
    [TestCase(3, HighBlizzardII, true)]
    [TestCase(-3, HighFireII, true)]
    [TestCase(1, FireIII, false)]
    [TestCase(-1, BlizzardIII, false)]
    [TestCase(-3, Fire, false)]
    [TestCase(0, Transpose, false)]
    [TestCase(3, FireIV, false)]
    public void ThunderheadComesWithANewAspect(int stance, uint action, bool gained) => Assert.That(GainsAspect(stance, action), Is.EqualTo(gained));

    [TestCase(70, 1)]
    [TestCase(80, 2)]
    [TestCase(97, 2)]
    [TestCase(98, 3)]
    [TestCase(100, 3)]
    public void PolyglotEvery30SecondsThroughEveryStance(int level, int most)
    {
        var gauge = Press(Fresh, FireIII, level);
        Assert.That(gauge.NextPolyglot, Is.EqualTo(30f));
        gauge = Press(gauge.Passed(10f, level), BlizzardIII, level);
        gauge = Press(gauge.Passed(10f, level), BlizzardIV, level);
        Assert.That(gauge.NextPolyglot, Is.EqualTo(10f).Within(0.001f), "casts leave the timer alone");
        gauge = gauge.Passed(10f, level);
        Assert.That((gauge.Polyglot, gauge.NextPolyglot), Is.EqualTo((1, 30f)));
        for (var i = 1; i < 5; i++) gauge = gauge.Passed(30f, level);
        Assert.That(gauge.Polyglot, Is.EqualTo(most));
        Assert.That(gauge.Passed(12f, level).NextPolyglot, Is.EqualTo(18f).Within(0.001f), "it runs on at the most stacks");
        Assert.That(Press(gauge, Amplifier, level).Polyglot, Is.EqualTo(most));
        Assert.That(Press(gauge with { Polyglot = 0 }, Amplifier, level).Polyglot, Is.EqualTo(1));
    }

    [Test]
    public void NoPolyglotWithoutEnochian()
    {
        Assert.That(Fresh.Passed(100f, 100), Is.EqualTo(Fresh));
        var dropped = Press(In(3) with { Polyglot = 2, NextPolyglot = 3f }, Blizzard);
        Assert.That((dropped.Polyglot, dropped.NextPolyglot), Is.EqualTo((2, 0f)));
        Assert.That(Press(dropped, Blizzard).NextPolyglot, Is.EqualTo(30f));
    }

    [Test]
    public void AstralFireAndUmbralIceStayUp()
    {
        var fire = In(3) with { AstralSoul = 4, Paradox = true };
        for (var i = 0; i < 600; i++) fire = fire.Passed(0.5f, 100);
        Assert.That((fire.Stance, fire.AstralSoul, fire.Paradox), Is.EqualTo((3, 4, true)));
    }

    [Test]
    public void ManaComesBackOutsideAstralFire()
    {
        Assert.That(In(3, mana: 0).ManaTick(true).Mana, Is.Zero);
        Assert.That(In(-1, mana: 0).ManaTick(false).Mana, Is.EqualTo(200));
        Assert.That((Fresh with { Mana = 0 }).ManaTick(true).Mana, Is.EqualTo(750));
        Assert.That(In(-1, mana: 9900).ManaTick(true).Mana, Is.EqualTo(FullMana));
    }

    [Test]
    public void UmbralSoulOutOfCombatFillsEverything()
    {
        var gauge = Press(In(-1, mana: 0), UmbralSoul, inCombat: false);
        Assert.That((gauge.Stance, gauge.Hearts, gauge.Mana), Is.EqualTo((-3, 3, FullMana)));
    }

    // Whatever was pressed, nobody is left without a way to go on.
    [Test]
    public void ThereIsAlwaysAWayBackToFullMana([Values(80, 100)] int level)
    {
        uint[] actions = [Fire, FireII, HighFireII, FireIII, FireIV, Blizzard, BlizzardII, HighBlizzardII, BlizzardIII, BlizzardIV, Freeze, Flare, FlareStar,
            Despair, Scathe, UmbralSoul, Transpose, Manafont, ParadoxSpell, Amplifier, HighThunder];
        var rng = new Random(1);
        var gauge = Fresh;
        for (var i = 0; i < 20000; i++)
        {
            gauge = gauge.After(actions[rng.Next(actions.Length)], level, rng.Next(2) == 0, rng.Next(2) == 0).Passed(rng.NextSingle() * 40f, level);
            Assert.That(gauge.Mana, Is.InRange(0, FullMana));
            Assert.That(gauge.Stance, Is.InRange(-3, 3));
            Assert.That(gauge.Hearts, Is.InRange(0, 3));
            Assert.That(gauge.AstralSoul, Is.InRange(0, level == 100 ? 6 : 0));
            Assert.That(gauge.Polyglot, Is.InRange(0, MaxPolyglot(level)));
            Assert.That(gauge.NextPolyglot, gauge.Enochian ? Is.GreaterThan(0f).And.LessThanOrEqualTo(30f) : Is.Zero);
            var stuck = gauge with { Mana = 0 };
            if (stuck.Stance > 0) stuck = Press(stuck, Transpose, level);
            for (var k = 0; k < 50; k++) stuck = stuck.ManaTick(false);
            Assert.That(stuck.Mana, Is.EqualTo(FullMana));
        }
    }

    [Test]
    public unsafe void TheClientsGaugeCarriesIt()
    {
        JobGaugeManager gauge = default;
        var state = new ElementalGauge(-3, 2, 5, true, 3, 29.9995f, 4000);
        BlackMageStateHandler.Write(&gauge, state);
        Assert.That(gauge.BlackMage.EnochianTimer, Is.EqualTo(30000));
        Assert.That(gauge.BlackMage.EnochianActive, Is.True);
        Assert.That(BlackMageStateHandler.Read(&gauge, 29.9995f, 4000), Is.EqualTo(state));
        BlackMageStateHandler.Write(&gauge, default);
        Assert.That((gauge.BlackMage.EnochianActive, gauge.BlackMage.EnochianTimer, gauge.BlackMage.PolyglotStacks), Is.EqualTo((false, (short)0, (byte)0)));
    }
}
