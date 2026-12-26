using System.Linq;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios;

// Draws a described scenario's settings with ImGui: one fold per mechanic when there are several.
internal static class SettingsPanel
{
    private const int MaxRadios = 5;

    public static void Draw(ScenarioSettings settings)
    {
        if (ImGui.Button($"Reset all ({settings.ForcedCount} forced)###resetall")) settings.Reset();
        foreach (var page in settings.Pages)
        {
            var sections = page.Shown.GroupBy(setting => setting.Section).ToList();
            foreach (var section in sections)
            {
                if (sections.Count > 1 && !ImGui.TreeNode($"{section.Key}##section")) continue;
                ImGui.PushID($"{page.Name}/{section.Key}");
                if (SettingsGrid.Begin("##settings"))
                {
                    if (sections.Count == 1) SettingsGrid.FightOnlyNote();
                    foreach (var setting in section) Row(setting);
                    SettingsGrid.End();
                }
                ImGui.PopID();
                if (sections.Count > 1) ImGui.TreePop();
            }
        }
    }

    private static void Row(ScenarioSetting setting)
    {
        SettingsGrid.Row($"{setting.Heading}:");
        var selected = setting.Selected;
        if (setting.Choices.Count > MaxRadios)
        {
            SettingsGrid.ItemWidth(140);
            if (ImGui.Combo($"##{setting.Heading}", ref selected, setting.Choices.ToArray(), setting.Choices.Count)) setting.Selected = selected;
            return;
        }
        for (var i = 0; i < setting.Choices.Count; i++)
        {
            if (i > 0) ImGui.SameLine();
            if (ImGui.RadioButton($"{setting.Choices[i]}##{setting.Heading}", selected == i)) setting.Selected = i;
        }
    }
}
