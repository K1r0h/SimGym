using System;
using System.Numerics;
using AnoMech.Windows.Menu;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;

namespace AnoMech.Windows.Native;

// A window of our own. The library swallows what OnSetup throws, so it is kept in SetupError.
internal abstract unsafe class WindowAddon : NativeAddon
{
    // From the end of a clean setup until the game frees the window.
    public bool Ready { get; private set; }
    public Exception? SetupError { get; private set; }
    public bool Exists => InternalAddon is not null;

    // Null while closed.
    public WindowBounds? Bounds
        => InternalAddon is null ? null : new(new Vector2(InternalAddon->X, InternalAddon->Y), Size * InternalAddon->Scale);

    protected sealed override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        try
        {
            Reset();
            SetupError = null;
            Build();
            Ready = true;
        }
        catch (Exception e)
        {
            SetupError = e;
        }
    }

    protected sealed override void OnFinalize(AtkUnitBase* addon) => Reset();

    private void Reset()
    {
        Ready = false;
        Forget();
    }

    // Makes every node; after that they are only changed. The game frees them with the window.
    protected abstract void Build();

    // Drops what belonged to the last window's nodes.
    protected abstract void Forget();
}
