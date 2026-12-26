using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AnoMech.Windows.Menu;

public readonly record struct WindowBounds(Vector2 At, Vector2 Size)
{
    public bool Overlaps(WindowBounds other)
        => At.X < other.At.X + other.Size.X && other.At.X < At.X + Size.X && At.Y < other.At.Y + other.Size.Y && other.At.Y < At.Y + Size.Y;
}

public static class WindowPlacement
{
    private const float Gap = 4;

    // remembered: where the player left it, null for never opened. That spot counts unless it would hide the
    // main menu. Else it goes beside one of the open windows, clear of them all if the screen has the room.
    public static Vector2 Of(Vector2 size, Vector2 screen, Vector2? remembered, WindowBounds? main, IReadOnlyList<WindowBounds> others)
    {
        var onScreen = Vector2.Max(Vector2.Zero, screen - size);
        if (remembered is { } left && (main is not { } menu || !new WindowBounds(left, size).Overlaps(menu))) return Vector2.Clamp(left, Vector2.Zero, onScreen);

        var open = main is { } first ? others.Prepend(first).ToList() : others.ToList();
        if (open.Count == 0) return remembered ?? onScreen / 2;
        var spots = open
            .SelectMany(window => new[] { new Vector2(window.At.X + window.Size.X + Gap, window.At.Y), new Vector2(window.At.X - size.X - Gap, window.At.Y) })
            .Where(at => at.X >= 0 && at.X <= onScreen.X)
            .Select(at => new Vector2(at.X, Math.Clamp(at.Y, 0, onScreen.Y)))
            .ToList();
        foreach (var at in spots)
            if (!open.Any(new WindowBounds(at, size).Overlaps)) return at;
        // No room clear of everything: off the main menu at least, then in the corner that hides least of it.
        foreach (var at in spots)
            if (main is not { } shown || !new WindowBounds(at, size).Overlaps(shown)) return at;
        var beside = open[0];
        return new Vector2(beside.At.X + beside.Size.X / 2 > screen.X / 2 ? 0 : onScreen.X, Math.Clamp(beside.At.Y, 0, onScreen.Y));
    }
}
