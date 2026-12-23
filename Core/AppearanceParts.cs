using System.Text.Json;
using SentinelProfiles.Models;

namespace SentinelProfiles.Core;

// Only a fixed provider set can exchange bounded cosmetic snapshots. No channel,
// method, discovery record, owner identifier or activation permission is saved.
internal static class AppearanceParts
{
    internal static readonly (string Id,string Label,string Channel)[] Targets =
    [
        ("tracker","Achievement tracker","SentinelHUD.GoalTracker.v1"),
        ("pins","Pinned Goals window","SentinelGoals.Pins.v1"),
        ("prism","Prism settings","SentinelPrism.Control.v1")
    ];

    internal static string? Get(PluginProfile p,string id) => id switch
    {
        "tracker"=>p.TrackerAppearance,"pins"=>p.PinsAppearance,"prism"=>p.PrismAppearance,_=>null
    };
    internal static bool Any(PluginProfile p)=>p.TrackerAppearance!=null || p.PinsAppearance!=null || p.PrismAppearance!=null;

    internal static bool Edit(PluginProfile p,string id,bool remove,Func<string,string,string?> request)
    {
        var target=Targets.FirstOrDefault(x=>x.Id==id);
        if(target.Channel==null)return false;
        string? json=null;
        if(!remove)
        {
            try { json=request(target.Channel,"capture"); }
            catch { return false; }
            if(!AppearanceData.Valid(id,json))return false;
        }
        if(id=="tracker")p.TrackerAppearance=json;
        else if(id=="pins")p.PinsAppearance=json;
        else p.PrismAppearance=json;
        return true;
    }

    internal static IEnumerable<string> Restore(PluginProfile profile,bool eligible,Func<string,string,string?> request)
    {
        foreach(var (id,label,channel) in Targets)
        {
            if(Get(profile,id) is not {} capture)continue;
            bool ok=false;
            if(eligible && AppearanceData.Valid(id,capture))
            {
                try
                {
                    var result=request(channel,(id=="prism"?"restore:":"set:")+capture);
                    if(result is {Length:>1 and <=262144})
                    {
                        using var doc=JsonDocument.Parse(result,new(){MaxDepth=12,AllowDuplicateProperties=false});
                        ok=doc.RootElement.ValueKind==JsonValueKind.Object &&
                            doc.RootElement.TryGetProperty(id=="prism"?"Options":"Enabled",out _);
                    }
                }
                catch { /* The next independent provider may still be available. */ }
            }
            yield return label+(ok?" applied.":" skipped. Check the plugin and login state.");
        }
    }
}
