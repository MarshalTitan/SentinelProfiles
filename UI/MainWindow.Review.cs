using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using SentinelCore.UI;
using SentinelProfiles.Core;
using SentinelProfiles.Models;
using SentinelProfiles.Services;

namespace SentinelProfiles.UI;

public sealed partial class MainWindow
{
    private PluginProfile? pendingReview;
    private PluginProfile? inverse;
    private long reviewedRevision;
    private bool undoReview;
    private Guid? comparison;
    private Guid? inspecting;
    private Action? requestedCapture;
    private string reviewNotice = "";
    private ulong reviewedCharacter;
    private ulong undoCharacter;
    private bool privateView = true;
    private long nextPrivacyRead;

    public void TickReview()
    {
        if (Environment.TickCount64 >= nextPrivacyRead)
        {
            nextPrivacyRead = Environment.TickCount64 + 2000;
            privateView = PlanningPort.Private(pluginInterface);
        }
        if (!Plugin.ClientState.IsLoggedIn || (Plugin.CurrentOwner != 0 && undoCharacter != Plugin.CurrentOwner))
            inverse = null;
        var capture = requestedCapture;
        requestedCapture = null;
        capture?.Invoke();
    }

    public void Preview(PluginProfile profile, bool undo = false)
    {
        if (coordinator.IsBusy) return;
        if (!undo) OpenProfile(profile.Id);
        else OpenAndExpand();
        inspecting = null;
        undoReview = undo;
        pendingReview = profile.Clone(profile.Name);
        pendingReview.Id = profile.Id;
        reviewedRevision = discovery.Revision;
        reviewedCharacter = Plugin.CurrentOwner;
        reviewNotice = "";
    }

    public void StartReviewRun()
    {
        pendingReview = null;
        inverse = null;
        reviewNotice = "";
    }

    public void EndReviewRun(PluginProfile? reverse, string note)
    {
        inverse = reverse;
        undoCharacter = Plugin.CurrentOwner;
        reviewNotice = note;
    }

    private bool DrawReview(PluginProfile profile)
    {
        if (reviewNotice.Length != 0) ImGui.TextWrapped(reviewNotice);
        if (pendingReview is { } expected && (undoReview || expected.Id == profile.Id))
        {
            DrawPreview(expected, profile);
            return true;
        }
        pendingReview = null;
        if (inspecting != profile.Id)
        {
            inspecting = null;
            ImGui.BeginDisabled(coordinator.IsBusy);
            if (ImGui.Button("Compare, layouts and history")) inspecting = profile.Id;
            ImGui.SameLine();
            if (ImGui.Button("Preview changes")) Preview(profile);
            ImGui.EndDisabled();
            return false;
        }

        if (ImGui.Button("Back to editor")) inspecting = null;
        ImGui.SameLine();
        if (ImGui.Button("Report Issue")) requestedCapture = () =>
            reviewNotice = PlanningPort.Report(pluginInterface, "SentinelProfiles")
                ? "Review the local report in Rewind." : "Rewind unavailable.";
        ImGui.BeginDisabled(coordinator.IsBusy);
        if (ImGui.Button("Preview changes")) Preview(profile);
        ImGui.SameLine();
        var undo = undoCharacter == Plugin.CurrentOwner && discovery.Available
            ? Review.Eligible(inverse, discovery.Snapshot) : null;
        ImGui.BeginDisabled(undo == null);
        if (ImGui.Button("Review undo") && undo != null) Preview(undo, true);
        ImGui.EndDisabled();
        ImGui.TextWrapped("Undo covers verified plugin switches from the latest run this session. It skips manual reversals and leaves layouts and themes unchanged.");

        var other = profiles.Find(comparison);
        if (ImGui.BeginCombo("Compare with", other == null ? "Live plugins" : Label(other)))
        {
            if (ImGui.Selectable("Live plugins", other == null)) comparison = null;
            foreach (var p in profiles.Profiles)
                if (p.Id != profile.Id && ImGui.Selectable($"{Label(p)}##{p.Id}", p.Id == comparison))
                    comparison = p.Id;
            ImGui.EndCombo();
        }
        if (other == profile) { comparison = null; other = null; }
        DrawComparison(profile, other);
        if (ImGui.CollapsingHeader("Associated layouts"))
        {
            ImGui.TextWrapped("Capture the current layout here. A successful reviewed apply restores each saved layout once. Leave an entry empty to preserve manual choices.");
            Association(profile, true);
            Association(profile, false);
            ImGui.TextWrapped("Optional appearance settings. Capture saves the active choices, without permission to activate Prism or share goal data.");
            ImGui.TextWrapped("HUD elements include appearance and renderer choices. Visibility, placement and native write permissions stay unchanged.");
            foreach(var (id,label,_) in AppearanceParts.Targets)
            {
                var attached=AppearanceParts.Get(profile,id)!=null;
                if(ImGui.Button((attached?"Replace ":"Capture ")+label))
                {
                    var owner=Plugin.CurrentOwner;
                    requestedCapture=()=>{
                        if(owner==0 || owner!=Plugin.CurrentOwner || profiles.SelectedProfile!=profile || coordinator.IsBusy ||
                            !Plugin.EditLook(profile,id,false))
                        {reviewNotice=label+" unavailable. Log in and check the provider.";return;}
                        reviewNotice=label+" captured.";
                        saveConfiguration();
                    };
                }
                if(attached && ImGui.SmallButton("Detach "+label))
                {
                    Plugin.EditLook(profile,id,true);
                    saveConfiguration();
                }
            }
            ImGui.TextWrapped("Theme associations are managed in Appearance.");
        }
        if (ImGui.CollapsingHeader("Snapshots"))
        {
            ImGui.TextWrapped("Keep up to 20 local copies of the selected profile, including rules, layouts and theme. For a snapshot of live plugin states use New Profile and Capture Current Setup.");
            if (ImGui.Button("Snapshot selected profile"))
            {
                var list = configuration.Snapshots;
                var name = $"{DateTime.Now:yyyy-MM-dd HH:mm} {profile.Name}";
                list.Insert(0, profile.Clone(name[..Math.Min(name.Length,64)]));
                if (list.Count > 20) list.RemoveRange(20, list.Count - 20);
                saveConfiguration();
                reviewNotice = "Saved a snapshot.";
            }
            DrawSnapshots();
        }
        ImGui.EndDisabled();
        if (ImGui.CollapsingHeader("Application history"))
        {
            if (configuration.ActivityLog.Count == 0) ImGui.TextDisabled("No recorded applications.");
            foreach (var entry in configuration.ActivityLog)
            {
                ImGui.Separator();
                ImGui.TextWrapped($"{entry.At.ToLocalTime():g} · {(privateView ? "Profile" : entry.Profile)} · {entry.Enabled} enabled · {entry.Disabled} disabled · {entry.Unchanged} unchanged · {entry.Failed} problems");
                if (entry.Layouts.Length > 0) ImGui.TextWrapped(entry.Layouts);
                if (entry.ProblemIds.Length > 0) ImGui.TextWrapped(string.Join(", ", entry.ProblemIds));
            }
        }
        return true;
    }

    private string Label(PluginProfile p) => privateView
        ? $"Profile {profiles.Profiles.TakeWhile(x => x.Id != p.Id).Count() + 1}" : p.Name;

    private void DrawSnapshots()
    {
        for (var i = 0; i < configuration.Snapshots.Count; i++)
        {
            var saved = configuration.Snapshots[i];
            ImGui.TextWrapped(privateView ? $"Snapshot {i+1}" : saved.Name);
            if (ImGui.Button($"Restore as new profile##snapshot{i}"))
            {
                OpenProfile(profiles.Duplicate(saved).Id);
                inspecting = null;
                pendingReview = null;
                return;
            }
        }
    }

    private void DrawPreview(PluginProfile expected, PluginProfile selected)
    {
        ImGui.TextWrapped(undoReview ? "Confirm undo of verified plugin switches" : "Preview before applying");
        var current = undoReview ? Review.Eligible(inverse, discovery.Snapshot) : selected;
        var stale = !discovery.Available || reviewedRevision != discovery.Revision ||
            reviewedCharacter != Plugin.CurrentOwner || !Review.Same(expected, current);
        if (stale)
        {
            ImGui.TextWrapped("Discovery unavailable or the configuration changed. Cancel and refresh the preview.");
        }
        else if (Review.HasManualChanges(expected, configuration.LastVerified, discovery.Snapshot))
            ImGui.TextWrapped("Some plugins changed since the last verified application. Confirming will override the manual changes shown below.");
        DrawComparison(expected, null);
        ImGui.TextWrapped("Only the listed managed plugin rules can change. Attached layouts, themes and HUD settings replace current choices after successful verification.");
        ImGui.BeginDisabled(stale || coordinator.IsBusy);
        if (ImGui.Button(undoReview ? "Confirm undo" : "Confirm and apply"))
        {
            discovery.RefreshNow();
            if (discovery.Available && reviewedRevision == discovery.Revision)
                applyProfile(expected, undoReview ? ApplyOrigin.Undo : ApplyOrigin.Reviewed);
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel")) pendingReview = null;
    }

    private void DrawComparison(PluginProfile a, PluginProfile? b)
    {
        static string Attachments(PluginProfile p) => string.Join(" · ",
            p.HubLayout == null ? "Hub unchanged" : "Dashboard and Quick Launch",
            p.HudLayout == null ? "HUD layout unchanged" : "HUD layout",
            p.AppearanceJson == null ? "Plugin theme unchanged" : "Theme preset") +
            string.Concat(AppearanceParts.Targets.Where(t=>AppearanceParts.Get(p,t.Id)!=null).Select(t=>" · "+t.Label));
        static string State(ProfilePluginState s) => s == ProfilePluginState.LeaveAlone ? "Leave alone" : s.ToString();
        ImGui.TextWrapped($"A · {Attachments(a)}");
        if (b != null) ImGui.TextWrapped($"B · {Attachments(b)}");
        if (!discovery.Available) ImGui.TextWrapped("Live plugin states unavailable.");
        var flags = ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg;
        if (!ImGui.BeginTable("reviewRows", b == null ? 4 : 5, flags, new Vector2(0, 210 * UiScale))) return;
        ImGui.TableSetupColumn("Plugin");
        ImGui.TableSetupColumn("Live");
        ImGui.TableSetupColumn("A");
        if (b != null) ImGui.TableSetupColumn("B");
        ImGui.TableSetupColumn("Effect of A");
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();
        foreach (var row in Review.Compare(a, b, discovery.Available ? discovery.Snapshot : [], safetyPolicy))
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn(); ImGui.TextWrapped(row.Id);
            ImGui.TableNextColumn(); ImGui.TextUnformatted(row.Live switch { true => "On", false => "Off", _ => "Unknown" });
            ImGui.TableNextColumn(); ImGui.TextWrapped(State(row.Left));
            if (b != null) { ImGui.TableNextColumn(); ImGui.TextWrapped(State(row.Right)); }
            var drift = row.Live is bool live && configuration.LastVerified.TryGetValue(row.Id, out var was) && was != live;
            ImGui.TableNextColumn(); ImGui.TextWrapped(drift ? "Manual change · " + row.Note : row.Note);
        }
        ImGui.EndTable();
    }

    private void Association(PluginProfile profile, bool hub)
    {
        var label = hub ? "Dashboard and Quick Launch" : "HUD";
        var id = hub ? "SentinelHub" : "SentinelHUD";
        var saved = hub ? profile.HubLayout : profile.HudLayout;
        if (ImGui.Button((saved == null ? "Capture " : "Replace ") + label))
        {
            var owner = Plugin.CurrentOwner;
            requestedCapture = () =>
            {
                if (owner == 0 || owner != Plugin.CurrentOwner || profiles.SelectedProfile != profile || coordinator.IsBusy)
                {
                    reviewNotice = "Log in and keep this profile selected to capture a layout.";
                    return;
                }
                try
                {
                    var response = pluginInterface.GetIpcSubscriber<string>($"Sentinel.{id}.LayoutCapture.v1").InvokeFunc();
                    if (response is { Length: >2 and <=32768 })
                    {
                        using var doc = JsonDocument.Parse(response);
                        if (doc.RootElement.ValueKind == JsonValueKind.Object)
                        {
                            if (hub) profile.HubLayout = response;
                            else profile.HudLayout = response;
                            saveConfiguration();
                            reviewNotice = $"{label} linked.";
                            return;
                        }
                    }
                }
                catch (Exception ex) { log.Warning("Layout capture for {Id} failed ({Failure}).", id, ex.GetType().Name); }
                reviewNotice = $"{label} unavailable. Check the plugin version and close the layout editor.";
            };
        }
        if (saved == null) return;
        ImGui.SameLine();
        if (ImGui.Button("Unlink##" + id))
        {
            if (hub) profile.HubLayout = null;
            else profile.HudLayout = null;
            saveConfiguration();
            reviewNotice = $"{label} unlinked.";
        }
    }
}
