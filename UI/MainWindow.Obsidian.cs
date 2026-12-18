using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using SentinelCore.UI;

namespace SentinelProfiles.UI;

public sealed partial class MainWindow
{
    private static readonly ObsidianPage[] Pages =
    [
        new((int)ModernPage.Profiles, "Profiles", ObsidianIcon.Layers),
        new((int)ModernPage.Appearance, "Appearance", ObsidianIcon.Brush),
    ];

    private readonly Action<int> selectObsidianPage;
    private readonly Action<ObsidianCanvas> drawObsidianPage;
    private readonly ObsidianSignal[] footer = new ObsidianSignal[1];
    internal ObsidianFonts Fonts { get; }
    private ObsidianStyle.Scope obsidianStyle;
    private bool obsidian;
    private static float UiScale => ObsidianStyle.Active ? ObsidianStyle.Scale : ImGuiHelpers.GlobalScale;

    private void SelectObsidianPage(int id) => modernPage = (ModernPage)id;

    private void DrawObsidianShell()
    {
        modernFrameWindowSize = ImGui.GetWindowSize();
        modernShellState.Motion.BeginFrame(ImGui.GetIO().DeltaTime,
            pluginInterface.UiBuilder.ShouldUseReducedMotion || configuration.Design.ReducedMotion);
        var status = GetModernStatusPill();
        var color = status.Tone switch
        {
            SentinelModernPillTone.Ready or SentinelModernPillTone.Running or SentinelModernPillTone.Enabled => Obsidian.Mint,
            SentinelModernPillTone.Error => Obsidian.Danger,
            SentinelModernPillTone.Warning => Obsidian.Gold,
            _ => Obsidian.Silver,
        };
        footer[0] = new(status.Text, color, status.Tooltip);
        ObsidianWindow.Draw("Sentinel Profiles", ImGuiHelpers.GlobalScale, configuration.Design,
            Opacity, configuration.ModernWindowCollapsed, requestModernCollapse, requestModernClose,
            status.Text, Pages, (int)modernPage, selectObsidianPage, footer, drawObsidianPage);
    }

    private void DrawObsidianSettings()
    {
        var design = configuration.Design;
        ImGui.Spacing();
        design.DrawTextSize(saveConfiguration);
        var rail = design.IconRail;
        if (SentinelModernSwitch.Draw("icons", "Icons only in sidebar", ref rail, modernShellState.Motion, UiScale))
        {
            design.IconRail = rail;
            saveConfiguration();
        }

        var reduced = design.ReducedMotion;
        if (SentinelModernSwitch.Draw("motion", "Reduced motion", ref reduced, modernShellState.Motion, UiScale))
        {
            design.ReducedMotion = reduced;
            saveConfiguration();
        }
    }

    private void DrawObsidianPage(ObsidianCanvas c)
    {
        c.Text(GetModernContextLabel(), 4, 43, 36, c.Width - 10, bold: true);
        var body = c.At(2, 84, c.Width - 4, c.Height - 92);
        if (modernPage == ModernPage.Appearance)
        {
            var visible = BeginPanel(body, "##Appearance", "Window settings", ObsidianIcon.Tune);
            try
            {
                if (visible)
                    DrawAppearanceControls();
            }
            finally
            {
                ImGui.EndChild();
            }
            return;
        }

        // Keep both panes scrollable so long lists cannot push the actions out of reach.
        var width = MathF.Min(282, body.Width * .36f);
        var sidebar = body.At(0, 0, width, body.Height);
        var listVisible = BeginPanel(sidebar, "##Library", "Saved", ObsidianIcon.Layers);
        try
        {
            if (listVisible)
                DrawModernProfileNavigation();
        }
        finally
        {
            ImGui.EndChild();
        }

        var profile = profiles.SelectedProfile;
        var editor = body.At(width + 16, 0, body.Width - width - 16, body.Height);
        var editorVisible = BeginPanel(editor, "##Editor", profile?.Name ?? "Get started", ObsidianIcon.Tune);
        try
        {
            if (!editorVisible)
                return;
            if (profile == null)
            {
                ImGui.TextWrapped("Choose New Profile to begin. A blank profile leaves every plugin alone.");
                DrawApplyFeedback(true);
                return;
            }

            ImGui.TextWrapped($"{profile.PluginStates.Count} managed rule(s). Changes take effect when you apply this profile.");
            ImGui.Spacing();
            DrawApplyFeedback(true);
            DrawEditorPane(true);
        }
        finally
        {
            ImGui.EndChild();
        }
    }

    private void DrawObsidianEditorControls()
    {
        var width = ImGui.GetContentRegionAvail().X;
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var inline = width >= 415 * UiScale;
        var fieldWidth = inline ? (width - spacing) * .5f : width;

        ImGui.PushID("Search");
        ImGui.SetNextItemWidth(fieldWidth);
        DrawModernSearchControl();
        ImGui.PopID();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Search by display name or internal plugin name.");

        if (inline) ImGui.SameLine();
        ImGui.PushID("Filter");
        ImGui.SetNextItemWidth(fieldWidth);
        DrawModernFilterControl();
        ImGui.PopID();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Show all plugins or focus on one desired state.");

        var names = configuration.ShowInternalNames;
        if (ObsidianStyle.Checkbox("Internal names", ref names))
        {
            configuration.ShowInternalNames = names;
            saveConfiguration();
        }
    }

    private static bool BeginPanel(ObsidianCanvas panel, string id, string title, ObsidianIcon icon)
    {
        panel.Card(title, icon);
        panel.Cursor(16, 76);
        var size = new Vector2(panel.Width - 32, panel.Height - 90) * panel.Scale;
        return ImGui.BeginChild(id, Vector2.Max(size, Vector2.One));
    }
}
