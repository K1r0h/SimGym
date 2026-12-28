using System.Globalization;
using System.Linq;

namespace AnoMech.Windows.Menu;

// Tells what a number box that is only looked at now and then was set to.
public sealed class NumberWatch
{
    private bool typing;
    private int? last;

    // value: the box's own number, put within its limits as typing ends, or put back by Escape. text: what was typed
    // last. leaving: typing ends here, though the box is still active. Null while nothing new is settled, and after
    // text that is no number. A number that was already there on the first look is not the player's.
    public int? Look(bool active, string text, int value, int kept, bool leaving = false)
    {
        var typed = typing || active;
        var moved = last is { } before && value != before;
        typing = active && !leaving;
        last = value;
        if (typing || !active && !moved) return null;
        var now = typed ? NumberIn(text) : value;
        return now == kept ? null : now;
    }

    // Any whole number, however long.
    private static int? NumberIn(string text)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number
            : text.Length > 0 && text.All(char.IsAsciiDigit) ? int.MaxValue
            : null;
}
