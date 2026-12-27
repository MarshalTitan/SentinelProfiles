using SentinelCore.UI;
using SentinelProfiles.Models;
using SentinelProfiles.Core;
using SentinelProfiles.Services;

namespace SentinelProfiles;

public sealed partial class Plugin
{
    private readonly PlanningPort planning;
    private PluginProfile? applying;
    private ulong owner;
    internal static ulong CurrentOwner => ClientState.IsLoggedIn && PlayerState.IsLoaded ? PlayerState.ContentId : 0;

    private void FinishReviewRun(ProfileApplyResult result, ApplyOrigin origin)
    {
        var applied = applying;
        applying = null;
        if (applied == null || result.ProfileId != applied.Id) return;
        var undo = origin == ApplyOrigin.Undo;
        var sameOwner = CurrentOwner == owner;
        var successful = result.Succeeded && sameOwner;
        var details = new List<string>();
        var appearance = looks.Complete(result.ProfileId, successful);
        if (applied.AppearanceJson != null)
        {
            if (appearance != null)
            {
                RestoreAppearance(appearance);
                details.Add(looks.Feedback);
            }
            else details.Add("Theme skipped.");
        }
        RestoreAssociated("SentinelHub", "Dashboard and Quick Launch", applied.HubLayout);
        RestoreAssociated("SentinelHUD", "HUD", applied.HudLayout);
        // Apply the explicit tracker choice after restoring the broader HUD layout.
        details.AddRange(AppearanceParts.Restore(applied,successful && owner!=0,ExchangeLook,Studio));

        foreach (var (id, entry) in applied.PluginStates)
            if (!result.Problems.Any(p => string.Equals(id, p.InternalName, StringComparison.OrdinalIgnoreCase)))
                Configuration.LastVerified[id] = entry.State == ProfilePluginState.Enable;

        if (undo) Configuration.LastAppliedProfileId = null;
        var summary = string.Join(" ", details);
        var history = Configuration.ActivityLog;
        history.Insert(0, new(result.CompletedAtUtc, result.ProfileName, result.Enabled, result.Disabled,
            result.AlreadyCorrect + result.LeftAlone, result.Problems.Count, summary,
            result.Problems.Select(p => $"{p.InternalName} ({p.Kind})").Take(100).ToArray()));
        if (history.Count > 100) history.RemoveRange(100, history.Count - 100);
        mainWindow.EndReviewRun(!undo && sameOwner ? Review.Inverse(result) : null, summary);
        SaveConfiguration();

        void RestoreAssociated(string id, string label, string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            if (!successful || owner == 0)
            {
                details.Add($"{label} skipped. Resolve plugin errors and confirm the character is logged in.");
                return;
            }
            try
            {
                var ipc = PluginInterface.GetIpcSubscriber<string, bool>($"Sentinel.{id}.LayoutRestore.v1");
                if (ipc.HasFunction && ipc.InvokeFunc(json))
                {
                    details.Add($"{label} applied.");
                    return;
                }
            }
            catch (Exception ex) { Log.Warning("Layout restore for {Id} failed ({Failure}).", id, ex.GetType().Name); }
            details.Add($"{label} unavailable or rejected. Check the plugin version and finish editing its layout.");
        }
    }
}
