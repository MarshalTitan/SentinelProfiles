using System.Text.Json;
using SentinelProfiles.Models;

namespace SentinelProfiles.Core;

// Only a fixed provider set can exchange bounded cosmetic snapshots. No channel,
// method, discovery record, owner identifier or activation permission is saved.
internal static class AppearanceParts
{
    // Shared HUD appearance is local to SentinelCore, even without renderers.
    // Import validates without applying when its second argument is false.
    internal sealed record Studio(Func<string> Export,Func<string,bool,bool> Import);

    internal static readonly (string Id,string Label,string? Channel)[] Targets =
    [
        ("tracker","Achievement tracker","SentinelHUD.GoalTracker.v1"),
        ("pins","Pinned Goals window","SentinelGoals.Pins.v1"),
        ("prism","Prism settings","SentinelPrism.Control.v1"),
        ("studio","HUD elements and rendering",null)
    ];

    internal static string? Get(PluginProfile p,string id) => id switch
    {
        "tracker"=>p.TrackerAppearance,"pins"=>p.PinsAppearance,"prism"=>p.PrismAppearance,
        "studio"=>p.StudioAppearance,_=>null
    };
    internal static bool Any(PluginProfile p)=>Targets.Any(t=>Get(p,t.Id)!=null);

    internal static bool Edit(PluginProfile p,string id,bool remove,Func<string,string,string?> request,Studio studio)
    {
        var target=Targets.FirstOrDefault(x=>x.Id==id);
        if(id=="studio")
        {
            if(remove){p.StudioAppearance=null;return true;}
            try
            {
                var data=studio.Export();
                if(data is not {Length:>1 and <=16384} || !studio.Import(data,false))return false;
                p.StudioAppearance=data;
                return true;
            }
            catch { return false; }
        }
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

    internal static IEnumerable<string> Restore(PluginProfile profile,bool eligible,Func<string,string,string?> request,Studio studio)
    {
        foreach(var (id,label,channel) in Targets)
        {
            if(Get(profile,id) is not {} capture)continue;
            bool ok=false;
            if(id=="studio")
            {
                try { ok=eligible && capture.Length is >1 and <=16384 && studio.Import(capture,true); }
                catch { /* The character may have changed during the review. */ }
            }
            else if(eligible && channel!=null && AppearanceData.Valid(id,capture))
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
