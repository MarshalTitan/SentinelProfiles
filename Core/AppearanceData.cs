using System.Text.Json;

namespace SentinelProfiles.Core;

// v1 cosmetic snapshots only. Status, report text, character links, sharing
// permissions and native write approval must never travel with a backup.
internal static class AppearanceData
{
    internal static bool Valid(string id,string? json)
    {
        if(json is not {Length:>1 and <=16384})return false;
        try
        {
            using var doc=JsonDocument.Parse(json,new(){MaxDepth=5,AllowDuplicateProperties=false});
            var obj=doc.RootElement;
            if(obj.ValueKind!=JsonValueKind.Object)return false;
            return id switch
            {
                "pins"=>obj.EnumerateObject().Count()==1 && obj.TryGetProperty("Enabled",out var on) && Flag(on),
                "tracker"=>obj.TryGetProperty("Enabled",out _) && obj.TryGetProperty("X",out _) && obj.TryGetProperty("Y",out _) &&
                    obj.EnumerateObject().All(x=>x.Name switch
                    {
                        "Enabled" or "Locked" or "Background" or "Border" or "Names" or "Progress" or "Daily" or
                        "Bars" or "Compact" or "PerCharacter"=>Flag(x.Value),
                        "Scale"=>Range(x.Value,.5,2),"TextSize"=>Range(x.Value,.7,1.8),
                        "X" or "Y" or "Opacity"=>Range(x.Value,0,1),"Maximum"=>Integer(x.Value,1,10),
                        _=>false
                    }),
                "prism"=>obj.TryGetProperty("Finish",out _) && obj.TryGetProperty("Groups",out _) &&
                    obj.EnumerateObject().All(x=>x.Name switch
                    {
                        "Finish"=>Finish(x.Value),
                        "Groups"=>x.Value.ValueKind==JsonValueKind.Array && x.Value.GetArrayLength()<=256 &&
                            x.Value.EnumerateArray().All(v=>Label(v,false)),
                        "Interval"=>Integer(x.Value,100,2000),"CrowdLimit"=>Integer(x.Value,10,150),"Mode"=>Integer(x.Value,0,2),
                        "PreLogin" or "GlobalBeforeLogin" or "CharacterAppearance" or "RememberLast" or "RestoreGlobal" or
                        "BackgroundEconomy" or "Preload" or "Discovery" or "Automatic" or "NewWindows" or "Controls" or
                        "Textures" or "Variations" or "Partial" or "AfterUpdate" or "Remember" or "Notify" or "ReportUnsupported" or
                        "Combat" or "Crowded" or "Buttons" or "CrystalIcons" or "CrystalJobIcons" or "Tabs" or "Rails" or
                        "ReadableText" or "StrongText" or "Checks" or "Panels" or "PackOnly" or "Sync"=>Flag(x.Value),
                        _=>false
                    }),
                _=>false
            };
        }
        catch(JsonException){return false;}
    }

    private static bool Flag(JsonElement v)=>v.ValueKind is JsonValueKind.True or JsonValueKind.False;
    private static bool Integer(JsonElement v,int min,int max)=>v.ValueKind==JsonValueKind.Number &&
        v.TryGetInt32(out var number) && number>=min && number<=max;
    private static bool Range(JsonElement v,double min,double max)=>v.ValueKind==JsonValueKind.Number &&
        v.TryGetDouble(out var number) && number>=min && number<=max;
    private static bool Label(JsonElement v,bool spaces)=>v.ValueKind==JsonValueKind.String &&
        v.GetString() is {Length:>0 and <=64} text && text.All(c=>char.IsAsciiLetterOrDigit(c) || c is '-' or '_' || spaces && c==' ');
    private static bool Finish(JsonElement v)=>v.ValueKind==JsonValueKind.Object && v.TryGetProperty("Theme",out _) &&
        v.EnumerateObject().All(x=>x.Name switch
        {
            "Schema"=>Integer(x.Value,1,1),"Theme"=>Label(x.Value,true),"ReducedMotion"=>Flag(x.Value),
            "Tint" or "Accent"=>Integer(x.Value,0,0xffffff),"Speed"=>Integer(x.Value,25,300),
            "Quality"=>Integer(x.Value,0,3),"Opacity"=>Integer(x.Value,40,100),
            "Frost" or "Contrast" or "Border" or "Reflection" or "Shadow" or "Rounding" or "Hover" or "Saturation"=>Integer(x.Value,0,100),
            _=>false
        });
}
