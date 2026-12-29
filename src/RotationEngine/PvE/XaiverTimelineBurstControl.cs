using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

[Flags]
public enum XaiverTimelineBurstLane { None=0, Sixty=1, OneTwenty=2 }

/// <summary>Temporary, author-selected burst control. It uses the existing floating-option
/// registry, never writes saved preferences, and never emits an action.</summary>
public readonly record struct XaiverTimelineBurstAction(XaiverTimelineBurstLane Lanes,bool Hold,int MaxMs=45_000);
public readonly record struct XaiverUcobOpeningNodes(bool Explicit,bool Enabled,XaiverTimelineBurstLane Lanes);

public static class XaiverTimelineBurstControls
{
    public const string HoldType="bursthold", ReleaseType="burstrelease";
    public const string Hold120Key="XaiverJobCombatOption:HoldBurst", Align60Key="tank-align-60",
        MeleeNo60Key="XaiverMeleeQuickOption:No60";
    public const int MaxHoldMs=120_000;
    public static XaiverTimelineBurstLane Supported(uint job) =>
        ((XaiverJobCombatOptions.Supported(job)&XaiverJobCombatOption.HoldBurst)!=0?XaiverTimelineBurstLane.OneTwenty:0) |
        (XaiverTankBurstPreparation.SupportsSixtySecondAlignment(job)||job is 20 or 22 or 30?XaiverTimelineBurstLane.Sixty:0);

    public static bool Valid(uint job,XaiverTimelineBurstLane lanes) =>
        lanes!=XaiverTimelineBurstLane.None && (lanes&~Supported(job))==0;

    private static readonly IReadOnlyDictionary<(uint,XaiverTimelineBurstLane),IReadOnlyList<XaiverTimelineJobOption>> cached =
        XaiverRoleLab.Jobs.SelectMany(j=>new[]{XaiverTimelineBurstLane.Sixty,XaiverTimelineBurstLane.OneTwenty,
            XaiverTimelineBurstLane.Sixty|XaiverTimelineBurstLane.OneTwenty}
            .Where(l=>Valid(j.Row,l)).Select(l=>(Key:(j.Row,l),Value:BuildOverrides(j.Row,l))))
            .ToDictionary(x=>x.Key,x=>x.Value);

    public static IReadOnlyList<XaiverTimelineJobOption> Overrides(uint job,XaiverTimelineBurstLane lanes) =>
        cached.TryGetValue((job,lanes&Supported(job)),out var list)?list:[];

    private static IReadOnlyList<XaiverTimelineJobOption> BuildOverrides(uint job,XaiverTimelineBurstLane lanes)
    {
        var list=new List<XaiverTimelineJobOption>();
        if(lanes.HasFlag(XaiverTimelineBurstLane.OneTwenty))list.Add(new(Hold120Key,false));
        if(lanes.HasFlag(XaiverTimelineBurstLane.Sixty))
        {
            if(XaiverTankBurstPreparation.SupportsSixtySecondAlignment(job))
            {
                list.Add(new(Align60Key,false));
                // Existing 60 option normally controls alignment only. The authored
                // delay node also disables the real starter skill families through
                // their existing registry descriptors, not through a global stop.
                uint[] starterKeys=job switch
                {
                    19=>[20,7383], 21=>[38], 32=>[3625,3639,3643,3641], 37=>[16138], _=>[]
                };
                foreach(var row in starterKeys)list.Add(new($"skill:{row}",false));
            }
            else list.Add(new(MeleeNo60Key,true)); // existing negative 60 toggle
        }
        return list.AsReadOnly();
    }

    // Existing ordinary job options already govern the ordinary planner. Explicit
    // queue/force does not normally respect saved automatic burst hold; only a
    // live authored temporary lease extends that gate to an unexecuted starter.
    public static bool HoldsExplicitStarter(uint job,uint row,uint adjusted,uint level,XaiverTimelineBurstLane lanes)
    {
        uint effective=adjusted==0?row:adjusted;
        if(lanes.HasFlag(XaiverTimelineBurstLane.OneTwenty) &&
            XaiverJobCombatOptions.BurstActionRows(job,level).Contains(effective))return true;
        if(!lanes.HasFlag(XaiverTimelineBurstLane.Sixty))return false;
        return job switch
        {
            20=>effective==7395, 22=>effective is 85 or 3555,
            30=>effective is 2264 or 2258 or 36958, _=>false // tanks use individual registry skill keys
        };
    }

    public static string Label(XaiverTimelineBurstLane lane) => lane switch
    {XaiverTimelineBurstLane.Sixty=>"60爆發",XaiverTimelineBurstLane.OneTwenty=>"120爆發",_=>"60／120爆發"};

    // V4 is intentionally a narrow observed profile. Extract only two explicit direct
    // policy nodes, not arbitrary executable joboptions or skill actions.
    public static XaiverUcobOpeningNodes ExtractUcobNodes(JsonObject layout,bool team,bool explicitControl)
    {
        var entries=layout["Entries"]!.AsArray();
        var anchors=layout["Anchors"]!.AsArray();
        var nodes=new List<(JsonObject Entry,JsonObject Action,bool Hold)>();
        foreach(var value in entries)
        {
            if(value is not JsonObject entry)continue;
            var group=(entry["EntryGroup"]??entry["EntryGroupDef"]) as JsonObject;
            if(group is null || !string.Equals(XaiverTimelineDraft.Text(group,"Type"),"action",StringComparison.OrdinalIgnoreCase) ||
                group["Actions"] is not JsonArray actions || actions.Count!=1 || actions[0] is not JsonObject action)continue;
            var type=XaiverTimelineDraft.Text(action,"Type").ToLowerInvariant();
            if(type is HoldType or ReleaseType)
            {
                if(entry.ContainsKey("EntryGroup")&&entry.ContainsKey("EntryGroupDef") ||
                   group.Any(k=>k.Key is not ("Id" or "Name" or "Type" or "Actions" or "Enabled" or "IsEnabled")) ||
                   action.Any(k=>k.Key is not ("Type" or "Name" or "JobId" or "Lanes" or "Trigger" or "MaxSeconds" or "Enabled" or "IsEnabled")))
                    throw new FormatException("V4 爆發控制只能使用單一直接、已核對的控制動作。");
                if(!XaiverTimelineDraft.Enabled(group))action["Enabled"]=false;
                nodes.Add((entry,action,type==HoldType));
            }
        }
        if(nodes.Count==0)return new(explicitControl,team&&!explicitControl,
            team&&!explicitControl?XaiverTimelineBurstLane.Sixty|XaiverTimelineBurstLane.OneTwenty:0);
        if(!team||nodes.Count!=2||nodes.Count(x=>x.Hold)!=1)
            throw new FormatException("V4 爆發控制須有一個延後與一個放行節點；只支援現有 V4 團隊 profile。");
        var hold=nodes.Single(x=>x.Hold);var release=nodes.Single(x=>!x.Hold);
        XaiverTimelineBurstLane Read((JsonObject Entry,JsonObject Action,bool Hold) x)
        {
            var p=x.Action;
            if(!uint.TryParse(XaiverTimelineDraft.Text(p,"JobId"),out var job)||job!=32||
                !int.TryParse(XaiverTimelineDraft.Text(p,"Lanes"),out var mask)||
                !Valid(job,(XaiverTimelineBurstLane)mask)||
                XaiverTimelineDraft.Text(p,"Trigger")!=(x.Hold?"PullStart":"TeamOrFallback") ||
                (!x.Hold&&XaiverTimelineDraft.Text(p,"MaxSeconds")!="41.5"))
                throw new FormatException("V4 P1 爆發控制須指定黑騎、有效 60／120 選項與實際團輔／41.5 秒備援。");
            var anchor=anchors.OfType<JsonObject>().SingleOrDefault(a=>XaiverTimelineDraft.SameGuid(
                XaiverTimelineDraft.Text(a,"Guid"),XaiverTimelineDraft.Text(x.Entry,"StartAnchorGuid"))) ??
                throw new FormatException("V4 P1 爆發控制缺少參考錨點。");
            var functional=anchors.OfType<JsonObject>().Where(a=>!XaiverTimelineDraft.Flag(a,"IsTechnicalAnchor")&&
                !XaiverTimelineDraft.Flag(a,"IsCommentAnchor")).ToArray();
            int index=Array.IndexOf(functional,anchor);
            var offset=XaiverTimelineDraft.Seconds(x.Entry,"Offset");
            var anchorTime=XaiverTimelineDraft.Seconds(anchor,"Time");
            if(index<0||index+1>=functional.Length||!XaiverTimelineDraft.Enabled(anchor)||
                !double.IsFinite(offset)||offset<0||offset>=XaiverTimelineDraft.Seconds(functional[index+1],"Time")-anchorTime)
                throw new FormatException("V4 爆發控制的圖表參考偏移超出錨點區間。");
            var time=anchorTime+offset;
            if(!double.IsFinite(time)||(x.Hold ? index!=0||time!=0 : time is <=0 or >41.5))
                throw new FormatException("V4 延後節點須在開戰；放行的圖表參考位置須在 P1 41.5 秒內（實際觸發仍看團輔）。");
            return (XaiverTimelineBurstLane)mask;
        }
        var lanes=Read(hold);if(Read(release)!=lanes)throw new FormatException("V4 延後和放行須控制同一組爆發開關。");
        bool enabled=nodes.All(x=>XaiverTimelineDraft.Enabled(x.Entry)&&XaiverTimelineDraft.Enabled(x.Action));
        foreach(var n in nodes)entries.Remove(n.Entry); // only the original inert references are compiled as layout
        return new(true,enabled,lanes);
    }
}
