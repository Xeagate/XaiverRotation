namespace XaiverRotation.Engine;

/// <summary>Bounded, local read-only evidence. No action scheduler consults this journal.</summary>
public sealed class XaiverMitigationJournal
{
    public enum Decision { Observed, Selected, Skipped, Rejected, Accepted }
    public readonly record struct Scope(uint Territory,uint Job,ulong Actor);
    public readonly record struct Row(string Kind,ulong Source,uint Aid,long EndsAt,long SeenAt,
        Decision State,uint Skill,string Detail);
    private readonly object sync=new();
    private Scope? scope;
    private readonly List<Row> rows=[];
    public void Begin(Scope? current)
    {
        lock(sync) { if(scope != current){scope=current;rows.Clear();} }
    }
    public void Reset(){lock(sync){scope=null;rows.Clear();}}
    public void Record(Scope current,string kind,ulong source,uint aid,long endsAt,long now,
        Decision state,string detail,uint skill=0)
    {
        if(current.Actor==0 || current.Job==0 || current.Territory==0 || string.IsNullOrWhiteSpace(kind) ||
            endsAt < 0 || now < 0 || (source==0)!=(aid==0)) return;
        lock(sync)
        {
            if(scope != current) return;
            int i=rows.FindLastIndex(x=>x.Kind==kind && x.Source==source && x.Aid==aid &&
                Math.Abs(x.EndsAt-endsAt)<=1500 && now-x.SeenAt<=10000);
            if(i>=0)
            {
                var prior=rows[i];
                // Actual acceptance is terminal for this event; passive observation can
                // never overwrite any evaluated decision or an accepted receipt.
                if(prior.State==Decision.Accepted || state==Decision.Observed && prior.State!=Decision.Observed) return;
                rows[i]=new(kind,source,aid,endsAt,now,state,skill,detail);
                return;
            }
            if(rows.Count>=64) rows.RemoveAt(0);
            rows.Add(new(kind,source,aid,endsAt,now,state,skill,detail));
        }
    }
    public Row[] Snapshot(){lock(sync)return rows.OrderByDescending(x=>x.SeenAt).ToArray();}
}
