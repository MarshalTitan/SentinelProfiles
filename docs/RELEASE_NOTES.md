# Sentinel Profiles 0.2.4.0

In **Compare, layouts and history → Associated layouts**, capture Prism settings, the compact achievement tracker or the separate Pinned Goals window. These optional choices stay with each profile and its snapshots. You can also link them from **Hub → Appearance → Profiles and backups**.

Review the settings before applying. They are restored once, after the profile succeeds on the same logged-in character. HUD layout restoration precedes the optional tracker settings. A missing provider is skipped. A profile never grants native UI write approval or permission to share achievement data. Existing profiles keep their behavior unless you explicitly attach settings.

# Sentinel Profiles 0.2.3.1

Choose **Prism / Liquid Crystal** in the window theme picker or apply it across plugins from Sentinel Hub. The blue-violet glass, bright text and cyan controls match the default Sentinel Prism finish. Your current appearance stays selected until you change it.

# Sentinel Profiles 0.2.3.0

Compare managed plugin rules with a second profile and the live client. Review UI changes before applying them. Commands prompt for confirmation when a plugin has changed since verification or a saved theme or layout would be restored. Review undo reverses only the last verified switches in this session, skipping unsupported and manually reversed changes.

Save up to 20 local snapshots and inspect the last 100 applications, including problems. Capture Hub dashboard and Quick Launch settings or a HUD layout in the editor. These optional associations apply once after successful verification. Finish layout editing first and keep HUD locked for restoration. Missing integrations leave existing layouts alone.

Adds local issue reporting through Rewind and a validated preferences backup with SentinelCore 0.9.0.0. Settings backups exclude plugin rules, history and character information.

---

# Sentinel Profiles 0.2.2.2

In the Modern editor, loaded plugins receive an emerald row. Optional disabled and missing plugins keep a neutral row. The Current State column reports Unknown when discovery is unavailable. The separate Profile State controls still determine what happens on Apply.

This release uses SentinelCore 0.6.1.1. Saved profiles, theme preferences, self-protection and manual apply behavior are unchanged.

---

# Sentinel Profiles 0.2.2.1

The Dalamud installer and the packaged plugin now use the same Obsidian shield icon. This update preserves your settings and existing plugin behavior.

---

# Sentinel Profiles 0.2.2.0

Modern 3 Obsidian is the initial layout on a fresh installation. Change themes under Appearance. Text size, sidebar style and reduced motion are saved for Obsidian. The quick switch menu follows the selected theme. Saved Classic and Modern 2 preferences, profiles, server info settings and application policy are preserved.

### Validation

The public 0.2.2.0 ZIP includes both verified SentinelCore 0.5.1.1 libraries. Native ImGui tests with simulated profiles covered the editor, appearance controls, profile dialogs and quick switch menu. At 1080p, 1440p and 4K, pointer input minimized and restored the window with its expanded dimensions intact. The text size slider and theme selector each triggered a settings save. In-game checks should cover actual profile changes, server info placement and controller focus.

# Navigation polish - 0.2.1.17

Mouse activation now clears rounded focus/hover decoration after pointer exit; keyboard/controller focus keeps its visible cue. Native focus and button callbacks are unchanged.

Uses compatible SentinelCore UI 0.4.1.3, source `0d59460cc592f1589600e11e4e9e04478667b629`. Existing Modern sidebar icons have borderless idle states, persistent rounded selection, soft animated hover highlights and padded translucent tooltip bubbles. Custom minimize/restore controls use drawn down/up chevrons; close uses a more visible X. Native hit areas, keyboard/controller focus, window dragging, saved placement and callbacks remain intact. Headers follow the selected page. Classic and plugin functionality are preserved.

Dependency packages are restored from the immutable release and SHA-256 checked before locked restore. Locks record the release SHA-512 values. Automated builds/native UI/persistence checks are recorded in the coordinated Sentinel report. Actual FFXIV visual acceptance remains separate from native renderer checks.

---

# 0.2.1.15

Privacy maintenance: bundle Core 0.3.1.1 with project copyright attribution. Runtime source, configuration, and gameplay behavior are unchanged.

# Sentinel Profiles 0.2.1.14

Fixes an editor crash when Dalamud's local SQLite configuration database briefly reports "database is locked" during a profile selection or other settings save. The new save queue keeps the latest configuration in memory, retries with bounded backoff, and confirms recovery after a prolonged lock. An unresolved lock reports that settings remain unsaved rather than silently claiming persistence. Unrelated database/write errors are not swallowed.

This does not synchronize profiles between computers or FFXIV characters. The editor selection remains local configuration; profile application and restart behavior are unchanged. Core retry tests and installable-package validation run in CI; a live SQLite contention scenario remains to be tested in game.
