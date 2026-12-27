namespace XaiverRotation.Engine;

/// <summary>BLM's two exact Polyglot GCDs only. A local native false is not a cooldown
/// or a failed resource prediction; never throttle another row, target or job.</summary>
public sealed class XaiverBlackMagePolyglotGuard
{
    private const int Capacity=64;
    public const int MismatchRetryMilliseconds=100;
    private readonly XaiverActionRejectionBackoff rejected=new();
    private readonly Dictionary<(uint Row,ulong Target),long> mismatches=new();
    public static bool Scoped(uint job,uint row)=>job==25&&row is 16507 or 7422;
    public bool CanSelect(uint job,uint row,uint adjusted,ulong target,long now,bool teaching=false)
    {
        if(!Scoped(job,row))return true;
        if(adjusted!=row)return false;
        if(teaching)return true;
        var key=(row,target);
        if(mismatches.TryGetValue(key,out var since))
        {
            if(now>=since&&now-since<MismatchRetryMilliseconds)return false;
            mismatches.Remove(key);
        }
        return !rejected.IsBlocked(row,target,now);
    }
    // Late ID change is not a native rejection: a short separate preflight
    // deferral avoids repeating the same race every scan.
    public void LateMismatch(uint job,uint row,ulong target,long now)
    {
        if(!Scoped(job,row)||target==0||now<0)return;
        var key=(row,target);
        if(!mismatches.ContainsKey(key)&&mismatches.Count>=Capacity)
        {
            foreach(var e in mismatches.ToArray())
                if(now<e.Value||now-e.Value>=MismatchRetryMilliseconds)mismatches.Remove(e.Key);
            if(mismatches.Count>=Capacity)mismatches.Remove(mismatches.MinBy(e=>e.Value).Key);
        }
        mismatches[key]=now;
    }
    public void Rejected(uint job,uint row,ulong target,long now)
    {
        if(Scoped(job,row))rejected.Record(row,target,now);
    }
    public void Reset(){rejected.Reset();mismatches.Clear();}
}
