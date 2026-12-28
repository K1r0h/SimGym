using System;
using AnoMech.Windows.Menu;

namespace AnoMech.Windows.Native;

internal sealed class NativeMenu : NativeWindow, INativeMenu
{
    private readonly MenuModel model;
    private readonly Func<MenuFacts> facts;
    private readonly Action shrink;
    private readonly NativeMenuAddon addon;

    public NativeMenu(MenuModel model, MenuActions actions, Func<MenuFacts> facts, Action shrink) : base("NativeMenu")
    {
        this.model = model;
        this.facts = facts;
        this.shrink = shrink;
        addon = new NativeMenuAddon(model, actions, Queue) { InternalName = "SimGymMenu", Title = "SimGym", Subtitle = "" };
    }

    protected override WindowAddon Addon => addon;

    public void ShrinkOnReopen() => shrink();

    // It may have closed small.
    protected override void BeforeOpen() => addon.Size = NativeMenuAddon.FullSize;

    protected override void Update()
    {
        model.Reconcile(inSession: false, guest: false);
        addon.TakeSeconds();
        var now = facts();
        addon.Show(MenuView.Of(model, now), now.InInstance);
    }
}
