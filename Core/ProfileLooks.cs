using System.Buffers.Binary;
using System.Security.Cryptography;
using SentinelProfiles.Models;

namespace SentinelProfiles.Core;

/// <summary>One-shot cosmetic restores. Login never activates a profile or changes plugin states.</summary>
public sealed class ProfileLooks
{
    private readonly Dictionary<string, string> characters;
    private ulong contentId;
    private string? key;
    private string? requested;
    private (Guid Profile, string? Json)? pending;

    public ProfileLooks(ProfileConfigurationData data) => characters = data.CharacterAppearances ??= [];
    public bool LoggedIn => key != null;
    public string? Character => key == null ? null : characters.GetValueOrDefault(key);
    public string Feedback { get; set; } = "";

    public void SetCharacter(string? json)
    {
        if (key == null) return;
        if (string.IsNullOrEmpty(json)) characters.Remove(key);
        else characters[key] = json;
    }

    public void Request(string json) => requested = json;

    // Evaluate only on a real identity change or an explicit Restore. Do not
    // keep reapplying a theme over subsequent edits in Hub.
    public string? Update(ulong id)
    {
        if (contentId != id)
        {
            contentId = id;
            requested = null;
            pending = null;
            Feedback = "";
            key = null;
            if (id == 0) return null;
            Span<byte> input = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(input, id);
            key = Convert.ToHexString(SHA256.HashData(input));
            return Character;
        }
        var next = requested;
        requested = null;
        return next;
    }

    // Snapshot before asynchronous plugin changes so later edits or a
    // character switch cannot attach a different look to this operation.
    public void Begin(PluginProfile profile) => pending = (profile.Id, profile.AppearanceJson);
    public string? Complete(Guid profile, bool succeeded)
    {
        var start = pending;
        pending = null;
        return succeeded && start is { } saved && saved.Profile == profile ? saved.Json : null;
    }
}
