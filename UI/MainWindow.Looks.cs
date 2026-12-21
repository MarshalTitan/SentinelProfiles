using Dalamud.Bindings.ImGui;
using SentinelCore.UI;
using SentinelProfiles.Models;

namespace SentinelProfiles.UI;

public sealed partial class MainWindow
{
    private sealed class SavedLabel
    {
        private string? previous;
        private string caption = "No saved theme";

        public string Read(string? json)
        {
            if (ReferenceEquals(previous, json)) return caption;
            previous = json;
            return caption = string.IsNullOrEmpty(json) ? "No saved theme" :
                ThemeSpec.TryImport(json, out var spec) ? spec.Name : "Invalid theme";
        }
    }

    private readonly SavedLabel profileLabel = new(), characterLabel = new();

    private void DrawSavedAppearances()
    {
        ImGui.Spacing();
        if (!ImGui.CollapsingHeader("Profile and character themes")) return;
        ImGui.TextWrapped("Save the current Profiles theme. Restoring it applies to all Sentinel plugins and clears individual Hub overrides. Without Hub, only loaded plugins receive it.");
        if (Appearance.Managed) ImGui.TextWrapped($"Current theme · {Appearance.Caption}");

        ImGui.BeginDisabled(coordinator.IsBusy);
        try
        {
            if (profiles.SelectedProfile is { } selected)
            {
                ImGui.Separator();
                ImGui.TextWrapped($"When {selected.Name} applies successfully");
                DrawLookActions(selected, profileLabel);
            }
            else ImGui.TextDisabled("Select a profile to save its appearance.");

            ImGui.Separator();
            if (looks.LoggedIn)
            {
                ImGui.TextWrapped("When this character logs in or Profiles loads");
                DrawLookActions(null, characterLabel);
            }
            else ImGui.TextDisabled("Log in to save a character appearance.");
        }
        finally
        {
            ImGui.EndDisabled();
        }
        if (looks.Feedback.Length > 0) ImGui.TextWrapped(looks.Feedback);
        ImGui.Spacing();
    }

    private void DrawLookActions(PluginProfile? profile, SavedLabel label)
    {
        var json = profile == null ? looks.Character : profile.AppearanceJson;
        ImGui.PushID(profile == null ? "CharacterTheme" : "ProfileTheme");
        try
        {
            ImGui.TextUnformatted(label.Read(json));
            if (ImGui.Button("Save current"))
            {
                var current = Appearance.Capture(configuration.Theme);
                if (ThemeSpec.TryImport(current, out var theme))
                {
                    SaveLook(profile, current);
                    looks.Feedback = $"Saved {theme.Name}.";
                }
                else looks.Feedback = "The current theme could not be saved.";
            }
            if (string.IsNullOrEmpty(json)) return;
            var remaining = ImGui.GetContentRegionAvail().X;
            var padding = ImGui.GetStyle().FramePadding.X * 2 + ImGui.GetStyle().ItemSpacing.X;
            var required = ImGui.GetItemRectSize().X + ImGui.CalcTextSize("Restore").X +
                ImGui.CalcTextSize("Forget").X + padding * 2;
            if (remaining >= required) ImGui.SameLine();
            if (ImGui.Button("Restore")) looks.Request(json);
            if (remaining >= required) ImGui.SameLine();
            if (ImGui.Button("Forget"))
            {
                SaveLook(profile, null);
                looks.Feedback = "Saved theme removed. The active theme is unchanged.";
            }
        }
        finally
        {
            ImGui.PopID();
        }
    }

    private void SaveLook(PluginProfile? profile, string? json)
    {
        if (profile == null) looks.SetCharacter(json);
        else profile.AppearanceJson = json;
        saveConfiguration();
    }
}
