namespace XaiverRotation.Engine;

/// <summary>Explicit fight-elapsed seconds; third -1 means unused.</summary>
public readonly record struct XaiverTimedMedicinePlan(int First,int Second,int Third)
{
    public static XaiverTimedMedicinePlan Unset=>new(-1,-1,-1);
    public bool Valid => First is >=0 and <=3600 && Second>First && Second<=3600 &&
        (Third==-1 || Third>Second && Third<=3600);
    public int Count=>Third==-1?2:3;
    public int At(int i)=>i switch{0=>First,1=>Second,2=>Third,_=>-1};
}

public sealed class XaiverTimedMedicineWindow
{
    public readonly record struct Scope(ulong Actor,uint Job,uint Territory,long StartedAt)
    {
        public bool Valid=>Actor!=0&&Job!=0&&Territory!=0&&StartedAt>=0;
    }
    public const long WindowMilliseconds=4000;
    private Scope bound;
    private long last=-1;
    private XaiverTimedMedicinePlan? snapshot;
    private int consumed,offered=-1;
    private uint item;
    private bool active;
    public bool TimedAtActivation {get;private set;}

    /// <summary>Only a fresh witnessed pull authorizes a plan. An adapter resume may
    /// reuse an existing ledger exclusively for the exact original encounter scope.</summary>
    public void Activate(bool fresh,bool resuming,Scope current,bool timed,XaiverTimedMedicinePlan? plan,uint selectedItem)
    {
        active=false;offered=-1;
        if(!current.Valid){snapshot=null;return;}
        if(bound==current)
        {
            if((fresh||resuming)&&TimedAtActivation&&timed&&snapshot==plan&&item==selectedItem)
                active=snapshot.HasValue;
            else snapshot=null;
            return; // never re-arm or reset consumption for the same pull.
        }
        bound=current;last=-1;consumed=0;item=selectedItem;TimedAtActivation=timed;
        snapshot=fresh&&timed&&selectedItem is >0 and <1_000_000&&plan is {Valid:true}?plan:null;
        active=snapshot.HasValue;
    }
    // Adapter stops and transitions cannot erase the ledger and re-authorize a consumed time.
    public void Suspend(){active=false;offered=-1;}
    public bool MayAttempt(long now,long? observedElapsed,ulong actor,uint job,uint territory,bool timed,
        XaiverTimedMedicinePlan? current,uint currentItem,bool legal)
    {
        offered=-1;
        if(!active||!snapshot.HasValue)return false;
        if(bound.Actor!=actor||bound.Job!=job||bound.Territory!=territory||
           !timed||snapshot!=current||item!=currentItem||now<bound.StartedAt||now<last||
           observedElapsed is not { } elapsed||elapsed<0||Math.Abs(elapsed-(now-bound.StartedAt))>500)
        {snapshot=null;active=false;return false;}
        last=now;
        if(!legal)return false;
        for(int i=0;i<snapshot.Value.Count;i++)
        {
            var due=(long)snapshot.Value.At(i)*1000;
            if((consumed&(1<<i))!=0||elapsed<due||elapsed>due+WindowMilliseconds)continue;
            offered=i;return true;
        }
        return false;
    }
    // Successful native UseAction receipt consumes the slot even if later effect isn't confirmed;
    // this deliberately avoids duplicate item submission on an ambiguous receipt.
    public void Accepted(){if(offered>=0)consumed|=1<<offered;offered=-1;}
}
