using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

/// <summary>Source facts only, projected into the original Xaiver PTL editor.
/// No source runtime graph is loaded into the executor; no phase edge is live.</summary>
public static class XaiverHighEndTimelines
{
    public const string Library = "ae-high-end-facts-v1";
    public const string Commit = "20c775dd73c4c98fb07f0ee67e647e7a7597aa19";
    public sealed record Encounter(string Id,uint Territory,string Title);
    public sealed record Phase(string Id,string Name,string SourceClock,long DurationMs,int Events,int Sync,int Transitions,int Unresolved);
    public sealed record Detail(string PhaseId,string SourceClock,string SourceId,string Kind,string Description);
    public static IReadOnlyList<Encounter> Encounters { get; } = Array.AsReadOnly(new Encounter[]
    {
        new("m9s",1321,"M9S｜重量級 1"),new("m10s",1323,"M10S｜重量級 2"),
        new("m11s",1325,"M11S｜重量級 3"),new("m12s",1327,"M12S｜重量級 4"),
        new("ex74",1308,"EX74｜末日列車"),new("ex75",1362,"EX75｜恩歐"),
    });
    private static readonly Lazy<Dictionary<string,JsonObject>> Facts = new(() => Encounters.ToDictionary(e=>e.Id,ReadFacts));
    private static JsonObject ReadFacts(Encounter encounter)
    {
        using var stream=typeof(XaiverHighEndTimelines).Assembly.GetManifestResourceStream($"Xaiver.HighEnd.{encounter.Id}.json")
            ?? throw new InvalidOperationException("缺少高難來源資料。");
        var data=JsonNode.Parse(stream)!.AsObject();
        if (Text(data,"id")!=encounter.Id || Text(data,"sourceCommit")!=Commit || Number(data,"territory")!=encounter.Territory)
            throw new InvalidOperationException("高難來源與副本不一致。");
        return data;
    }
    private static string Text(JsonObject? n,string k)=>XaiverTimelineDraft.Text(n,k);
    private static long Number(JsonObject n,string k)=>n[k]?.GetValue<long>()??0;
    private static IEnumerable<JsonObject> Objects(JsonObject n,string k)=>(n[k] as JsonArray??[]).OfType<JsonObject>();
    private static JsonObject Data(Encounter e)=>Facts.Value[e.Id];
    private static string Seconds(long ms)=>(ms/1000d).ToString("0.###",CultureInfo.InvariantCulture)+" 秒";
    private static string[] Unresolved(JsonObject data,string phase)=>(data["unresolved"] as JsonArray??[])
        .Select(n=>n?.GetValue<string>()??"").Where(s=>s.StartsWith("unconverged-"+phase+"-",StringComparison.Ordinal)).ToArray();
    public static IReadOnlyList<Phase> Phases(Encounter e)
    {
        var data=Data(e);
        return Objects(data,"phases").Select(p=>new Phase(Text(p,"id"),Text(p,"name"),Text(p,"sourceClock"),
            Number(p,"durationMs"),Objects(p,"events").Count(),Objects(p,"sync").Count(),Objects(p,"transitions").Count(),
            Unresolved(data,Text(p,"id")).Length)).ToArray();
    }
    public static string SourceLink(Encounter e)=>$"https://github.com/AEAssistDev/AEAssist/blob/{Commit}/{Text(Data(e),"sourcePath")}";
    public static string SourceHash(Encounter e)=>Text(Data(e),"sourceSha256");
    public static Encounter? Source(XaiverTimelineDraft draft)
    {
        var marker=draft.Root["xaiverUltimateSource"] as JsonObject;
        if (!draft.IsHighEndReference || Text(marker,"commit")!=Commit) return null;
        var encounter=Encounters.SingleOrDefault(e=>e.Id==Text(marker,"id"));
        return encounter is not null && Text(marker,"path")==Text(Data(encounter),"sourcePath") &&
            Text(marker,"sha256")==SourceHash(encounter) && Text(draft.Root["Meta"] as JsonObject,"TerritoryId")==encounter.Territory.ToString(CultureInfo.InvariantCulture)
            ? encounter:null;
    }
    public static int? PhaseIndex(XaiverTimelineDraft draft,Encounter e,int phase)
    {
        var phases=Phases(e);
        if(Source(draft)!=e||phase<0||phase>=phases.Count||draft.Root["Anchors"] is not JsonArray anchors)return null;
        for(int i=0;i<anchors.Count;i++)
            if(anchors[i] is JsonObject a&&XaiverTimelineDraft.Flag(a,"IsPhaseAnchor")&&Text(a,"xaiverHighEndPhase")==phases[phase].Id)return i;
        return null;
    }

    private static string Trigger(JsonObject t)
    {
        return Text(t,"kind") switch
        {
            "ability-cast"=>$"來源讀條 AID #{Number(t,"actionId")}",
            "targetable-changed"=>$"來源物件 OID #{Number(t,"entityDataId")} 可選取={Text(t,"targetable")}",
            "any"=>"任一條件："+string.Join("／",Objects(t,"children").Select(Trigger)),
            _=>"未映射來源條件（不可觸發）",
        };
    }
    private static string EventName(JsonObject e)=>$"{Text(e,"name")} #{Number(e,"actionId")}";
    private static string KindLabel(string kind)=>kind switch
    {
        "Raidwide"=>"團傷","TankBuster"=>"死刑","MultiHit"=>"多段傷害","Knockback"=>"擊退",_=>"機制",
    };
    private static XaiverUltimateMechanicTags Tags(string kind)=>kind switch
    {
        "Raidwide"=>XaiverUltimateMechanicTags.Raidwide,"TankBuster"=>XaiverUltimateMechanicTags.Tankbuster,_=>XaiverUltimateMechanicTags.None,
    };

    public static XaiverTimelineDraft CreateFullDraft(Encounter encounter)
    {
        var doc=XaiverTimelineDraft.NewPtl();var data=Data(encounter);
        doc.Root["Meta"]!["Name"]=encounter.Title+"｜高難來源參考";
        doc.Root["Meta"]!["TerritoryId"]=encounter.Territory;
        doc.Root["xaiverUltimateSource"]=new JsonObject
        {
            ["kind"]=XaiverUltimateTimelines.FullReferenceKind,["library"]=Library,["id"]=encounter.Id,
            ["commit"]=Commit,["path"]=Text(data,"sourcePath"),["sha256"]=SourceHash(encounter),["runtimeSync"]=false,
        };
        var anchors=new JsonArray();var entries=new JsonArray();
        long cursor=0;int number=0,phaseNumber=0;
        foreach(var phase in Objects(data,"phases"))
        {
            string phaseId=Text(phase,"id"),clock=Text(phase,"sourceClock");
            var anchor=XaiverTimelineDraft.NewAnchor($"Phase｜{phaseId} {Text(phase,"name")}",cursor/1000d,phaseNumber++==0?"InCombat":"None");
            anchor["IsPhaseAnchor"]=true;anchor["xaiverHighEndPhase"]=phaseId;anchors.Add(anchor);
            long max=Number(phase,"durationMs");
            void Add(string name,long offset,string factKind,int factIndex,string factId)
            {
                max=Math.Max(max,offset);
                entries.Add(new JsonObject
                {
                    ["Guid"]=Guid.NewGuid().ToString(),["Name"]=name,["StartAnchorGuid"]=Text(anchor,"Guid"),["Offset"]=offset/1000d,
                    ["Enabled"]=true,["EntryGroup"]=new JsonObject
                    {
                        ["Type"]="action",["Name"]="來源參考提示",["Enabled"]=true,
                        ["Actions"]=new JsonArray(new JsonObject{["Type"]="showhint",["Message"]=name})
                    },
                    ["xaiverUltimateCue"]=new JsonObject
                    {
                        ["line"]=++number,["sourceSeconds"]=offset/1000d,["sourcePhase"]=phaseId,["sourceClock"]=clock,
                        ["factKind"]=factKind,["factIndex"]=factIndex,["factId"]=factId,
                    }
                });
            }
            int index=0;
            foreach(var cue in Objects(phase,"events"))Add($"參考事件｜{EventName(cue)}",Number(cue,"offsetMs"),"event",index++,Text(cue,"id"));
            index=0;
            foreach(var sync in Objects(phase,"sync"))
            {
                var trigger=sync["trigger"]!.AsObject();Add($"參考同步｜{Trigger(trigger)}",Number(sync,"expectedOffsetMs"),"sync",index,$"sync-{phaseId}-{index}");index++;
            }
            // Detached phase-local clocks and overlaps: preserve actual reference offsets,
            // never clip rows to a median transition or convert the layout into a pull clock.
            foreach(var w in Objects(phase,"windows"))max=Math.Max(max,Number(w,"offsetMs")+Number(w,"durationMs"));
            cursor+=max+1000;
        }
        var end=XaiverTimelineDraft.NewAnchor("來源參考結束",cursor/1000d,"None");end["IsEndAnchor"]=true;anchors.Add(end);
        doc.Root["Anchors"]=anchors;doc.Root["Entries"]=entries;
        _=doc.Validate();return doc;
    }

    private static JsonObject? MatchingPhase(Encounter e,JsonObject anchor)=>Objects(Data(e),"phases").SingleOrDefault(p=>Text(p,"id")==Text(anchor,"xaiverHighEndPhase"));

    private static (JsonObject Phase,JsonObject Fact,bool Sync)? FindFact(Encounter e,JsonObject anchor,JsonObject entry)
    {
        if(MatchingPhase(e,anchor) is not { } phase||entry["xaiverUltimateCue"] is not JsonObject cue||Text(cue,"sourcePhase")!=Text(phase,"id"))return null;
        if (!int.TryParse(Text(cue,"factIndex"),out int index)||index<0) return null;
        bool sync=Text(cue,"factKind")=="sync";if(!sync&&Text(cue,"factKind")!="event")return null;
        var fact=Objects(phase,sync?"sync":"events").ElementAtOrDefault(index);if(fact is null)return null;
        string id=sync?$"sync-{Text(phase,"id")}-{index}":Text(fact,"id");
        return Text(cue,"factId")==id?(phase,fact,sync):null;
    }

    public static IReadOnlyList<XaiverUltimateBossTrackRow> BossTrack(XaiverTimelineDraft draft,JsonObject anchor)
    {
        if(Source(draft) is not { } e||draft.Root["Entries"] is not JsonArray entries||!XaiverTimelineDraft.Flag(anchor,"IsPhaseAnchor"))return [];
        var start=XaiverTimelineDraft.Seconds(anchor,"Time");var key=Text(anchor,"Guid");
        if(!double.IsFinite(start)||key.Length==0)return [];
        var rows=new List<XaiverUltimateBossTrackRow>();
        for(int index=0;index<entries.Count;index++)
        {
            if(entries[index] is not JsonObject entry||!XaiverTimelineDraft.SameGuid(Text(entry,"StartAnchorGuid"),key)||
                FindFact(e,anchor,entry) is not { } item)continue;
            var f=item.Fact;long ms=Number(f,item.Sync?"expectedOffsetMs":"offsetMs");double offset=XaiverTimelineDraft.Seconds(entry,"Offset");
            string name=item.Sync?Trigger(f["trigger"]!.AsObject()):EventName(f);
            rows.Add(new(index,index+1,name,XaiverUltimateBossCueKind.Mechanic,offset,start+offset,ms/1000m,
                "",XaiverTimelineDraft.Enabled(entry),name,item.Sync?XaiverUltimateMechanicTags.None:Tags(Text(f,"kind"))));
        }
        return rows.OrderBy(r=>r.PhaseSeconds).ThenBy(r=>r.EntryIndex).ToArray();
    }

    public static Detail? Describe(XaiverTimelineDraft draft,JsonObject anchor,JsonObject entry)
    {
        if(Source(draft) is not { } e||FindFact(e,anchor,entry) is not { } item)return null;
        var p=item.Phase;var f=item.Fact;
        string description=item.Sync
            ? $"{Trigger(f["trigger"]!.AsObject())}；預期偏移 {Seconds(Number(f,"expectedOffsetMs"))}，前後參考窗口 {Seconds(Number(f,"windowBeforeMs"))}／{Seconds(Number(f,"windowAfterMs"))}。"
            : $"{KindLabel(Text(f,"kind"))}｜來源分類 {Text(f,"damageType")}；名義偏移 {Seconds(Number(f,"offsetMs"))}、讀條長度 {Seconds(Number(f,"castMs"))}、效果相對偏移 {Seconds(Number(f,"impactOffsetMs"))}。來源分類不是本場受擊/讀條或技能證據。";
        if(!item.Sync&&XaiverTimelineDraft.Flag(f,"skippable"))description+=" 來源標記可跳過，不固定輪次。";
        return new(Text(p,"id"),Text(p,"sourceClock"),Text(entry["xaiverUltimateCue"] as JsonObject,"factId"),
            item.Sync?"參考同步":"參考事件",description);
    }

    public static IReadOnlyList<string> PhaseNotes(XaiverTimelineDraft draft,JsonObject anchor)
    {
        if(Source(draft) is not { } e||MatchingPhase(e,anchor) is not { } p)return [];
        var data=Data(e);string id=Text(p,"id");var unresolved=Unresolved(data,id);
        var notes=new List<string>
        {
            $"來源區段 {id}｜來源時鐘 {Text(p,"sourceClock")}；名義長度 {Seconds(Number(p,"durationMs"))}。全場刻度是分區佈局，不是戰鬥秒表。",
            $"來源未收斂 {unresolved.Length} 筆（全本 {((JsonArray)data["unresolved"]!).Count} 筆），未補造秒數或輪次。",
        };
        foreach(var t in Objects(p,"transitions"))
            notes.Add($"來源分支／轉場 → {Text(t,"targetPhaseId")}｜優先值 {Number(t,"priority")}｜{Trigger(t["trigger"]!.AsObject())}"+
                (t["entryOffsetMs"] is not null?$"｜來源進段偏移 {Seconds(Number(t,"entryOffsetMs"))}":"｜未指定進段偏移")+"（不執行）");
        foreach(var w in Objects(p,"windows"))notes.Add($"來源名義窗口 {Text(w,"window")}：偏移 {Seconds(Number(w,"offsetMs"))}，長度 {Seconds(Number(w,"durationMs"))}（不是本場可攻擊證據）");
        if(unresolved.Length>0)notes.Add("未收斂 ID："+string.Join("、",unresolved));
        notes.Add("來源："+SourceLink(e));return notes;
    }
}
