namespace SentinelProfiles.Models;

[Serializable]
public sealed class PluginProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    /// <summary>Optional standalone SentinelCore theme JSON. A blank value leaves the appearance alone.</summary>
    public string? TrackerAppearance { get; set; }
    public string? PinsAppearance { get; set; }
    public string? PrismAppearance { get; set; }
    public string? StudioAppearance { get; set; }
    public string? HubLayout { get; set; }
    public string? HudLayout { get; set; }
    public string? AppearanceJson { get; set; }

    /// <summary>
    /// Sparse map keyed by stable Dalamud InternalName. Leave Alone entries are omitted.
    /// </summary>
    public Dictionary<string, ProfilePluginEntry> PluginStates { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public ProfilePluginState GetState(string internalName)
        => PluginStates.TryGetValue(internalName, out var entry)
            ? entry.State
            : ProfilePluginState.LeaveAlone;

    public void SetState(string internalName, string displayName, ProfilePluginState state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(internalName);

        if (state == ProfilePluginState.LeaveAlone)
        {
            PluginStates.Remove(internalName);
            return;
        }

        PluginStates[internalName] = new ProfilePluginEntry
        {
            State = state,
            LastKnownDisplayName = string.IsNullOrWhiteSpace(displayName) ? internalName : displayName,
        };
    }

    public PluginProfile Clone(string name) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        AppearanceJson = AppearanceJson,
        TrackerAppearance = TrackerAppearance,
        PinsAppearance = PinsAppearance,
        PrismAppearance = PrismAppearance,
        StudioAppearance = StudioAppearance,
        HubLayout = HubLayout,
        HudLayout = HudLayout,
        PluginStates = PluginStates.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Clone(),
            StringComparer.OrdinalIgnoreCase),
    };
}
