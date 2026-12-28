namespace XaiverRotation.Engine;

/// <summary>Bounded, local read-only evidence. No action scheduler consults this journal.</summary>
public sealed class XaiverMitigationJournal
{
    public enum Decision { Observed, Selected, Skipped, Rejected, Accepted, Deferred }
    public enum TargetEvidence { Unknown, LocalPlayer, Caster, Other, Changed }
    public enum Diagnostic { None, MissingAction, Unclassified, Ambiguous, OtherTarget, NotEnabled, Unsupported, Shape, Interruptible,
        Timeline, NoWeave, ManualChannel, ClientBusy, PartyUnknown, Resource, CooldownOrNativeStatus, SkillRule, Timing, Coverage, ChangedAfterSelection, NativeSource, NativeShape }
    public readonly record struct Evidence(uint BossBaseId=0,uint BossNameId=0,string? BossName=null,
        ulong Target=0,TargetEvidence TargetKind=TargetEvidence.Unknown,string? ActionName=null,string? SkillName=null)
    {
        public Evidence Merge(Evidence next)
        {
            bool changed=TargetKind==TargetEvidence.Changed||next.TargetKind==TargetEvidence.Changed||
                Target!=0&&next.Target!=0&&Target!=next.Target;
            return new(next.BossBaseId!=0?next.BossBaseId:BossBaseId,next.BossNameId!=0?next.BossNameId:BossNameId,
                next.BossName??BossName,changed?0:next.Target!=0?next.Target:Target,
                changed?TargetEvidence.Changed:next.TargetKind!=TargetEvidence.Unknown?next.TargetKind:TargetKind,
                next.ActionName??ActionName,next.SkillName??SkillName);
        }
    }
    public readonly record struct Scope(uint Territory,uint Job,ulong Actor);
    public readonly record struct Row(string Kind,ulong Source,uint Aid,long EndsAt,long SeenAt,
        Decision State,uint Skill,string Detail,Evidence Native=default,Diagnostic Reason=Diagnostic.None);
    private readonly object sync=new();
    private Scope? scope;
    private readonly List<Row> rows=[];
    public void Begin(Scope? current)
    {
        lock(sync) { if(scope != current){scope=current;rows.Clear();} }
    }
    public void Reset(){lock(sync){scope=null;rows.Clear();}}
    public void Record(Scope current,string kind,ulong source,uint aid,long endsAt,long now,
        Decision state,string detail,uint skill=0,Evidence native=default,Diagnostic reason=Diagnostic.None)
    {
        if(current.Actor==0 || current.Job==0 || current.Territory==0 || string.IsNullOrWhiteSpace(kind) ||
            endsAt < 0 || now < 0 || (source==0)!=(aid==0)) return;
        lock(sync)
        {
            if(scope != current) return;
            int i=rows.FindLastIndex(x=>x.Source==source && x.Aid==aid &&
                (x.Kind==kind || source!=0&&(state==Decision.Observed||x.State==Decision.Observed)) &&
                Math.Abs(x.EndsAt-endsAt)<=1500 && now-x.SeenAt<=10000);
            if(i>=0)
            {
                var prior=rows[i];
                // Actual acceptance is terminal for this event; passive observation can
                // never overwrite any evaluated decision or an accepted receipt.
                var combined=prior.Native.Merge(native);
                if(prior.State==Decision.Accepted || state==Decision.Observed && prior.State!=Decision.Observed ||
                    state==Decision.Deferred && prior.State is not (Decision.Observed or Decision.Deferred))
                { rows[i]=prior with {Native=combined}; return; }
                rows[i]=new(kind,source,aid,endsAt,now,state,skill,detail,combined,reason);
                return;
            }
            if(rows.Count>=64) rows.RemoveAt(0);
            rows.Add(new(kind,source,aid,endsAt,now,state,skill,detail,native,reason));
        }
    }
    public static string TargetText(Row row) => row.Native.TargetKind switch
    {
        TargetEvidence.LocalPlayer=>$"本人（{row.Native.Target:X}）",
        TargetEvidence.Caster=>$"王自身（{row.Native.Target:X}）",
        TargetEvidence.Other=>$"其他目標（{row.Native.Target:X}）",
        TargetEvidence.Changed=>"目標變動／不確定",
        _=>"未知"
    };
    public static string ActorText(Row row) => row.Source==0?"BMR來源王未知":
        $"{row.Native.BossName??"敵方名稱未知"}｜實例 {row.Source:X}｜BaseID {(row.Native.BossBaseId==0?"未知":row.Native.BossBaseId.ToString())}｜NameID {(row.Native.BossNameId==0?"未知":row.Native.BossNameId.ToString())}";
    public static string ActionText(Row row) => row.Aid==0?"BMR 預測（敵方技能未知）":
        $"{row.Native.ActionName??"敵方技能名稱未知"}（ID {row.Aid}）";
    public static string SkillText(Row row) => row.Skill==0?"":$"／己方技能 {row.Native.SkillName??"名稱未知"}（ID {row.Skill}）";
    public static string DiagnosticText(Diagnostic reason) => reason switch
    {
        Diagnostic.MissingAction=>"缺少技能資料列",Diagnostic.Unclassified=>"尚未分類",Diagnostic.Ambiguous=>"分類衝突",
        Diagnostic.OtherTarget=>"受擊非已確認本人",Diagnostic.NotEnabled=>"開關未啟用",Diagnostic.Unsupported=>"本職不適用",
        Diagnostic.Shape=>"未確認團傷型態",Diagnostic.Interruptible=>"可打斷讀條",Diagnostic.Timeline=>"時間軸保留",
        Diagnostic.NoWeave=>"目前無合法插技",Diagnostic.ManualChannel=>"手動引導保留",Diagnostic.ClientBusy=>"角色／原生提交忙碌",
        Diagnostic.PartyUnknown=>"隊伍資料不全",Diagnostic.Resource=>"資源不足",Diagnostic.CooldownOrNativeStatus=>"技能冷卻或原生狀態未就緒",
        Diagnostic.SkillRule=>"技能解鎖／開關／原生變招不符",Diagnostic.Timing=>"尚未進入合法提前窗口",
        Diagnostic.NativeSource=>"無目標來源規格未確認",Diagnostic.NativeShape=>"原生讀條資料格式不符",
        Diagnostic.Coverage=>"覆蓋／距離／目標門檻不符",Diagnostic.ChangedAfterSelection=>"最終重新核對未通過",
        _=>""
    };
    public Row[] Snapshot(){lock(sync)return rows.OrderByDescending(x=>x.SeenAt).ToArray();}
}
