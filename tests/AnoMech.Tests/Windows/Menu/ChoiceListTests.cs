using AnoMech.Windows.Native;

namespace AnoMech.Tests.Windows;

// A list keeps the number of rows it was made with: a fight with another number of choices gets a list of its own.
public class ChoiceListTests
{
    [TestCase(0, 1)]
    [TestCase(5, 5)]
    [TestCase(6, 6)]
    [TestCase(8, 8)]
    [TestCase(30, 8)]
    public void AListHasARowPerChoiceUpToEight(int choices, int rows) => Assert.That(ChoiceListNode.RowsOf(choices), Is.EqualTo(rows));
}
