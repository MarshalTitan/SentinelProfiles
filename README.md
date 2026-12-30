# Sentinel Profiles

## Appearance controls in 0.2.5.1

Reviewed Prism backups accept automatic text contrast and stronger lettering. Restoring an earlier backup keeps the current contrast preferences. Existing HUD Studio attachments, native approval and profile associations stay unchanged.

## Shared HUD appearance

Open **Compare, layouts and history → Associated layouts** and choose **Capture HUD elements and rendering**. The same action is available from **Hub → Appearance → Profiles and backups**. It records the character’s shared Prism and HUD styling, theme inheritance and rendering choices. Capturing settings leaves live appearance unchanged. A saved profile or snapshot retains its copy until you replace or detach it.

A successful review applies these settings once on the same logged-in character, after any saved HUD layout and Prism settings. The shared store is available even with Hub, HUD and Prism closed or unloaded. The active renderers use the restored preferences when available. Missing or invalid settings are skipped. Profiles cannot grant native write consent through a HUD appearance attachment. Visibility, layout, presets and tracker preferences remain separate.

## Other appearance settings

In **Compare, layouts and history → Associated layouts**, capture Prism settings, the compact achievement tracker or the separate Pinned Goals window. These optional choices stay with each profile and its snapshots. You can also link them from **Hub → Appearance → Profiles and backups**.

Review the settings before applying. They are restored once, after the profile succeeds on the same logged-in character. HUD layout restoration precedes the optional tracker settings. A missing provider is skipped. A profile never grants native UI write approval or permission to share achievement data. Existing profiles keep their behavior unless you explicitly attach settings.

## Install or update

In **Dalamud Settings → Experimental → Custom Plugin Repositories**, add `https://raw.githubusercontent.com/MarshalTitan/Sentinel/main/repo.json` once and save. Open `/xlplugins`, search for **Sentinel Profiles** and choose **Install** or **Update**. The package includes its SentinelCore libraries.

To rebuild an installed version, open the [release tags](https://github.com/MarshalTitan/SentinelProfiles/tags) and check out `v` followed by the four-part version shown in Dalamud. Use the dependency files and [validation workflow](.github/workflows/build.yml) from that tag.

<p align="center">
  <img src="assets/icon.png" alt="Sentinel Profiles crest" width="256" height="256">
</p>

Sentinel Profiles is a standalone Dalamud plugin for creating named, manually
applied plugin configurations. It discovers the user's installed plugins at
runtime and gives every plugin one of three literal states:

- **Enable** — ensure the plugin is loaded when the profile is applied.
- **Leave Alone** — do not change the plugin's current state.
- **Disable** — ensure the plugin is unloaded when the profile is applied.

Profiles are switches, not continuous enforcement. After applying one, users
remain free to change plugins manually. Sentinel Profiles remembers the last
profile applied and reports whether its explicitly managed plugins still match.

In the Modern editor, emerald rows show currently loaded plugins. Grey rows
can be disabled, missing or awaiting a fresh scan. The Current State column
explains which applies. Profile State shows what the next Apply will do.

## Features

- Discovers installed plugins dynamically from Dalamud's public
  `IDalamudPluginInterface.InstalledPlugins` API.
- Uses stable plugin `InternalName` values for persistence and reconnects rules
  automatically when a missing plugin is reinstalled.
- Preserves missing-plugin rules and shows them as **Missing / Not Installed**.
- Uses a clear segmented **Enable | Leave Alone | Disable** editor alongside a
  separately displayed live enabled/disabled state.
- Supports search, managed/state/missing filters, multi-select, and bulk edits.
- Creates Blank Profiles, independent duplicates, and full Capture Current
  Setup snapshots.
- Applies required disables first, then required enables, verifies every
  transition, and continues after individual failures.
- Reports enabled, disabled, already-correct, left-alone, missing, unsupported,
  and failed results without rolling back successful changes.
- Detects drift only from explicit Enable/Disable rules. Leave Alone never
  contributes to drift.
- Uses **Modern 3 Obsidian** on fresh installations. The editor and quick menu
  follow the shared theme, including Crystal, Imperial and Hub custom presets.
- Keeps existing theme settings and migrates schema-one users to Classic.
  Theme changes preserve profile rules, the selected and last-applied profiles,
  the server info setting and saved window dimensions.
- Includes SentinelCore.UI in the plugin package. The editor and server info
  quick switch menu work without another installed Sentinel plugin.
- Protects `SentinelProfiles` from being configured for self-unload. The safety
  policy is centralized so more protected InternalNames can be added later.
- Sends cosmetic changes through SentinelCore when you restore a saved theme.

## Profile and character themes

Choose an appearance, select a profile and open **Appearance → Profile and
character themes**. In Classic, open **Profile and character themes** in
the main window. Use **Save current** under the profile to capture a copy of
the current Profiles theme. Applying that profile successfully restores its
theme across Sentinel. With Hub active, this replaces the global appearance
and **clears individual theme overrides**, just like **Apply to All Plugins**.
A blank profile leaves the current look alone. A duplicate receives
its own copy. Editing or deleting the original Hub preset does not change it.

Use the separate character row to restore a theme once at login or when
Profiles loads. Login never changes plugin enablement. A later profile
application or manual change can replace the look. **Restore** applies only
the appearance. **Forget** removes the binding without changing the current
theme. A character without a binding keeps the active theme.

Hub distributes changes when available. Without Hub, the shared interface
reaches loaded compatible Sentinel plugins. Theme snapshots contain cosmetic
settings only. Character associations use a local digest and remain outside
the theme and the Hub profile summary.

## Responsive configuration UI (0.2.1.3)

Both themes support a 680 × 560 logical-pixel minimum, scaled by Dalamud's UI
scale. Profile actions and editor content scroll vertically; long names and
feedback wrap. Narrow plugin tables combine details into one column and stack
the three state buttons when their measured labels do not fit side by side.
Existing window identity, saved position/size, minimize/restore state, profile
rules, and native temporary switching commands are preserved.

Core UI inspection: all UI C# source blobs in published tags `v0.4.0.0` and
`v0.4.1.0` match `v0.3.1.0`. This repair therefore reuses the pinned shared UI
package without pulling in unrelated navigation foundations. No local shell,
palette, card, or settings-row renderer was added.

Automated checks cover state-control fit at multiple scales and fonts plus the
existing behavior suite. See [UI validation](docs/UI_VALIDATION.md) for the
remaining in-game visual, saved-geometry, and input checks. The known temporary
override/reset-on-restart behavior is a separate issue, unchanged by this repair.

## Resizable profile dialogs (0.2.1.4)

Create, Rename, and Delete open as resizable dialogs. Each starts at a size
bounded by the current display, and long content remains reachable by scrolling.
Fields and action buttons use the dialog's current width. The main configuration
window and saved profile settings are unaffected.

## Profile dialog spacing (0.2.1.5)

The Create, Rename, and Delete dialogs use a small internal inset in both
themes. Their fields, descriptions, and buttons remain aligned while the
dialogs are resized or scrolled.

## Compact Profile State buttons (0.2.1.6)

The three Profile State choices sit beside each other at the supported minimum
window width, keeping plugin rows short. Button widths follow each label's
measured text and use compact spacing. At still narrower transient widths,
they stack to keep every choice reachable. Bulk state choices use the same
fit rule.

## Plugin shortcuts (0.2.1.9)

Installed plugin rows offer **Open** and **Settings** using Dalamud's public
plugin UI actions. Buttons are disabled when a plugin is missing, unloaded, or
does not provide the corresponding window. Names and buttons share a row when
they fit and reflow at narrower widths. These shortcuts do not change profile
rules or load states.

## Profile order and quick switching (0.2.1.14)

Drag saved profiles to reorder the sidebar without interrupting the editor; their order persists with the existing
configuration. Move Up and Move Down provide keyboard/controller alternatives.
Installed plugins still sort before missing plugins in the editor.

The optional **Profiles: ...** server-info entry toggles a small, scrollable
Sentinel-styled profile list without a title bar. The picker is hosted by the
same Dalamud window system as the editor so its profile choices and Open Profiles
button receive normal mouse and controller focus. It closes after seven seconds
without interaction; pointer motion, scrolling, or navigation in the picker
restart the timer. Choosing a profile applies it immediately with the existing
switching engine, without opening the editor; unavailable controls are disabled
while an application is underway. **Open Profiles** opens the full editor.
Plugin Open and Settings buttons carry inline vector icons with measured spacing
so their labels stay clear at supported narrow window widths.

When Dalamud's local configuration database is temporarily locked, Profiles
keeps the latest edits in memory and retries saving with backoff. A persistent
lock displays an unsaved-settings warning; successful recovery confirms the
pending save. A save is attempted once more when the plugin unloads.

## Commands

- `/sprofiles` — open or toggle the main window
- `/sprofiles apply <profile name>` — apply a profile (quotes are optional)
- `/sprofiles reapply` — reapply the last-applied profile
- `/sprofiles list` — list saved profiles
- `/sprofiles help` — show command help

The graphical interface is the primary workflow; commands are optional.

## Creating and applying a profile

1. Run `/sprofiles` and choose **New Profile**.
2. Choose **Create Blank Profile** for a focused profile where everything starts
   as literal Leave Alone. This is the recommended normal mode.
3. Alternatively, choose **Capture Current Setup** to record every installed
   plugin. This creates an intentionally aggressive full snapshot.
4. Click Enable, Leave Alone, or Disable for the desired installed-plugin rows.
5. Click **Apply _Profile Name_**. Editing alone never changes live plugins.
6. Use **Reapply Profile** if the status later reports **Modified / Drifted**.

## Switching implementation and compatibility

Dalamud API 15 publicly exposes installed-plugin discovery and state change
events, but `IExposedPlugin` does not expose load or unload methods. Sentinel
Profiles therefore isolates switching behind `IPluginRuntime` and uses Dalamud's
native public temporary commands:

- `/xldisableplugintemp "InternalName"`
- `/xlenableplugintemp "InternalName"`

These commands apply an ephemeral override through Dalamud's own collection
manager, then load or unload the plugin. They intentionally do **not** rewrite
the user's persistent native collection definitions. Overrides reset when the
game restarts or when the plugin's state is changed in Dalamud's installer; the
stored Sentinel Profile remains available to apply again, and drift status
truthfully reflects the current live state.

Every transition is dispatched on the framework thread and must be confirmed by
Dalamud's `ActivePluginsChanged` event plus the public `IsLoaded` state within a
bounded timeout. Missing commands, API changes, rejected operations, timeouts,
and exceptions fail safely and are reported without crashing or stopping
unrelated transitions.

Plugins that declare `SupportsProfiles = false`, are banned, outdated,
decommissioned, or orphaned are visibly marked unsupported. A plugin assigned to
multiple native Dalamud collections can be rejected by Dalamud's native command;
API 15 does not expose collection membership for arbitrary installed plugins, so
Sentinel Profiles identifies that condition through a verified timeout and
directs the user to `/xllog` for Dalamud's exact native error.

The public manifest surface is marked for change in a future Dalamud API. If
Dalamud changes or removes it, the adapter is expected to fail closed until it is
updated; profile data and the rest of the UI remain isolated from that risk.

## Building

Requirements:

- .NET 10 SDK
- XIVLauncher/Dalamud API 15 development files

```powershell
./.github/scripts/Prepare-NavigationCore.ps1
dotnet restore SentinelProfiles.csproj --locked-mode
dotnet run --project SentinelProfiles.Core.Tests/SentinelProfiles.Core.Tests.csproj -c Release
dotnet build SentinelProfiles.csproj -c Release --no-restore
```

The installable package is written to:

```text
bin/Release/SentinelProfiles/latest.zip
```

## Architecture

- `Models/` — serializable profile, sparse tri-state entry, configuration, and
  installed-plugin snapshots.
- `Core/ProfileService.cs` — profile creation, capture, rename, duplicate,
  deletion, normalization, and case-insensitive name rules.
- `Core/ProfileApplicationEngine.cs` — testable planning, disable-before-enable
  execution, failure isolation, and final verification.
- `Core/DriftDetector.cs` — literal explicit-rule matching.
- `Services/InstalledPluginDiscoveryService.cs` — dynamic Dalamud inventory.
- `Services/NativeCommandPluginRuntime.cs` — isolated switching compatibility
  boundary with no reflection or internal Dalamud type references.
- `Services/ApplicationCoordinator.cs` — lifecycle, progress, results, and
  shutdown cancellation.
- `UI/MainWindow.cs` — profile list, editor, bulk controls, status, and reports.
- `UI/MainWindow.Obsidian.cs` — shared Obsidian shell and scrollable editor panels.
- `sentinelcore-packages.json` — SentinelCore package versions and SHA-256 hashes.
  Run `.github/scripts/Prepare-NavigationCore.ps1` before restoring locked packages.
- `SentinelProfiles.Core.Tests/` — dependency-free executable core test suite.

## Project boundaries

This repository owns Sentinel Profiles source, workflows, assets, release
packages, and its authoritative `repo.json`. The central `MarshalTitan/Sentinel`
catalog is reconciled by the configured `plugin-released` notification workflow.

## AI development disclosure

The initial implementation was created with substantial AI assistance. The
core logic and release package are automatically tested, but live in-game
validation is still required for the current Dalamud build and each user's
installed-plugin set.


### Profile reviews

Open **Compare, layouts and history** in the profile editor to compare rules, review the latest undo, link layouts or save a private snapshot. A snapshot restores as a new profile. Use **New Profile** and **Capture Current Setup** to capture installed plugin states. Use Appearance for saved theme preferences. Hub and Sentinel HUD must be available when their associated layouts are captured and restored. Hub includes the dashboard and Quick Launch. Layout and theme changes are one-time actions after a successful apply. Undo only covers verified plugin switches.

Applying from the UI opens a confirmation preview. Commands request review when they conflict with subsequent plugin changes or include layout or theme associations. An unavailable or changed plugin list invalidates a preview. The last 100 applications and 20 local snapshots are retained. Rewind reports stay local. Hub preference exports contain only numeric and toggle preferences.
