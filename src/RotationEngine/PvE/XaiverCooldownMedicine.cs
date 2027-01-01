namespace XaiverRotation.Engine;

public enum XaiverMedicineTiming { Burst, Elapsed, CooldownReady }

/// <summary>One native item request per observed cooldown epoch, bound to a witnessed combat.
/// A request (accepted or refused) does not establish an item effect or permit a repeat.
/// Rearm only after observing its exact native timer active and then ready.</summary>
public sealed class XaiverCooldownMedicineWindow
{
    private XaiverTimedMedicineWindow.Scope bound;
    private bool active, sawCooldown;
    private uint selected, attempted, offered;
    private long last=-1, offeredAt=-1;
    public bool CooldownAtActivation {get;private set;}
    public uint AttemptedItemAction=>attempted;

    public void Activate(bool fresh,bool resuming,XaiverTimedMedicineWindow.Scope current,bool cooldown,uint item)
    {
        active=false;offered=0;offeredAt=-1;
        if(!current.Valid||current.Actor==0xE0000000){selected=0;return;}
        if(bound==current)
        {
            if((fresh||resuming)&&CooldownAtActivation&&cooldown&&selected==item&&selected>0)
                active=true;
            else selected=0;
            return;
        }
        // Encounter start is a monotonic observed combat clock, not a user input.
        if(bound.Valid&&current.StartedAt<=bound.StartedAt){selected=0;return;}
        bound=current;selected=item;attempted=0;sawCooldown=false;last=-1;CooldownAtActivation=cooldown;
        active=fresh&&cooldown&&item is >0 and <1_000_000;
        if(!active) selected=0;
    }

    public void Suspend(){active=false;offered=0;offeredAt=-1;}

    public bool MayAttempt(long now,long? observedElapsed,ulong actor,uint job,uint territory,
        bool cooldown,uint item,uint nativeItem,bool attemptedTimerActive,bool nativeReady,bool legal)
    {
        offered=0;offeredAt=-1;
        if(!active)return false;
        if(bound.Actor!=actor||bound.Job!=job||bound.Territory!=territory||!cooldown||selected!=item||
            now<bound.StartedAt||now<last||observedElapsed is not { } elapsed||elapsed<0||
            Math.Abs(elapsed-(now-bound.StartedAt))>500)
        {active=false;selected=0;return false;}
        last=now;
        if(attempted!=0)
        {
            if(attemptedTimerActive){sawCooldown=true;return false;}
            if(!sawCooldown)return false;
            attempted=0;sawCooldown=false;
        }
        if(!legal||!nativeReady||(nativeItem!=item&&nativeItem!=item+1_000_000u))return false;
        offered=nativeItem;offeredAt=now;return true;
    }

    // Called immediately before the existing native sender, after all its guards.
    // Mark both accepted and rejected actual requests as attempted.
    public bool Claim(long now,uint nativeItem)
    {
        if(!active||offered==0||offered!=nativeItem||offeredAt!=now||attempted!=0)return false;
        attempted=nativeItem;offered=0;offeredAt=-1;sawCooldown=false;return true;
    }
}
