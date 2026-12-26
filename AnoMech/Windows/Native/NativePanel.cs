using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Windows.Menu;

namespace AnoMech.Windows.Native;

// A settings window. `main` and `others` are the windows it opens beside.
internal sealed class NativePanel : NativeWindow
{
    private readonly Func<PanelView> view;
    private readonly PanelAddon addon;

    public NativePanel(string internalName, Func<PanelView> view, NativeWindow main, Func<IEnumerable<NativeWindow>> others) : base(internalName)
    {
        this.view = view;
        addon = new PanelAddon(Queue, () => (main.Bounds, others().Where(window => window != this).Select(window => window.Bounds).OfType<WindowBounds>().ToList()))
            { InternalName = internalName, Title = "SimGym", Subtitle = "" };
    }

    protected override WindowAddon Addon => addon;

    protected override void BeforeOpen()
    {
        var first = view();
        addon.Size = new Vector2(first.Width, first.Height);
    }

    protected override void Update() => addon.Show(view());
}
