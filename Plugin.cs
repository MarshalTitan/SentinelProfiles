using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SentinelCore.UI;
using SentinelProfiles.Core;
using SentinelProfiles.Models;
using SentinelProfiles.Services;
using SentinelProfiles.UI;

namespace SentinelProfiles;

public sealed partial class Plugin : IDalamudPlugin
{
    private const string CommandName = "/sprofiles";

    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IDtrBar DtrBar { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly WindowSystem windows = new("SentinelProfiles");
    private readonly PluginSafetyPolicy safetyPolicy;
    private readonly InstalledPluginDiscoveryService discovery;
    private readonly NativeCommandPluginRuntime runtime;
    private readonly ProfileApplicationEngine applicationEngine;
    private readonly ApplicationCoordinator applicationCoordinator;
    private readonly DriftDetector driftDetector;
    private readonly MainWindow mainWindow;
    private readonly ProfileDtrBar profileBar;
    private readonly ConfigurationSaveQueue configurationSaves;
    private readonly ProfileLooks looks;
    private readonly IDisposable appearance;
    private readonly IDisposable hudStudio;
    private bool pendingSaveWarningShown;
    private readonly HubProfilesIpc? hubIpc;
    private DateTime nextDisplayNameRefreshUtc = DateTime.MinValue;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration { Theme = SentinelCore.UI.Obsidian.Theme };
        Configuration.Design ??= new();
        looks = new ProfileLooks(Configuration);
        configurationSaves = new ConfigurationSaveQueue(
            () => PluginInterface.SavePluginConfig(Configuration),
            OnConfigurationSaveDeferred,
            OnConfigurationSaveRecovered);
        safetyPolicy = new PluginSafetyPolicy();
        Profiles = new ProfileService(Configuration, safetyPolicy, SaveConfiguration);
        discovery = new InstalledPluginDiscoveryService(PluginInterface, Log);
        runtime = new NativeCommandPluginRuntime(PluginInterface, CommandManager, Framework, Log, discovery);
        applicationEngine = new ProfileApplicationEngine(runtime, safetyPolicy);
        applicationCoordinator = new ApplicationCoordinator(applicationEngine, Profiles, Log);
        driftDetector = new DriftDetector(safetyPolicy);
        appearance = Appearance.Attach(PluginInterface, "SentinelProfiles");
        hudStudio = HudStudio.Connect(PluginInterface, "SentinelProfiles", Framework, ClientState, PlayerState);
        mainWindow = new MainWindow(
            Configuration,
            looks,
            PluginInterface,
            Log,
            Profiles,
            safetyPolicy,
            discovery,
            applicationCoordinator,
            driftDetector,
            ApplyProfile,
            ReapplyLastProfile,
            SaveConfiguration);

        profileBar = new ProfileDtrBar(DtrBar,
            () => Configuration.ShowProfileInServerInfoBar,
            () => PlayerState.IsLoaded,
            () => ProfileBarPresentation.Create(Profiles.LastAppliedProfile,
                driftDetector.Evaluate(Profiles.LastAppliedProfile, discovery.Snapshot),
                applicationCoordinator.IsBusy, applicationCoordinator.Progress?.ProfileName,
                applicationCoordinator.FatalError is not null ||
                    applicationCoordinator.LastResult is { Succeeded: false }),
            () => Profiles.Profiles,
            () => Profiles.LastAppliedProfile?.Id,
            () => applicationCoordinator.IsBusy,
            profileId => Profiles.Find(profileId) is { } profile &&
                         ApplyProfile(profile, ApplyOrigin.UserInterface),
            OpenMainWindow, Log, Configuration, mainWindow.Fonts);
        windows.AddWindow(mainWindow);
        windows.AddWindow(profileBar.QuickMenuWindow);
        hubIpc=new(PluginInterface,Framework,Profiles,discovery,applicationCoordinator,driftDetector,mainWindow.OpenProfile,AppearanceRequest);
        planning = new PlanningPort(PluginInterface, "SentinelProfiles", () => [],
            snapshot: () => UiSnapshot.Capture(Configuration),
            restore: (json, apply) =>
            {
                if (!Framework.IsInFrameworkUpdateThread || applicationCoordinator.IsBusy ||
                    !UiSnapshot.Restore(Configuration, json, apply)) return false;
                if (apply) SaveConfiguration();
                return true;
            });
        applicationCoordinator.Completed += OnApplyCompleted;

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Sentinel Profiles. Options: apply <profile name>, reapply, list",
        });

        PluginInterface.UiBuilder.Draw += windows.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainWindow;
        PluginInterface.UiBuilder.OpenConfigUi += OpenMainWindow;
        Framework.Update += OnFrameworkUpdate;

        Log.Information(
            "Sentinel Profiles loaded with {ProfileCount} saved profiles. Switching backend: Dalamud native temporary plugin commands.",
            Profiles.Profiles.Count);
    }

    public Configuration Configuration { get; }

    public ProfileService Profiles { get; }

    public void Dispose()
    {
        Framework.Update -= OnFrameworkUpdate;
        planning.Dispose();
        // Give a pending lock one final chance to persist before unloading.
        if (configurationSaves.Pending)
        {
            try
            {
                if (!configurationSaves.RetryIfDue(DateTime.UtcNow, force: true))
                    Log.Error("Sentinel Profiles configuration is still unsaved because Dalamud's database is locked.");
            }
            catch (Exception exception)
            {
                Log.Error(exception, "Could not save Sentinel Profiles configuration during unload.");
            }
        }
        PluginInterface.UiBuilder.Draw -= windows.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainWindow;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenMainWindow;
        CommandManager.RemoveHandler(CommandName);
        applicationCoordinator.Completed -= OnApplyCompleted;
        hubIpc?.Dispose();
        profileBar.Dispose();
        windows.RemoveAllWindows();
        mainWindow.Dispose();
        hudStudio.Dispose();
        appearance.Dispose();
        applicationCoordinator.Dispose();
        runtime.Dispose();
        discovery.Dispose();
    }

    public void SaveConfiguration()
    {
        hubIpc?.Invalidate();
        configurationSaves.Request(DateTime.UtcNow);
    }

    private void OnConfigurationSaveDeferred(Exception exception, int consecutiveLocks)
    {
        if (consecutiveLocks == 1)
            Log.Warning(exception, "Dalamud's configuration database is locked. Profiles settings will be retried.");
        if (consecutiveLocks < 3 || pendingSaveWarningShown)
            return;

        pendingSaveWarningShown = true;
        ChatGui.PrintError("[Sentinel Profiles] Settings have not saved yet because Dalamud's database is locked. Retrying automatically.");
    }

    private void OnConfigurationSaveRecovered()
    {
        if (pendingSaveWarningShown)
            ChatGui.Print("[Sentinel Profiles] Pending settings saved.");
        pendingSaveWarningShown = false;
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        // Do not mistake a transient player-data gap during zoning for a login.
        if (!ClientState.IsLoggedIn) looks.Update(0);
        else if (PlayerState.IsLoaded && PlayerState.ContentId != 0)
            RestoreAppearance(looks.Update(PlayerState.ContentId));
        configurationSaves.RetryIfDue(DateTime.UtcNow);
        discovery.RefreshIfDue();
        if (DateTime.UtcNow >= nextDisplayNameRefreshUtc)
        {
            nextDisplayNameRefreshUtc = DateTime.UtcNow.AddSeconds(2);
            Profiles.RefreshLastKnownDisplayNames(discovery.Snapshot);
        }
        mainWindow.TickReview();
        applicationCoordinator.Update();
        hubIpc?.Tick();
        profileBar.Update();
    }

    private bool ApplyProfile(PluginProfile profile, ApplyOrigin origin)
    {
        if (!applicationCoordinator.IsBusy && origin is ApplyOrigin.UserInterface or ApplyOrigin.Command)
        {
            var live = discovery.RefreshNow();
            if (origin == ApplyOrigin.UserInterface || !discovery.Available ||
                AppearanceParts.Any(profile) || profile.HubLayout != null || profile.HudLayout != null || profile.AppearanceJson != null ||
                Review.HasManualChanges(profile, Configuration.LastVerified, live))
            {
                mainWindow.Preview(profile);
                if (origin == ApplyOrigin.Command)
                    ChatGui.Print("[Sentinel Profiles] Review changes in the profile editor to continue.");
                return true;
            }
        }
        if (applicationCoordinator.Start(profile, origin))
        {
            applying = profile.Clone(profile.Name);
            applying.Id = profile.Id;
            owner = CurrentOwner;
            mainWindow.StartReviewRun();
            looks.Begin(profile);
            return true;
        }

        if (origin == ApplyOrigin.Command)
            ChatGui.PrintError("[Sentinel Profiles] A profile is already being applied.");
        return false;
    }

    private bool ReapplyLastProfile(ApplyOrigin origin)
    {
        var profile = Profiles.LastAppliedProfile;
        if (profile is not null)
            return ApplyProfile(profile, origin);

        if (origin == ApplyOrigin.Command)
            ChatGui.PrintError("[Sentinel Profiles] No profile has been applied yet.");
        return false;
    }

    private void OnApplyCompleted(ProfileApplyResult result, ApplyOrigin origin)
    {
        FinishReviewRun(result, origin);
        if (origin != ApplyOrigin.Command)
            return;

        var headline = result.Succeeded
            ? $"[Sentinel Profiles] {result.ProfileName} applied successfully."
            : $"[Sentinel Profiles] {result.ProfileName} applied with {result.Problems.Count} problem(s).";
        ChatGui.Print(headline);
        ChatGui.Print(
            $"[Sentinel Profiles] {result.Enabled} enabled, {result.Disabled} disabled, "
            + $"{result.AlreadyCorrect} already correct, {result.LeftAlone} left alone.");

        if (result.Problems.Count > 0)
        {
            ChatGui.Print(
                $"[Sentinel Profiles] {result.Failed} failed, {result.Missing} missing, "
                + $"{result.Unsupported} unsupported or protected.");
        }

        foreach (var problem in result.Problems)
            ChatGui.PrintError($"[Sentinel Profiles] {problem.DisplayName}: {problem.Reason}");
    }

    private void RestoreAppearance(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            if (ThemeSpec.TryImport(json, out var spec) && Appearance.RestoreProfile(json))
            {
                looks.Feedback = $"Applied {spec.Name}.";
                return;
            }
        }
        catch (Exception ex)
        {
            Log.Warning("Appearance restore failed ({Error}).", ex.GetType().Name);
        }
        looks.Feedback = "Unable to restore this appearance. Check your saved theme and retry.";
        ChatGui.PrintError("[Sentinel Profiles] " + looks.Feedback);
    }

    private void OnCommand(string _, string arguments)
    {
        var trimmed = arguments.Trim();
        if (trimmed.Length == 0)
        {
            ToggleMainWindow();
            return;
        }

        if (trimmed.Equals("reapply", StringComparison.OrdinalIgnoreCase))
        {
            ReapplyLastProfile(ApplyOrigin.Command);
            return;
        }

        if (trimmed.Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            var names = Profiles.Profiles.Select(profile => profile.Name).ToArray();
            ChatGui.Print(names.Length == 0
                ? "[Sentinel Profiles] No profiles have been created."
                : $"[Sentinel Profiles] Profiles: {string.Join(", ", names)}");
            return;
        }

        if (trimmed.StartsWith("apply ", StringComparison.OrdinalIgnoreCase))
        {
            var requestedName = Unquote(trimmed[6..].Trim());
            var profile = Profiles.FindByName(requestedName);
            if (profile is null)
            {
                ChatGui.PrintError($"[Sentinel Profiles] Profile '{requestedName}' was not found.");
                return;
            }

            ApplyProfile(profile, ApplyOrigin.Command);
            return;
        }

        if (trimmed.Equals("help", StringComparison.OrdinalIgnoreCase))
        {
            ChatGui.Print("[Sentinel Profiles] /sprofiles | apply <profile name> | reapply | list");
            return;
        }

        ChatGui.PrintError("[Sentinel Profiles] Unknown option. Use /sprofiles help.");
    }

    private void ToggleMainWindow() => mainWindow.ToggleFromCommand();

    private void OpenMainWindow() => mainWindow.OpenAndExpand();

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
            return value[1..^1];
        return value;
    }
}
