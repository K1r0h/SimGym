using System.Numerics;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class WindowPlacementTests
{
    private static readonly Vector2 Screen = new(1920, 1080);
    private static readonly Vector2 Size = new(482, 640);
    private static readonly WindowBounds Main = new(new Vector2(719, 191), new Vector2(482, 698));

    private static Vector2 Place(WindowBounds? main, Vector2? remembered = null, params WindowBounds[] others) => WindowPlacement.Of(Size, Screen, remembered, main, others);

    [Test]
    public void TheFirstGoesRightOfTheMenuAndTheSecondLeft()
    {
        var first = Place(Main);
        Assert.That(first, Is.EqualTo(new Vector2(1205, 191)));
        Assert.That(Place(Main, null, new WindowBounds(first, Size)), Is.EqualTo(new Vector2(233, 191)));
    }

    [Test]
    public void AtTheScreensEdgeItGoesToTheOtherSide()
        => Assert.That(Place(Main with { At = new(1430, 500) }), Is.EqualTo(new Vector2(944, 440)));

    [Test]
    public void WhereThePlayerLeftItCountsUnlessItHidesTheMenu()
    {
        Assert.That(Place(Main, new Vector2(30, 40)), Is.EqualTo(new Vector2(30, 40)));
        Assert.That(Place(Main, new Vector2(700, 300)), Is.EqualTo(new Vector2(1205, 191)));
        Assert.That(Place(null, new Vector2(700, 300)), Is.EqualTo(new Vector2(700, 300)));
    }

    [Test]
    public void WithoutTheMenuItOpensInTheMiddle() => Assert.That(Place(null), Is.EqualTo(new Vector2(719, 220)));

    [Test]
    public void OnASmallScreenItStaysOnIt()
    {
        var at = WindowPlacement.Of(Size, new Vector2(800, 700), null, new WindowBounds(new Vector2(300, 0), new Vector2(482, 698)), []);
        Assert.That(at, Is.EqualTo(new Vector2(0, 0)));
    }
}
