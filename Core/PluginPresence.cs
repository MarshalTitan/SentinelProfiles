using SentinelProfiles.Models;

namespace SentinelProfiles.Core;

public enum PluginPresence { Unknown, Missing, Disabled, Loaded }

public static class PluginPresencePolicy
{
    // A profile rule describes a future action. Only a fresh snapshot can establish current state.
    public static PluginPresence Resolve(bool available, InstalledPluginInfo? plugin)
        => !available ? PluginPresence.Unknown
            : plugin == null ? PluginPresence.Missing
            : plugin.IsLoaded ? PluginPresence.Loaded : PluginPresence.Disabled;
}
