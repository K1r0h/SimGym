using System.Numerics;
using AnoMech.BugReport;
using AnoMech.Windows.Menu;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// The bug report form beside the old menu.
internal sealed class ReportWindow : Window, IClassicWindow
{
    // Bytes, of which a character takes up to four; the form says when there are too many characters.
    private const int WhatBytes = Report.MaxWhat * 4;
    private const int ContactBytes = Report.MaxContact * 4;

    private readonly ReportForm form;

    public ReportWindow(ReportForm form) : base("Report a bug###SimGymReport", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)
    {
        this.form = form;
        var width = 460 * ImGuiHelpers.GlobalScale;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(width, 0), MaximumSize = new Vector2(width, float.MaxValue) };
    }

    public override void Draw()
    {
        if (form.Previewing) DrawPreview();
        else DrawForm();
    }

    private void DrawForm()
    {
        var wide = ImGui.GetContentRegionAvail().X;
        ImGui.TextDisabled("What happened");
        var what = form.What;
        if (ImGui.InputTextMultiline("##what", ref what, WhatBytes, new Vector2(wide, 160 * ImGuiHelpers.GlobalScale))) form.What = what;
        ImGui.TextDisabled("Contact (optional)");
        var contact = form.Contact;
        ImGui.SetNextItemWidth(wide);
        if (ImGui.InputTextWithHint("##contact", "Discord name if you want an answer", ref contact, ContactBytes)) form.Contact = contact;

        ImGui.Spacing();
        ImGui.TextDisabled("Sent along");
        foreach (var (name, value) in form.Facts) ImGui.TextWrapped($"{name}: {value}");
        if (form.HasNewerRun && ImGui.Button("Use my latest run")) form.UseLatestRun();

        ImGui.Spacing();
        ImGui.BeginDisabled(!form.HasRun);
        var log = form.IncludeLog && form.HasRun;
        if (ImGui.Checkbox("Include the log of my last run", ref log)) form.IncludeLog = log;
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("What the sim did during the run. Names, worlds, lobby codes, addresses and\nfolders are taken out before it is sent.");
        ImGui.SameLine();
        if (ImGui.Button("See what is sent")) form.Previewing = true;

        ImGui.Separator();
        foreach (var line in ReportForm.Promise) ImGui.TextWrapped(line);
        ImGui.TextWrapped(form.Line);
        if (form.HasMailbox)
        {
            ImGui.BeginDisabled(!form.CanSend);
            if (ImGui.Button($"{form.SendLabel}###send")) form.Send();
            ImGui.EndDisabled();
            ImGui.SameLine();
        }
        if (ImGui.Button("GitHub issues")) form.OpenIssues();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(ReportMailbox.IssuesPage);
        ImGui.SameLine();
        if (ImGui.Button("Log folder")) form.OpenFolder();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Where every run's full log is kept. Those can have names in them.");
    }

    private void DrawPreview()
    {
        if (ImGui.Button("Back")) form.Previewing = false;
        var lines = form.Preview;
        if (ImGui.BeginChild("##sent", new Vector2(0, 420 * ImGuiHelpers.GlobalScale), true, ImGuiWindowFlags.HorizontalScrollbar))
        {
            // Only the lines in sight are drawn.
            var height = ImGui.GetTextLineHeightWithSpacing();
            var first = System.Math.Clamp((int)(ImGui.GetScrollY() / height), 0, lines.Count);
            var last = System.Math.Min(lines.Count, first + (int)(ImGui.GetWindowHeight() / height) + 2);
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + first * height);
            for (var i = first; i < last; i++) ImGui.TextUnformatted(lines[i]);
            ImGui.Dummy(new Vector2(0, (lines.Count - last) * height));
        }
        ImGui.EndChild();
    }
}
