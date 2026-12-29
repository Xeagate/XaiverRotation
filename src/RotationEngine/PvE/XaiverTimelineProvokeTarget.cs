namespace XaiverRotation.Engine;

public enum XaiverProvokePermit
{
    Permit, MissingExplicitTarget, InvalidScope, UnknownNpc, MissingTarget,
    AmbiguousTarget, WrongSelection, NotAttackable, InstanceChanged, StaleObservation
}

public readonly record struct XaiverProvokeScope(ulong Actor,uint Job,uint Territory,long PullStarted,
    string CueKey,uint NpcNameId,long CueAt,long ObservedAt)
{
    public bool SameCue(XaiverProvokeScope other) => Actor==other.Actor && Job==other.Job &&
        Territory==other.Territory && PullStarted==other.PullStarted && CueKey==other.CueKey &&
        NpcNameId==other.NpcNameId && CueAt==other.CueAt;
}
public readonly record struct XaiverProvokeEnemy(ulong Instance,uint NameId,uint BaseId,bool Ready);
public readonly record struct XaiverProvokeReceipt(XaiverProvokeScope Scope,ulong Instance,uint BaseId);

/// <summary>Only the explicit scheduled Provoke action. No target selection, no fallback, no sender.</summary>
public static class XaiverTimelineProvokeTarget
{
    public const uint Action = 7533;
    public const long MaxSnapshotAgeMs = 250;
    public static XaiverProvokePermit Check(XaiverProvokeScope scope, long tick, bool knownNpc,
        ulong selected, IReadOnlyList<XaiverProvokeEnemy> observed, XaiverProvokeReceipt? previous,
        out XaiverProvokeReceipt receipt)
    {
        receipt=default;
        if(scope.NpcNameId==0)return XaiverProvokePermit.MissingExplicitTarget;
        if(scope.Actor==0 || scope.Job is not (19 or 21 or 32 or 37) || scope.Territory==0 ||
            scope.PullStarted<0 || string.IsNullOrEmpty(scope.CueKey))return XaiverProvokePermit.InvalidScope;
        if(scope.ObservedAt<scope.PullStarted || scope.CueAt<scope.PullStarted ||
            tick-scope.ObservedAt is <0 or >MaxSnapshotAgeMs || tick<scope.CueAt ||
            (!(previous is { } same && same.Scope.SameCue(scope)) && tick-scope.CueAt>MaxSnapshotAgeMs))
            return XaiverProvokePermit.StaleObservation;
        if(!knownNpc)return XaiverProvokePermit.UnknownNpc;
        var matches=observed.Where(x=>x.NameId==scope.NpcNameId).ToArray();
        if(matches.Length==0)return XaiverProvokePermit.MissingTarget;
        if(matches.Length!=1)return XaiverProvokePermit.AmbiguousTarget;
        var target=matches[0];
        if(selected==0 || selected!=target.Instance)return XaiverProvokePermit.WrongSelection;
        if(target.Instance==0 || target.BaseId==0 || !target.Ready)return XaiverProvokePermit.NotAttackable;
        if(previous is { } prior && prior.Scope.SameCue(scope) &&
           (prior.Instance!=target.Instance||prior.BaseId!=target.BaseId))return XaiverProvokePermit.InstanceChanged;
        receipt=new(scope,target.Instance,target.BaseId);
        return XaiverProvokePermit.Permit;
    }
    public static string Explain(XaiverProvokePermit result) => result switch
    {
        XaiverProvokePermit.MissingExplicitTarget=>"挑釁缺少獨立指定目標 NPC 名稱 ID（舊版設定）；未送出，請編輯動作目標。",
        XaiverProvokePermit.InvalidScope=>"挑釁副本／職業／本場授權或技能窗口不符，未送出。",
        XaiverProvokePermit.UnknownNpc=>"挑釁指定 NPC 名稱 ID 無法核對，未送出。",
        XaiverProvokePermit.MissingTarget=>"挑釁指定王未出現或已倒下，未送出。",
        XaiverProvokePermit.AmbiguousTarget=>"挑釁同名稱 NPC 不只一個，未送出。",
        XaiverProvokePermit.WrongSelection=>"挑釁目前選取的不是指定王，未送出；未變更目標。",
        XaiverProvokePermit.NotAttackable=>"挑釁指定王尚不可攻擊／未交戰，未送出。",
        XaiverProvokePermit.InstanceChanged=>"挑釁指定王的本場實體已變更，未送出。",
        XaiverProvokePermit.StaleObservation=>"挑釁本場原生觀察已失效，未送出。",
        _=>"挑釁目標已核對。"
    };
}
