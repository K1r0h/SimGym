using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class NumberWatchTests
{
    private const int Kept = 16;
    private NumberWatch watch = null!;

    [SetUp]
    public void SetUp() => watch = new NumberWatch();

    // As the game's box does it: digits only count, an empty box is 0, and the limits come last.
    private static int BoxAfter(string text)
        => (int)Math.Clamp(text.Where(char.IsAsciiDigit).Aggregate(0L, (sum, digit) => sum * 10 + digit - '0'), Configuration.MinCountdown, Configuration.MaxCountdown);

    [TestCase("25", 25)]
    [TestCase("5", 5)]
    [TestCase("30", 30)]
    [TestCase("3", 5)]
    [TestCase("0", 5)]
    [TestCase("-8", 5)]
    [TestCase("99", 30)]
    [TestCase("99999999999", 30)]
    [TestCase("16", Kept)]
    [TestCase("", Kept)]
    [TestCase("abc", Kept)]
    [TestCase("1a2", Kept)]
    [TestCase("7.5", Kept)]
    public void WhatIsTypedCountsOnceTypingEnds(string text, int expected)
    {
        Assert.That(watch.Look(true, "16", Kept, Kept), Is.Null);
        Assert.That(watch.Look(true, text, Kept, Kept), Is.Null, "still typing");
        var number = watch.Look(false, text, BoxAfter(text), Kept);
        Assert.That(number is { } typed ? Configuration.CountdownWithin(typed) : Kept, Is.EqualTo(expected));
    }

    [TestCase("8", 8)]
    [TestCase("99", 30)]
    [TestCase("", Kept)]
    public void AStartTakesWhatIsInTheBox(string text, int expected)
    {
        watch.Look(true, text, Kept, Kept);
        var number = watch.Look(true, text, Kept, Kept, leaving: true);
        Assert.That(number is { } typed ? Configuration.CountdownWithin(typed) : Kept, Is.EqualTo(expected));
    }

    [Test]
    public void EscapeKeepsTheOldNumber()
    {
        watch.Look(true, "25", Kept, Kept);
        Assert.That(watch.Look(false, "25", Kept, Kept), Is.Null);
    }

    [Test]
    public void ANewBoxChangesNothing()
        => Assert.That(watch.Look(false, "", 0, Kept), Is.Null);

    // Whatever was typed there before.
    [Test]
    public void TheArrowsCountAtOnce()
    {
        watch.Look(true, "", Kept, Kept);
        Assert.That(watch.Look(false, "", Configuration.MinCountdown, Kept), Is.Null);
        Assert.That(watch.Look(false, "", 17, Kept), Is.EqualTo(17));
        Assert.That(watch.Look(false, "", 17, 17), Is.Null);
    }
}
