using System.Numerics;
using AnoMech.Windows.Menu;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// The selected scenario's own settings beside the game-style menu, when there is no game-style window for them.
internal sealed class ScenarioSettingsWindow : Window, IClassicWindow
{
    private readonly MainWindow mainWindow;

    public ScenarioSettingsWindow(MainWindow mainWindow)
        : base("Scenario settings###SimGymScenarioSettings", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.mainWindow = mainWindow;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(300, 60), MaximumSize = new Vector2(float.MaxValue, float.MaxValue) };
    }

    public override void Draw() => mainWindow.DrawScenarioSettings();
}
