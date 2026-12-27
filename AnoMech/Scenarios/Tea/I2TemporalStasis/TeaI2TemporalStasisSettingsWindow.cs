using AnoMech.Core.Game.Party;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Tea.I2TemporalStasis;

public sealed class TeaI2TemporalStasisSettingsWindow
{
    public TeaI2TemporalStasisStateOverrides Overrides { get; } = new();

    // Which seat the per-player rows are showing. UI state only; never broadcast.
    private PartyRole editingSeat = PartyRole.MainTank;

    private static readonly string[] SideLabels = ["Random", "West", "East"];
    private static readonly string[] DebuffLabels = ["Random", "Nothing", "Aggravated Assault", "House Arrest", "Restraining Order"];

    public void DrawPerPlayer()
    {
        if (ImGui.Button("Auto")) Overrides.Debuff.Clear();
        if (SettingsGrid.Begin("##teai2players"))
        {
            editingSeat = SettingsGrid.SeatRow("##teai2seat", editingSeat);
            DrawPlayerRows();
            SettingsGrid.ForcedRecapRow("Debuffs set:", Overrides.Debuff);
            SettingsGrid.End();
        }
        SettingsGrid.ConflictRows(Overrides.Validate());
    }

    private void DrawPlayerRows()
    {
        SettingsGrid.Row(PerRole.SeatsActive ? "Debuff:" : "Your debuff:");
        var index = Overrides.Debuff.Effective(editingSeat) is { } debuff ? (int)debuff + 1 : 0;
        SettingsGrid.ItemWidth(180);
        if (ImGui.Combo("##teai2debuff", ref index, DebuffLabels, DebuffLabels.Length))
            Overrides.Debuff.Set(editingSeat, index == 0 ? null : (StasisDebuff)(index - 1));
    }
}
