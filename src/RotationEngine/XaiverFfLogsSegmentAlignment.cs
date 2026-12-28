using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

/// <summary>Read-only comparison of this report with the already open PTL draft.
/// Nothing here modifies anchors, schedules, or execution permissions.</summary>
public static class XaiverFfLogsSegmentAlignment
{
    public enum MatchKind { Boundary, ReportCandidate, UserMapped, Derived, Ambiguous, Unsupported }
    public sealed record AnchorRow(string Guid, string Name, double NominalSeconds, string SyncKind, int Phase,
        int Occurrence, uint NpcNameId, MatchKind Kind, long? LogMs,
        IReadOnlyList<XaiverFfLogsTimelineImport.BossEvent> Candidates, string Detail);
    public sealed record Placement(XaiverFfLogsTimelineImport.Row Skill, string AnchorGuid, double OffsetSeconds,
        bool Estimated, string Detail);
    public sealed record Result(IReadOnlyList<AnchorRow> Anchors, IReadOnlyList<Placement> Placements);

    // Pins are report-local evidence selected by the user. They do not establish a
    // game NPC-name-ID mapping or authorize any real action.
    public static Result Compare(XaiverTimelineDraft existing, XaiverFfLogsTimelineImport.Report report,
        int fightId, int playerSource, IReadOnlySet<uint> selectedSkills,
        IReadOnlyDictionary<string, XaiverFfLogsTimelineImport.BossEvent>? pins = null,
        Func<uint, string, string>? localName = null)
    {
        var fight = report.Fights.SingleOrDefault(f => f.Id == fightId);
        if (fight.Id == 0 || playerSource <= 0 || selectedSkills.Count == 0)
            throw new FormatException("請先選擇戰鬥、施放者及要對照的技能。");
        if (existing.Root["Anchors"] is not JsonArray source || existing.Root["Entries"] is not JsonArray)
            throw new FormatException("請先開啟原本的錨點／行為組時間軸。");

        string T(JsonObject? o, string key) => XaiverTimelineDraft.Text(o, key);
        int Int(JsonObject? o, string key) => int.TryParse(T(o, key), NumberStyles.None,
            CultureInfo.InvariantCulture, out var n) && n > 0 ? n : 0;
        var anchors = source.OfType<JsonObject>().Where(a => XaiverTimelineDraft.Enabled(a) &&
            !XaiverTimelineDraft.Flag(a, "IsTechnicalAnchor") && !XaiverTimelineDraft.Flag(a, "IsCommentAnchor"))
            .OrderBy(a => XaiverTimelineDraft.Seconds(a, "Time")).ToArray();
        if (anchors.Length < 2 || anchors.Length > 300 ||
            XaiverTimelineDraft.Seconds(anchors[0], "Time") != 0 ||
            !T(anchors[0]["Sync"] as JsonObject, "Type").Equals("InCombat", StringComparison.OrdinalIgnoreCase) ||
            anchors.Select(a => T(a, "Guid")).Distinct(StringComparer.OrdinalIgnoreCase).Count() != anchors.Length ||
            anchors.Any(a => string.IsNullOrWhiteSpace(T(a, "Guid"))) ||
            (!XaiverTimelineDraft.Flag(anchors[^1], "IsEndAnchor") && T(anchors[^1]["Sync"] as JsonObject, "Type") is not ("" or "None")) ||
            anchors.Zip(anchors.Skip(1), (a,b) => XaiverTimelineDraft.Seconds(b,"Time") > XaiverTimelineDraft.Seconds(a,"Time")).Any(x=>!x))
            throw new FormatException("原時間軸須有開戰錨點、結束邊界及嚴格遞增的有效時間。");

        var events = (report.BossEvents ?? []).Where(e => e.ReportTimeMs >= fight.StartMs && e.ReportTimeMs < fight.EndMs)
            .DistinctBy(e=>(e.ReportTimeMs,e.ActionId,e.Kind,e.SourceId,e.SourceInstance,e.TargetId))
            .OrderBy(e => e.ReportTimeMs).ThenBy(e=>e.SourceId).ThenBy(e=>e.SourceInstance).ToArray();
        if (events.Length > 20000) throw new FormatException("戰報王技能事件過多。");
        var phases = (fight.Phases ?? []).OrderBy(p=>p.ReportTimeMs).ToArray();
        var rows = new List<AnchorRow>();
        long previousMapped = -1;
        int phase = 0;
        for (int i=0; i<anchors.Length; i++)
        {
            var a=anchors[i];
            var sync=a["Sync"] as JsonObject;
            var type=T(sync,"Type");
            var name=T(a,"Name");
            var guid=T(a,"Guid");
            var seconds=XaiverTimelineDraft.Seconds(a,"Time");
            var explicitPhase=Int(a,"xaiverFfLogsPhaseId");
            if (explicitPhase==0) explicitPhase=Int(a,"xaiverUltimatePhase");
            if (explicitPhase>0) phase=explicitPhase;
            // An unlabeled phase boundary isn't proof of a report phase ID.
            else if (XaiverTimelineDraft.Flag(a,"IsPhaseAnchor")) phase=0;
            var occurrence=Int(sync,"CastOccurrence");
            var npc=Int(sync,"NpcNameId");
            if(npc==0) npc=Int(sync?["Params"] as JsonObject,"NpcNameId");
            var row=new AnchorRow(guid,name,seconds,type,phase,occurrence,(uint)npc,MatchKind.Unsupported,null,[],
                "此同步規則沒有可核對的王讀條／技能判定事件；保留原設定。");
            if(i==0 || i==anchors.Length-1)
            {
                previousMapped=i==0?0:fight.EndMs-fight.StartMs;
                rows.Add(row with { Kind=MatchKind.Boundary, LogMs=previousMapped, Detail="所選戰鬥的開戰／結束邊界（非王技能）。" });
                continue;
            }
            var isCast=type.Equals("CastStart",StringComparison.OrdinalIgnoreCase);
            var isEffect=type.Equals("ActionEffect",StringComparison.OrdinalIgnoreCase);
            if(!isCast&&!isEffect) { rows.Add(row); continue; }
            // Deliberately do not execute a regular expression or broaden a numeric rule.
            var p=sync?["Params"] as JsonObject;
            var raw=new[]{T(p,"ActionId"),T(p,"Regex"),T(sync,"ActionId"),T(sync,"Regex")}
                .FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x)&&x!="0");
            var ids=raw?.Split('|').Select(v=>uint.TryParse(v.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var n)?n:0u).ToArray();
            if(ids is not { Length:>0 and <=30 } || ids.Any(id=>id==0)) { rows.Add(row with { Detail="缺少明確數字技能 ID；不猜名稱或正規表示式。" }); continue; }
            var matching=events.Where(e=>ids.Contains(e.ActionId) &&
                (isCast?e.Kind is XaiverFfLogsTimelineImport.BossEventKind.CastStart or XaiverFfLogsTimelineImport.BossEventKind.MappedCastStart:
                        e.Kind is XaiverFfLogsTimelineImport.BossEventKind.ActionEffect or XaiverFfLogsTimelineImport.BossEventKind.MappedJudgement) &&
                e.ReportTimeMs-fight.StartMs>previousMapped &&
                (phase==0 || phases.Length==0 || phases.LastOrDefault(x=>x.ReportTimeMs<=e.ReportTimeMs).Id==phase)).ToArray();

            // No nearest-number guess, no implicit source-ID equivalence. User mappings
            // are checked against candidate membership and monotonic order.
            if(pins is not null && pins.TryGetValue(guid,out var pick) && matching.Contains(pick))
            {
                previousMapped=pick.ReportTimeMs-fight.StartMs;
                bool derived=Derived(pick);
                rows.Add(row with { Kind=derived?MatchKind.Derived:MatchKind.UserMapped, LogMs=previousMapped, Candidates=matching,
                    Detail=derived?"人工選定的是 PR 匯出推算事件，來源未知；不證明原階段／角色／命中。":
                    "人工選定戰報事件；僅對照，未建立遊戲內來源／受擊／輪次授權。" });
            }
            else if(matching.Length==1 && occurrence<=1)
            {
                previousMapped=matching[0].ReportTimeMs-fight.StartMs;
                bool derived=Derived(matching[0]);
                rows.Add(row with { Kind=derived?MatchKind.Derived:MatchKind.ReportCandidate, LogMs=previousMapped, Candidates=matching,
                    Detail=derived?"單一 PR 匯出推算事件，來源未知；不證明原階段／角色／命中。":
                    "單一戰報候選；來源與遊戲 NPC、命中及輪次仍須核對。" });
            }
            else rows.Add(row with { Kind=matching.Length>0?MatchKind.Ambiguous:MatchKind.Unsupported, Candidates=matching,
                Detail=matching.Length>0?"同技能多次、來源或輪次待核；可人工選擇，未選不推定。":
                    isEffect?"沒有明確的技能判定資料；完成施放不當作命中。":"沒有符合的開始讀條事件。" });
        }

        // Estimate holes only between actual report boundaries/selected candidates.
        // These numbers are visible as estimates, never written to the existing draft.
        for(int i=1;i<rows.Count-1;i++)
        {
            if(rows[i].LogMs.HasValue) continue;
            int left=i-1,right=i+1;
            while(left>=0&&!rows[left].LogMs.HasValue) left--;
            while(right<rows.Count&&!rows[right].LogMs.HasValue) right++;
            if(left<0||right>=rows.Count||rows[right].LogMs is not long hi||rows[left].LogMs is not long lo||hi<=lo) continue;
            var t=(rows[i].NominalSeconds-rows[left].NominalSeconds)/(rows[right].NominalSeconds-rows[left].NominalSeconds);
            rows[i]=rows[i] with { LogMs=lo+(long)Math.Round((hi-lo)*t),
                Detail=rows[i].Detail+"；中間位置僅為線性估算，不是實際判定。" };
        }
        var placements=new List<Placement>();
        foreach(var c in report.Casts.Where(c=>c.SourceId==playerSource&&selectedSkills.Contains(c.ActionId)&&
            c.ReportTimeMs>=fight.StartMs&&c.ReportTimeMs<fight.EndMs).OrderBy(c=>c.ReportTimeMs))
        {
            long at=c.ReportTimeMs-fight.StartMs;
            var skill=new XaiverFfLogsTimelineImport.Row(at,c.ActionId,localName?.Invoke(c.ActionId,c.Name)??c.Name);
            var seg=rows.FindLastIndex(r=>r.LogMs.HasValue&&r.LogMs.Value<=at);
            if(seg<0||seg>=rows.Count-1||rows[seg].LogMs is not long start||rows[seg+1].LogMs is not long end||end<=start)
            { placements.Add(new(skill,"",0,true,"區間不明，未定位。")); continue; }
            var length=rows[seg+1].NominalSeconds-rows[seg].NominalSeconds;
            var offset=Math.Round((at-start)*length/(end-start),3,MidpointRounding.AwayFromZero);
            if(offset<0||offset>=length)
            { placements.Add(new(skill,"",0,true,"四捨五入後超出區間，未定位。")); continue; }
            bool estimated=rows[seg].Kind is MatchKind.Derived or MatchKind.Ambiguous or MatchKind.Unsupported ||
                rows[seg+1].Kind is MatchKind.Derived or MatchKind.Ambiguous or MatchKind.Unsupported;
            placements.Add(new(skill,rows[seg].Guid,offset,estimated,
                estimated?"估算區間；只供參考。":"按戰報實測區間比例換算；只供參考，不是執行偏移。"));
        }
        return new(rows.AsReadOnly(),placements.AsReadOnly());
    }

    private static bool Derived(XaiverFfLogsTimelineImport.BossEvent e) => e.SourceId==0 ||
        e.Kind is XaiverFfLogsTimelineImport.BossEventKind.MappedCastStart or XaiverFfLogsTimelineImport.BossEventKind.MappedJudgement;
}
