using System.Text.Json;
using SentinelProfiles.Core;
using SentinelProfiles.Models;
using SentinelProfiles.Core.Tests;

var tests = new (string Name, Func<Task> Run)[]
{
    ("State controls fit supported widths and UI/font scales", ProfileLayoutTests.StateControlsFit),
    ("State controls reflow at the measured fit boundary", ProfileLayoutTests.StateControlsReflowAtBoundary),
    ("Plugin Open and Settings actions wrap at supported widths", ProfileLayoutTests.PluginActionsWrap),
    ("Current state follows discovery and recovers after unload", TestPresence),
    ("Blank profiles are sparse and names are case-insensitively unique", TestBlankAndNames),
    ("Profile collections cover empty, single, multiple, and long-name states", TestProfileCollectionStates),
    ("Capture creates a full snapshot except protected plugins", TestCapture),
    ("Duplicate is independent and deletion clears last applied", TestDuplicateAndDelete),
    ("Saved profile order moves and persists without changing selection or rules", TestProfileReordering),
    ("SQLite lock retries keep the latest profile settings and reject other errors", TestConfigurationSaveRetries),
    ("Configuration data round-trips and normalizes", TestSerialization),
    ("Saved themes survive reload and unknown values recover to Classic", TestSavedThemes),
    ("Profile and character appearances are opt-in, independent and one-shot", TestAppearanceRestore),
    ("Schema-one configurations migrate explicitly to Classic", TestThemeMigration),
    ("Modern minimized window state and expanded size persist", TestModernWindowStatePersistence),
    ("Reviewed per-profile tracker, native and shared HUD settings", TestLinkedSettings),
    ("Preview, manual drift, attachment and history retention", TestReview),
    ("Validated settings backup excludes rule and appearance data", TestReviewBackup),
    ("Apply orders disables before enables and leaves unmanaged plugins alone", TestApplyOrdering),
    ("Apply preserves missing entries and continues after failures", TestPartialFailure),
    ("Reapply verifies an already-correct profile", TestReapply),
    ("Missing rules reconnect when a plugin returns", TestMissingReconnect),
    ("Unsupported plugins fail safely without blocking others", TestUnsupported),
    ("Self-protection blocks unsafe rules", TestSelfProtection),
    ("Drift ignores Leave Alone and detects managed changes", TestDrift),
    ("Server info display follows last applied rather than editor selection", TestProfileBar),
    ("Server info display preference defaults OFF and round-trips", TestProfileBarPreference),
    ("Hub IPC snapshot uses stable IDs and projects no private profile rules", HubSnapshotTests.Projection),
    ("Hub IPC handles empty and matched states", HubSnapshotTests.EmptyAndMatched),
};

var failures = new List<string>();
foreach (var test in tests)
{
    try
    {
        await test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception exception)
    {
        failures.Add($"{test.Name}: {exception.Message}");
        Console.Error.WriteLine($"FAIL {test.Name}: {exception}");
    }
}

if (failures.Count > 0)
{
    Console.Error.WriteLine($"{failures.Count} core test(s) failed.");
    return 1;
}

Console.WriteLine($"All {tests.Length} core tests passed.");
return 0;

static Task TestPresence()
{
    var loaded = Plugin("Optional", true);
    Assert(PluginPresencePolicy.Resolve(true, loaded) == PluginPresence.Loaded, "Expected loaded.");
    Assert(PluginPresencePolicy.Resolve(false, loaded) == PluginPresence.Unknown, "Stale data showed loaded.");
    Assert(PluginPresencePolicy.Resolve(true, loaded with { IsLoaded = false }) == PluginPresence.Disabled,
        "Unloaded plugin should stay installed.");
    Assert(PluginPresencePolicy.Resolve(true, null) == PluginPresence.Missing, "Uninstalled rule should be missing.");
    Assert(PluginPresencePolicy.Resolve(false, null) == PluginPresence.Unknown, "Unreadable snapshot implied missing.");
    Assert(PluginPresencePolicy.Resolve(true, loaded) == PluginPresence.Loaded, "Reload did not restore loaded state.");
    return Task.CompletedTask;
}

static Task TestConfigurationSaveRetries()
{
    var start = new DateTime(2026, 11, 6, 0, 0, 0, DateTimeKind.Utc);
    var current = "Main";
    var saved = "";
    var attempts = 0;
    var deferred = 0;
    var recovered = 0;
    var queue = new ConfigurationSaveQueue(
        () =>
        {
            attempts++;
            if (attempts <= 2)
                throw new SQLite.SQLiteException("database is locked");
            saved = current;
        },
        (_, failures) => deferred = failures,
        () => recovered++);

    queue.Request(start);
    Assert(queue.Pending && attempts == 1 && deferred == 1, "First locked save must remain pending.");
    current = "Raid";
    queue.Request(start.AddMilliseconds(500));
    Assert(attempts == 1, "Edits during backoff must not hammer the locked database.");
    queue.RetryIfDue(start.AddMilliseconds(999));
    Assert(attempts == 1, "First retry must not run before the one-second deadline.");
    queue.RetryIfDue(start.AddSeconds(1));
    Assert(queue.Pending && attempts == 2 && deferred == 2, "A second lock must schedule another retry.");
    queue.RetryIfDue(start.AddSeconds(2));
    Assert(attempts == 2, "The second retry must wait two seconds.");
    queue.RetryIfDue(start.AddSeconds(3));
    Assert(!queue.Pending && attempts == 3 && saved == "Raid" && recovered == 1,
        "Recovery must persist the latest in-memory state and clear the pending flag.");

    current = "Hunt";
    queue.Request(start.AddSeconds(4));
    Assert(!queue.Pending && attempts == 4 && saved == "Hunt",
        "Normal saves must still persist immediately after recovery.");
    Assert(!ConfigurationSaveQueue.IsDatabaseLocked(new InvalidOperationException("database is locked")),
        "Other exception types must not be suppressed by their message.");
    Assert(!ConfigurationSaveQueue.IsDatabaseLocked(new SQLite.SQLiteException("disk I/O error")),
        "Other SQLite failures must not be swallowed.");

    var unrelated = new ConfigurationSaveQueue(() => throw new SQLite.SQLiteException("disk I/O error"));
    try
    {
        unrelated.Request(start);
        throw new InvalidOperationException("A non-lock save error was swallowed.");
    }
    catch (SQLite.SQLiteException exception) when (exception.Message == "disk I/O error")
    {
        // Caller still handles permanent failures.
    }

    return Task.CompletedTask;
}

static Task TestBlankAndNames()
{
    var data = new ProfileConfigurationData();
    var service = new ProfileService(data, new PluginSafetyPolicy(), () => { });
    Assert(service.TryCreateBlank("Raid", out var raid, out _), "Raid should be created.");
    Assert(raid is not null && raid.PluginStates.Count == 0, "Blank profile should contain no rules.");
    Assert(!service.TryCreateBlank("raid", out _, out var error), "Case-only duplicate should be rejected.");
    Assert(error.Contains("unique", StringComparison.OrdinalIgnoreCase), "Duplicate error should explain uniqueness.");
    Assert(service.TryRename(raid!, "RAID", out _), "Renaming the same profile with different casing should be allowed.");
    return Task.CompletedTask;
}

static Task TestProfileCollectionStates()
{
    var data = new ProfileConfigurationData();
    var service = new ProfileService(data, new PluginSafetyPolicy(), () => { });
    Assert(service.Profiles.Count == 0 && service.SelectedProfile is null, "A new configuration should expose the empty state.");

    Assert(service.TryCreateBlank("Solo", out var solo, out _), "A single profile should be created.");
    Assert(service.Profiles.Count == 1 && service.SelectedProfile?.Id == solo!.Id, "The single profile should be selected.");

    var maximumLengthName = new string('P', 64);
    Assert(service.TryCreateBlank(maximumLengthName, out var longName, out _), "A 64-character profile name should be accepted.");
    Assert(longName!.Name == maximumLengthName, "A valid long profile name should be preserved exactly.");
    Assert(service.Profiles.Count == 2 && service.SelectedProfile?.Id == longName.Id, "Multiple profiles should retain stable selection.");

    Assert(
        !service.TryCreateBlank(new string('X', 65), out _, out var error),
        "A profile name longer than the supported UI and persistence limit should be rejected.");
    Assert(error.Contains("64", StringComparison.Ordinal), "The long-name error should report the supported limit.");
    return Task.CompletedTask;
}

static Task TestCapture()
{
    var data = new ProfileConfigurationData();
    var service = new ProfileService(data, new PluginSafetyPolicy(), () => { });
    var plugins = new[]
    {
        Plugin("One", true),
        Plugin("Two", false),
        Plugin("SentinelProfiles", true),
    };

    Assert(service.TryCaptureCurrent("Current", plugins, out var captured, out _), "Capture should succeed.");
    Assert(captured!.GetState("One") == ProfilePluginState.Enable, "Loaded plugin should be captured as Enable.");
    Assert(captured.GetState("Two") == ProfilePluginState.Disable, "Unloaded plugin should be captured as Disable.");
    Assert(captured.GetState("SentinelProfiles") == ProfilePluginState.LeaveAlone, "Protected plugin should not be captured.");
    return Task.CompletedTask;
}

static Task TestDuplicateAndDelete()
{
    var data = new ProfileConfigurationData();
    var service = new ProfileService(data, new PluginSafetyPolicy(), () => { });
    service.TryCreateBlank("Hunts", out var hunts, out _);
    service.SetPluginState(hunts!, "Example", "Example", ProfilePluginState.Enable);
    service.MarkApplied(hunts!.Id);

    var copy = service.Duplicate(hunts);
    Assert(copy.Id != hunts.Id, "Duplicate must get a new stable ID.");
    service.SetPluginState(copy, "Example", "Example", ProfilePluginState.Disable);
    Assert(hunts.GetState("Example") == ProfilePluginState.Enable, "Duplicate must be independent.");
    Assert(service.Delete(hunts), "Delete should succeed.");
    Assert(service.LastAppliedProfile is null, "Deleting last-applied profile should clear the pointer.");
    return Task.CompletedTask;
}

static Task TestProfileReordering()
{
    var saves = 0;
    var data = new ProfileConfigurationData();
    var service = new ProfileService(data, new PluginSafetyPolicy(), () => saves++);
    service.TryCreateBlank("Main", out var main, out _);
    service.TryCreateBlank("Raid", out var raid, out _);
    service.TryCreateBlank("Hunt", out var hunt, out _);
    service.TryCreateBlank("AFK", out var afk, out _);
    service.SetPluginState(raid!, "Example", "Example", ProfilePluginState.Enable);
    service.MarkApplied(raid!.Id);
    var selectedId = service.SelectedProfile!.Id;

    Assert(service.MoveProfile(afk!.Id, main!.Id, false),
        "Dragging the last profile above the first should reorder it.");
    Assert(service.Profiles.Select(p => p.Name).SequenceEqual(["AFK", "Main", "Raid", "Hunt"]),
        "Moving to the front should preserve the other profiles' relative order.");
    Assert(service.MoveProfile(main.Id, hunt!.Id, true),
        "Dragging a profile below a later target should reorder it.");
    Assert(service.Profiles.Select(p => p.Name).SequenceEqual(["AFK", "Raid", "Hunt", "Main"]),
        "Moving toward the end should insert after the target.");
    Assert(!service.MoveProfile(main.Id, hunt.Id, true), "Dropping in the same place should not save.");
    Assert(!service.MoveProfile(Guid.NewGuid(), hunt.Id, true), "Unknown source should not change order.");
    Assert(service.SelectedProfile?.Id == selectedId &&
           service.LastAppliedProfile?.Id == raid.Id &&
           raid.GetState("Example") == ProfilePluginState.Enable,
        "Reordering must not change selection, application, or plugin rules.");

    var serialized = JsonSerializer.Serialize(data);
    var reloaded = new ProfileService(
        JsonSerializer.Deserialize<ProfileConfigurationData>(serialized)!,
        new PluginSafetyPolicy(), () => {});
    Assert(reloaded.Profiles.Select(p => p.Name).SequenceEqual(["AFK", "Raid", "Hunt", "Main"]),
        "Profile order should persist through configuration serialization.");
    Assert(saves == 8, "Only actual profile changes should be saved.");
    return Task.CompletedTask;
}

static Task TestSerialization()
{
    var data = new ProfileConfigurationData { Theme = 1 };
    var service = new ProfileService(data, new PluginSafetyPolicy(), () => { });
    service.TryCreateBlank("PvP", out var profile, out _);
    service.SetPluginState(profile!, "SomePlugin", "Some Plugin", ProfilePluginState.Disable);
    service.MarkApplied(profile!.Id);

    var json = JsonSerializer.Serialize(data);
    var restored = JsonSerializer.Deserialize<ProfileConfigurationData>(json)
                   ?? throw new InvalidOperationException("Deserialization returned null.");
    var normalized = new ProfileService(restored, new PluginSafetyPolicy(), () => { });
    Assert(normalized.LastAppliedProfile?.Name == "PvP", "Last-applied ID should round-trip.");
    Assert(normalized.LastAppliedProfile?.GetState("someplugin") == ProfilePluginState.Disable, "InternalName map should normalize to case-insensitive lookup.");
    Assert(restored.Theme == 1, "The selected Sentinel Modern theme should round-trip.");
    return Task.CompletedTask;
}

static Task TestAppearanceRestore()
{
    var config = JsonSerializer.Deserialize<ProfileConfigurationData>("{\"Version\":3,\"Theme\":1}")!;
    var looks = new ProfileLooks(config);
    Assert(looks.Update(0) == null && !looks.LoggedIn, "No appearance at logout.");
    Assert(looks.Update(12345678) == null && looks.LoggedIn, "Login defaults to leave alone.");
    looks.SetCharacter("crystal");
    Assert(looks.Update(12345678) == null, "Saving must not continuously apply the look.");
    Assert(looks.Update(87654321) == null && looks.Character == null, "Character looks must remain separate.");
    looks.SetCharacter("imperial");
    var profile = new PluginProfile { Name = "Travel", AppearanceJson = "custom" };
    config.Profiles.Add(profile);
    var copy = profile.Clone("Hunt");
    Assert(copy.AppearanceJson == "custom", "Duplicating a profile should duplicate its snapshot.");
    copy.AppearanceJson = "other";
    Assert(profile.AppearanceJson == "custom", "Editing a duplicate must leave its source intact.");
    var saved = JsonSerializer.Serialize(config);
    Assert(!saved.Contains("12345678") && !saved.Contains("87654321"), "Raw character IDs should stay out of storage.");
    var restored = JsonSerializer.Deserialize<ProfileConfigurationData>(saved)!;
    looks = new ProfileLooks(restored);
    Assert(restored.Theme == 1 && restored.Profiles.Single().AppearanceJson == "custom", "Snapshots preserve old settings.");
    Assert(looks.Update(12345678) == "crystal" && looks.Update(12345678) == null, "Apply once at login.");
    looks.Request("preview");
    Assert(looks.Update(12345678) == "preview" && looks.Update(12345678) == null, "Explicit restore runs once.");
    looks.Begin(profile);
    profile.AppearanceJson = "edited";
    Assert(looks.Complete(profile.Id, true) == "custom", "The snapshot belongs to the apply request.");
    Assert(looks.Complete(profile.Id, true) == null, "Duplicate completion is inert.");
    looks.Begin(profile);
    Assert(looks.Complete(profile.Id, false) == null, "Failed profile must leave appearance unchanged.");
    looks.Begin(profile);
    Assert(looks.Complete(copy.Id, true) == null, "A different profile cannot inherit this snapshot.");
    looks.Begin(profile);
    looks.Request("pending");
    Assert(looks.Update(87654321) == "imperial" && looks.Complete(profile.Id, true) == null, "Relog cancels pending restores.");
    looks.SetCharacter(null);
    Assert(looks.Update(0) == null && looks.Update(87654321) == null, "Forget removes only this binding.");
    Assert(looks.Update(12345678) == "crystal" && config.Profiles.Count == 1, "Other character and profile rules preserved.");
    return Task.CompletedTask;
}

static Task TestSavedThemes()
{
    foreach (var theme in new[] { 0, 1, 2, -1, 99 })
    {
        var json = JsonSerializer.Serialize(new ProfileConfigurationData { Theme = theme });
        var data = JsonSerializer.Deserialize<ProfileConfigurationData>(json)!;
        _ = new ProfileService(data, new PluginSafetyPolicy(), () => { });
        Assert(data.Theme == (theme is >= 0 and <= 2 ? theme : 0), $"Unexpected theme for {theme}.");
    }
    return Task.CompletedTask;
}

static Task TestThemeMigration()
{
    var profileId = Guid.NewGuid();
    var data = new ProfileConfigurationData
    {
        Version = 1,
        Theme = 1,
        SelectedProfileId = profileId,
        LastAppliedProfileId = profileId,
        Profiles =
        [
            new PluginProfile
            {
                Id = profileId,
                Name = "Raid",
            },
        ],
    };

    _ = new ProfileService(data, new PluginSafetyPolicy(), () => { });

    Assert(data.Version == ProfileConfigurationData.CurrentSchemaVersion, "Migration should advance the schema.");
    Assert(data.Theme == 0, "Existing schema-one users should migrate to Classic.");
    Assert(data.SelectedProfileId == profileId, "Migration must preserve the selected profile.");
    Assert(data.LastAppliedProfileId == profileId, "Migration must preserve the last-applied profile.");
    return Task.CompletedTask;
}

static Task TestModernWindowStatePersistence()
{
    var profileId = Guid.NewGuid();
    var data = new ProfileConfigurationData
    {
        Version = 2,
        Theme = 1,
        ModernWindowCollapsed = true,
        ModernExpandedWidth = 1040f,
        ModernExpandedHeight = 760f,
        SelectedProfileId = profileId,
        LastAppliedProfileId = profileId,
        Profiles =
        [
            new PluginProfile
            {
                Id = profileId,
                Name = "Raid",
            },
        ],
    };

    var json = JsonSerializer.Serialize(data);
    var restored = JsonSerializer.Deserialize<ProfileConfigurationData>(json)
                   ?? throw new InvalidOperationException("Deserialization returned null.");
    _ = new ProfileService(restored, new PluginSafetyPolicy(), () => { });

    Assert(restored.Version == ProfileConfigurationData.CurrentSchemaVersion, "Schema-two data should migrate forward.");
    Assert(restored.Theme == 1, "Migration must preserve an existing user's selected Modern theme.");
    Assert(restored.ModernWindowCollapsed, "The custom Modern minimized state should round-trip.");
    Assert(restored.ModernExpandedWidth == 1040f && restored.ModernExpandedHeight == 760f,
        "The expanded Modern window dimensions should round-trip.");
    Assert(restored.SelectedProfileId == profileId && restored.LastAppliedProfileId == profileId,
        "Window-state migration must preserve profile selection and last-applied state.");
    return Task.CompletedTask;
}

static Task TestLinkedSettings()
{
    var p=new PluginProfile{Name="Focus"};
    const string tracker="""{"Enabled":true,"X":0.4,"Y":0.6,"Locked":false,"Maximum":8}""";
    const string prism="""{"Groups":["equipment"],"Finish":{"Theme":"Liquid Crystal","Speed":125},"Mode":1}""";
    const string pins="""{"Enabled":false}""";
    var calls=new List<string>();
    string? Request(string channel,string op)
    {
        calls.Add(channel+" "+op);
        return channel switch
        {
            "SentinelPrism.Control.v1"=>op=="capture"?prism:"""{"Options":{}}""",
            "SentinelHUD.GoalTracker.v1"=>tracker,
            "SentinelGoals.Pins.v1"=>pins,
            _=>null
        };
    }
    const string hud="""{"Schema":1,"Elements":{"casts":{"Mode":2}}}""";
    var payload=hud;
    var applied=0;
    // A local adapter stands in for the shared library, which owns its schema.
    var studio=new AppearanceParts.Studio(()=>payload,(json,apply)=>
    {
        if(json!=hud)return false;
        if(apply)applied++;
        return true;
    });
    foreach(var (id,_,_) in AppearanceParts.Targets)
        Assert(AppearanceParts.Edit(p,id,false,Request,studio),"Capture "+id);
    var saved=JsonSerializer.Deserialize<PluginProfile>(JsonSerializer.Serialize(p.Clone("Copy")))!;
    Assert(Review.Same(p,saved) && saved.TrackerAppearance==tracker && saved.PrismAppearance==prism &&
        saved.PinsAppearance==pins && saved.StudioAppearance==hud && applied==0 && calls.Count==3,
        "Settings lost on snapshot or reload, or capture changed a renderer");
    calls.Clear();
    Assert(AppearanceParts.Restore(p,false,Request,studio).Count()==4 && calls.Count==0 && applied==0,
        "Failed run must not dispatch");
    Assert(AppearanceParts.Restore(p,true,Request,studio).All(x=>x.EndsWith("applied.")) && calls.Count==3 && applied==1 &&
        calls.Contains("SentinelPrism.Control.v1 restore:"+prism) && calls.Contains("SentinelGoals.Pins.v1 set:"+pins),
        "Restore channels or ordering");
    Assert(!AppearanceParts.Edit(p,"pins",false,(_,_)=>"""{"Enabled":true,"ShareHud":true}""",studio) &&
        !AppearanceParts.Edit(p,"prism",false,(_,_)=>"""{"Groups":[],"Finish":{"Theme":"Ember"},"Enabled":true}""",studio) &&
        !AppearanceParts.Edit(p,"tracker",false,(_,_)=>throw new Exception(),studio) &&
        !AppearanceParts.Edit(p,"unknown",false,Request,studio) && Review.Same(p,saved),"Bad provider mutated a profile");
    foreach(var invalid in new[]{"","{}",new string('x',16385)})
    {
        payload=invalid;
        Assert(!AppearanceParts.Edit(p,"studio",false,Request,studio) && Review.Same(p,saved),"Bad HUD capture overwrote a profile");
    }
    Assert(AppearanceParts.Edit(p,"studio",true,Request,studio) && !Review.Same(p,saved),"Detaching HUD invalidates a pending review");
    Assert(AppearanceParts.Edit(p,"pins",true,Request,studio) && p.PinsAppearance==null,"Detach pins");
    calls.Clear();
    var legacy=JsonSerializer.Deserialize<PluginProfile>("{}")!;
    Assert(!AppearanceParts.Any(legacy) && !AppearanceParts.Restore(legacy,true,Request,studio).Any() &&
        applied==1 && calls.Count==0,"An existing profile must preserve manual HUD choices");
    legacy.StudioAppearance=hud;
    Assert(AppearanceParts.Any(legacy) && AppearanceParts.Restore(legacy,true,Request,studio).Single().EndsWith("applied.") &&
        applied==2 && calls.Count==0,"Shared HUD appearance required another provider");
    legacy.StudioAppearance="{}";
    Assert(AppearanceParts.Restore(legacy,true,Request,studio).Single().Contains("skipped") && applied==2,
        "Invalid saved appearance accepted");
    Assert(AppearanceData.Valid("prism","""{"Finish":{"Theme":"Obsidian"},"Groups":[],"ReadableText":true,"StrongText":false}""") &&
        !AppearanceData.Valid("prism","""{"Finish":{"Theme":"Obsidian"},"Groups":[],"ReadableText":123}"""),"Prism contrast preference type or restore contract");
    Assert(!AppearanceData.Valid("tracker","""{"Enabled":true,"X":-1,"Y":0}""") &&
        !AppearanceData.Valid("pins","""{"Enabled":true,"Enabled":false}"""),"Invalid setting accepted");
    return Task.CompletedTask;
}

static Task TestReview()
{
    var left = new PluginProfile { Name = "Hunt", AppearanceJson = "A", HubLayout="B", HudLayout="C" };
    left.SetState("Switch", "Switch", ProfilePluginState.Enable);
    left.SetState("Missing", "Missing", ProfilePluginState.Disable);
    var right = left.Clone("Maps");
    Assert(Review.Same(left,right), "Snapshot lost an association or rule.");
    right.SetState("Switch","Switch", ProfilePluginState.Disable);
    var current = new[] {Plugin("Switch", false), Plugin("Other", true)};
    var diff = Review.Compare(left,right,current,new PluginSafetyPolicy());
    Assert(!Review.Same(left,right) && diff.Length == 2 && diff[0].Live == null &&
        diff[1].Live == false && diff[1].Note == "Will change" && diff[1].Right == ProfilePluginState.Disable,
        "Side-by-side comparison hid a missing or changed plugin.");
    var prior = new Dictionary<string,bool> {["Switch"]=true,["Other"]=false};
    Assert(Review.HasManualChanges(left,prior,current) && !Review.HasManualChanges(right,prior,current),
        "Only conflicting manual changes need a prompt.");
    var c = new ProfileConfigurationData { Profiles=[left], LastVerified=prior };
    for (var i=0;i<110;i++)
    {
        c.ActivityLog.Add(new(DateTime.UtcNow,"Hunt",1,0,0,0,"",[]));
        c.Snapshots.Add(left.Clone("Snapshot "+i));
    }
    var restored=JsonSerializer.Deserialize<ProfileConfigurationData>(JsonSerializer.Serialize(c))!;
    var service=new ProfileService(restored,new PluginSafetyPolicy(),()=>{});
    Assert(restored.ActivityLog.Count==100 && restored.Snapshots.Count==20 &&
        Review.Same(left,service.Duplicate(restored.Snapshots[0])) &&
        restored.LastVerified["Switch"],"History and snapshot reload failed.");
    return Task.CompletedTask;
}

static Task TestReviewBackup()
{
    var data = new ProfileConfigurationData { WindowOpacity=.8f, ShowInternalNames=false, Profiles=[new(){Name="Private"}] };
    var json = UiSnapshot.Capture(data);
    var target = new ProfileConfigurationData();
    Assert(!json.Contains("Private") && UiSnapshot.Restore(target,json,false) && target.WindowOpacity==1f,
        "Backup leaked a name or changed settings during preview.");
    Assert(!UiSnapshot.Restore(target,json.Replace("0.8","1.2"),true) &&
        !UiSnapshot.Restore(target,json.Replace("{","{\"extra\":true,"),true) &&
        !UiSnapshot.Restore(target,"{}",true),"Invalid preferences accepted.");
    Assert(UiSnapshot.Restore(target,json,true) && target.WindowOpacity==.8f && !target.ShowInternalNames,
        "Valid preferences did not restore.");
    return Task.CompletedTask;
}

static async Task TestApplyOrdering()
{
    var runtime = new FakeRuntime(
        Plugin("NeedsEnable", false),
        Plugin("NeedsDisable", true),
        Plugin("Untouched", true));
    var profile = new PluginProfile { Name = "Raid" };
    profile.SetState("NeedsEnable", "Needs Enable", ProfilePluginState.Enable);
    profile.SetState("NeedsDisable", "Needs Disable", ProfilePluginState.Disable);

    var result = await new ProfileApplicationEngine(runtime, new PluginSafetyPolicy())
        .ApplyAsync(profile, null, CancellationToken.None);

    Assert(runtime.Calls.SequenceEqual(new[] { "NeedsDisable:False", "NeedsEnable:True" }), "Disables must run before enables.");
    Assert(result.Disabled == 1 && result.Enabled == 1, "Both transitions should be counted.");
    Assert(result.LeftAlone == 1, "Unmanaged plugin should be left alone.");
    Assert(result.Succeeded, "Apply should succeed.");
    var inverse = Review.Inverse(result);
    Assert(inverse?.GetState("NeedsEnable")==ProfilePluginState.Disable &&
        inverse.GetState("NeedsDisable")==ProfilePluginState.Enable, "Undo lost previous states.");
    var undo=Review.Eligible(inverse,[Plugin("NeedsEnable",true), Plugin("NeedsDisable",true)]);
    Assert(undo?.PluginStates.Count==1 && undo.GetState("NeedsDisable")==ProfilePluginState.LeaveAlone,
        "Undo would overwrite a later change.");
}

static async Task TestPartialFailure()
{
    var runtime = new FakeRuntime(Plugin("Broken", true), Plugin("Working", true));
    runtime.Fail.Add("Broken");
    var profile = new PluginProfile { Name = "Casual" };
    profile.SetState("Broken", "Broken", ProfilePluginState.Disable);
    profile.SetState("Working", "Working", ProfilePluginState.Disable);
    profile.SetState("Missing", "Missing Plugin", ProfilePluginState.Enable);

    var result = await new ProfileApplicationEngine(runtime, new PluginSafetyPolicy())
        .ApplyAsync(profile, null, CancellationToken.None);

    Assert(Review.Inverse(result)?.PluginStates.Keys.Single()=="Working", "Failed or missing plugin in undo.");
    Assert(runtime.Calls.Contains("Working:False"), "Failure must not stop unrelated transitions.");
    Assert(result.Disabled == 1, "Working transition should still succeed.");
    Assert(result.Problems.Any(problem => problem.InternalName == "Broken" && problem.Kind == ApplyProblemKind.SwitchFailed), "Failure should be reported.");
    Assert(result.Problems.Any(problem => problem.InternalName == "Missing" && problem.Kind == ApplyProblemKind.Missing), "Missing rule should be reported.");
    Assert(profile.GetState("Missing") == ProfilePluginState.Enable, "Missing entry must remain preserved.");
}

static async Task TestSelfProtection()
{
    var runtime = new FakeRuntime(Plugin("SentinelProfiles", true));
    var profile = new PluginProfile { Name = "Unsafe" };
    profile.SetState("SentinelProfiles", "Sentinel Profiles", ProfilePluginState.Disable);

    var result = await new ProfileApplicationEngine(runtime, new PluginSafetyPolicy())
        .ApplyAsync(profile, null, CancellationToken.None);

    Assert(runtime.Calls.Count == 0, "Protected plugin must never be switched.");
    Assert(result.Problems.Single().Kind == ApplyProblemKind.Protected, "Protected rule should be diagnosed.");
}

static async Task TestReapply()
{
    var runtime = new FakeRuntime(Plugin("Managed", false));
    var profile = new PluginProfile { Name = "Raid" };
    profile.SetState("Managed", "Managed", ProfilePluginState.Enable);
    var engine = new ProfileApplicationEngine(runtime, new PluginSafetyPolicy());

    var first = await engine.ApplyAsync(profile, null, CancellationToken.None);
    var second = await engine.ApplyAsync(profile, null, CancellationToken.None);

    Assert(first.Enabled == 1, "First apply should enable the plugin.");
    Assert(second.Enabled == 0 && second.AlreadyCorrect == 1, "Reapply should verify without another transition.");
    Assert(runtime.Calls.Count == 1, "Reapply must avoid unnecessary commands.");
}

static async Task TestMissingReconnect()
{
    var runtime = new FakeRuntime();
    var profile = new PluginProfile { Name = "Gathering" };
    profile.SetState("Returning", "Returning Plugin", ProfilePluginState.Enable);
    var engine = new ProfileApplicationEngine(runtime, new PluginSafetyPolicy());

    var missing = await engine.ApplyAsync(profile, null, CancellationToken.None);
    Assert(missing.Missing == 1, "Absent plugin should be reported missing.");

    runtime.Install(Plugin("Returning", false));
    var reconnected = await engine.ApplyAsync(profile, null, CancellationToken.None);
    Assert(reconnected.Enabled == 1 && reconnected.Succeeded, "Reinstalled plugin should reconnect by InternalName.");
}

static async Task TestUnsupported()
{
    var unsupported = Plugin("Unsupported", true) with { SupportsProfiles = false };
    var runtime = new FakeRuntime(unsupported, Plugin("Working", true));
    var profile = new PluginProfile { Name = "Crafting" };
    profile.SetState("Unsupported", "Unsupported", ProfilePluginState.Disable);
    profile.SetState("Working", "Working", ProfilePluginState.Disable);

    var result = await new ProfileApplicationEngine(runtime, new PluginSafetyPolicy())
        .ApplyAsync(profile, null, CancellationToken.None);

    Assert(!runtime.Calls.Any(call => call.StartsWith("Unsupported", StringComparison.Ordinal)), "Unsupported plugin should not be switched.");
    Assert(runtime.Calls.Contains("Working:False"), "Unsupported plugin must not block a supported transition.");
    Assert(result.Unsupported == 1 && result.Disabled == 1, "Result should separate unsupported and successful changes.");
}

static Task TestDrift()
{
    var profile = new PluginProfile { Name = "Questing" };
    profile.SetState("Managed", "Managed", ProfilePluginState.Enable);
    var detector = new DriftDetector(new PluginSafetyPolicy());
    var installed = new[] { Plugin("Managed", true), Plugin("Ignored", false) };

    Assert(detector.Evaluate(profile, installed).State == DriftState.Matched, "Matching managed state should match.");
    installed = new[] { Plugin("Managed", false), Plugin("Ignored", true) };
    Assert(detector.Evaluate(profile, installed).State == DriftState.Drifted, "Managed state change should drift.");
    profile.SetState("Managed", "Managed", ProfilePluginState.LeaveAlone);
    Assert(detector.Evaluate(profile, installed).State == DriftState.Matched, "Leave Alone should never drift.");
    return Task.CompletedTask;
}

static Task TestProfileBar()
{
    var config = new ProfileConfigurationData();
    var service = new ProfileService(config, new PluginSafetyPolicy(), () => {});
    service.TryCreateBlank("Hunts", out var applied, out _);
    applied!.SetState("Managed", "Managed", ProfilePluginState.Enable);
    service.MarkApplied(applied.Id);
    service.TryCreateBlank("Raid editor selection", out _, out _);
    var detector = new DriftDetector(new PluginSafetyPolicy());
    var matched = detector.Evaluate(service.LastAppliedProfile, new[] { Plugin("Managed", true) });
    var label = ProfileBarPresentation.Create(service.LastAppliedProfile, matched);
    Assert(label.Text == "Profiles: Hunts" && !label.Text.Contains("Raid"), "Editor selection must not imply application.");
    var drifted = detector.Evaluate(applied, new[] { Plugin("Managed", false) });
    Assert(ProfileBarPresentation.Create(applied, drifted).Text.EndsWith(" !"), "Drift must warn.");
    Assert(ProfileBarPresentation.Create(applied, matched, applyProblems: true).Text.EndsWith(" !"), "Partial apply must warn even if current states match.");
    Assert(ProfileBarPresentation.Create(applied, matched, true, "Next").Text == "Profiles: applying", "In-progress apply must not claim completion.");
    Assert(ProfileBarPresentation.Create(null, detector.Evaluate(null, [])).Text == "Profiles: none", "No applied profile must be explicit.");
    var round = JsonSerializer.Deserialize<ProfileConfigurationData>(JsonSerializer.Serialize(config))!;
    var restarted = new ProfileService(round, new PluginSafetyPolicy(), () => {});
    Assert(ProfileBarPresentation.Create(restarted.LastAppliedProfile, drifted).Text == "Profiles: Hunts !", "Restart must not imply saved states were re-applied.");
    applied.Name = new string('x', 64) + "\n";
    var longName = ProfileBarPresentation.Create(applied, matched);
    Assert(longName.Text.Length < 40 && !longName.Text.Contains('\n'), "Long/control names must remain bounded plain text.");
    service.Delete(applied);
    Assert(service.LastAppliedProfile is null, "Deleting applied profile must clear display source.");
    return Task.CompletedTask;
}

static Task TestProfileBarPreference()
{
    Assert(!new ProfileConfigurationData().ShowProfileInServerInfoBar, "Existing users default OFF.");
    var old = JsonSerializer.Deserialize<ProfileConfigurationData>("{\"Version\":3}")!;
    Assert(!old.ShowProfileInServerInfoBar, "Missing preference must stay OFF.");
    old.ShowProfileInServerInfoBar = true;
    Assert(JsonSerializer.Deserialize<ProfileConfigurationData>(JsonSerializer.Serialize(old))!.ShowProfileInServerInfoBar,
        "Display option must persist.");
    return Task.CompletedTask;
}

static InstalledPluginInfo Plugin(string name, bool loaded)
    => new(name, name, loaded, true, false, false, false, false, false);

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class FakeRuntime(params InstalledPluginInfo[] installed) : IPluginRuntime
{
    private readonly Dictionary<string, InstalledPluginInfo> plugins = installed.ToDictionary(
        plugin => plugin.InternalName,
        StringComparer.OrdinalIgnoreCase);

    public List<string> Calls { get; } = [];

    public HashSet<string> Fail { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void Install(InstalledPluginInfo plugin) => plugins[plugin.InternalName] = plugin;

    public Task<IReadOnlyList<InstalledPluginInfo>> GetInstalledPluginsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<InstalledPluginInfo>>(plugins.Values.ToArray());
    }

    public Task<PluginSwitchResult> SetStateAsync(string internalName, bool enabled, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Calls.Add($"{internalName}:{enabled}");
        if (Fail.Contains(internalName))
            return Task.FromResult(PluginSwitchResult.Failed("Simulated failure."));

        plugins[internalName] = plugins[internalName] with { IsLoaded = enabled };
        return Task.FromResult(PluginSwitchResult.Succeeded());
    }
}
