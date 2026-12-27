using System.Text.Json;
using SentinelCore.UI;
using SentinelProfiles.Core;
using SentinelProfiles.Models;

namespace SentinelProfiles;

public sealed partial class Plugin
{
    private static readonly AppearanceParts.Studio Studio = new(HudStudio.Export,HudStudio.Import);

    internal static bool EditLook(PluginProfile profile,string id,bool remove)
        => AppearanceParts.Edit(profile,id,remove,ExchangeLook,Studio);

    private static string? ExchangeLook(string channel,string command)
    {
        var ipc=PluginInterface.GetIpcSubscriber<string,string>(channel);
        return ipc.HasFunction ? ipc.InvokeFunc(command) : null;
    }

    // Only current profile metadata leaves Profiles. Hub may request a capture
    // or detach an association, but cannot supply values or execute switches.
    private string AppearanceRequest(string command)
    {
        if (!Framework.IsInFrameworkUpdateThread || command is not {Length:>0 and <100} ||
            CurrentOwner==0 || applicationCoordinator.IsBusy) return "";
        var parts=command.Split(':');
        if(parts.Length is <2 or >3 || !Guid.TryParseExact(parts[1],"D",out var id) || Profiles.Find(id) is not {} profile)return "";
        if(parts.Length==3)
        {
            if(parts[0] is not ("capture" or "remove") ||
                !EditLook(profile,parts[2],parts[0]=="remove"))return "";
            SaveConfiguration();
        }
        else if(parts[0]=="review")mainWindow.Preview(profile);
        else if(parts[0]!="status")return "";
        return JsonSerializer.Serialize(new {Id=profile.Id.ToString("D"),Tracker=profile.TrackerAppearance!=null,
            Pins=profile.PinsAppearance!=null,Prism=profile.PrismAppearance!=null,Studio=profile.StudioAppearance!=null});
    }
}
