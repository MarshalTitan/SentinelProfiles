using SentinelProfiles.Models;

namespace SentinelProfiles.Core;

public sealed record RuleDifference(string Id, ProfilePluginState Left, ProfilePluginState Right, bool? Live, string Note);
public sealed record ChangeLog(DateTime At,string Profile,int Enabled,int Disabled,int Unchanged,int Failed,
    string Layouts,string[] ProblemIds);

public static class Review
{
    public static RuleDifference[] Compare(PluginProfile selected,PluginProfile? other,
        IReadOnlyList<InstalledPluginInfo> snapshot,PluginSafetyPolicy policy)
    {
        var set=snapshot.GroupBy(x=>x.InternalName,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x=>x.Key,x=>x.First(),StringComparer.OrdinalIgnoreCase);
        return selected.PluginStates.Keys.Concat(other?.PluginStates.Keys.AsEnumerable()??[])
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)
            .Select(id=>{
                var live=set.GetValueOrDefault(id);
                var left=selected.GetState(id);
                var right=other?.GetState(id)??ProfilePluginState.LeaveAlone;
                var status=policy.IsProtected(id)?"Protected":live==null?"Unavailable":
                    left==ProfilePluginState.LeaveAlone?"Unmanaged":
                    (left==ProfilePluginState.Enable)==live.IsLoaded?"Already correct":
                    live.GetUnsupportedReason()??"Will change";
                return new RuleDifference(id,left,right,live?.IsLoaded,status);
            }).ToArray();
    }

    public static bool HasManualChanges(PluginProfile requested,Dictionary<string,bool> prior,
        IReadOnlyList<InstalledPluginInfo> current)
        =>current.Any(x=>prior.TryGetValue(x.InternalName,out var last) && x.IsLoaded!=last &&
            requested.GetState(x.InternalName)!=ProfilePluginState.LeaveAlone &&
            (requested.GetState(x.InternalName)==ProfilePluginState.Enable)!=x.IsLoaded);

    // Reverse only transitions sent by this run and verified against fresh observations.
    // Never infer a transition from final state alone.
    public static PluginProfile? Inverse(ProfileApplyResult result)
    {
        var inverse=new PluginProfile{Name="Undo "+result.ProfileName};
        foreach(var (id,wasEnabled) in result.ChangedFrom)
            inverse.SetState(id,id,wasEnabled?ProfilePluginState.Enable:ProfilePluginState.Disable);
        return inverse.PluginStates.Count>0?inverse:null;
    }

    public static PluginProfile? Eligible(PluginProfile? inverse,IReadOnlyList<InstalledPluginInfo> current)
    {
        if(inverse==null)return null;
        var undo=new PluginProfile{Name=inverse.Name};
        foreach(var item in current)
        {
            var prior=inverse.GetState(item.InternalName);
            if(prior==ProfilePluginState.LeaveAlone || (prior==ProfilePluginState.Enable)==item.IsLoaded ||
                item.GetUnsupportedReason()!=null)continue;
            undo.SetState(item.InternalName,item.DisplayName,prior);
        }
        return undo.PluginStates.Count>0?undo:null;
    }

    public static bool Same(PluginProfile? a,PluginProfile? b)
        =>a!=null && b!=null && a.PluginStates.Count==b.PluginStates.Count &&
            a.PluginStates.All(row=>b.GetState(row.Key)==row.Value.State) &&
            a.TrackerAppearance==b.TrackerAppearance && a.PinsAppearance==b.PinsAppearance &&
            a.PrismAppearance==b.PrismAppearance && a.StudioAppearance==b.StudioAppearance &&
            a.AppearanceJson==b.AppearanceJson && a.HubLayout==b.HubLayout && a.HudLayout==b.HudLayout;
}

public sealed record UiSnapshot(bool Bar,bool Internal,int Filter,float Opacity)
{
    public static string Capture(ProfileConfigurationData c)=>System.Text.Json.JsonSerializer.Serialize(
        new UiSnapshot(c.ShowProfileInServerInfoBar,c.ShowInternalNames,(int)c.EditorFilter,c.WindowOpacity));

    public static bool Restore(ProfileConfigurationData c,string data,bool apply)
    {
        try
        {
            var options=new System.Text.Json.JsonSerializerOptions{RespectRequiredConstructorParameters=true,
                UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
            var part=System.Text.Json.JsonSerializer.Deserialize<UiSnapshot>(data,options);
            if(part is not {Opacity:>=.1f and <=1} || !Enum.IsDefined((EditorFilter)part.Filter))return false;
            if(apply)
            {
                c.ShowProfileInServerInfoBar=part.Bar;c.ShowInternalNames=part.Internal;
                c.EditorFilter=(EditorFilter)part.Filter;c.WindowOpacity=part.Opacity;
            }
            return true;
        }
        catch(System.Text.Json.JsonException){return false;}
    }
}
