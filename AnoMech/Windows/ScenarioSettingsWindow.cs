using System.Numerics;
using AnoMech.Scenarios;
using AnoMech.Windows.Menu;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// The selected scenario's own settings, for the game-style menu, which can't draw them.
internal sealed class ScenarioSettingsWindow : Window
{
    private readonly MainWindow mainWindow;
    private readonly MenuModel model;

    public ScenarioSettingsWindow(MainWindow mainWindow, MenuModel model)
        : base("Scenario settings###AnoMechScenarioSettings", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.mainWindow = mainWindow;
        this.model = model;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(300, 60), MaximumSize = new Vector2(float.MaxValue, float.MaxValue) };
    }

    public override void PreDraw()
        => WindowName = $"{(model.Scenario is { } scenario ? $"{scenario.DisplayName()} settings" : "Scenario settings")}###AnoMechScenarioSettings";

    public override void Draw() => mainWindow.DrawScenarioSettings();
}
