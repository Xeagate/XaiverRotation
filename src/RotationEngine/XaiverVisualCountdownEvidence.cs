namespace XaiverRotation.Engine;

/// <summary>Display-local native countdown evidence. No action/timeline policy changes.
/// Native Active or a visible, identified, demonstrably moving party countdown.</summary>
public sealed class XaiverVisualCountdownEvidence
{
    private readonly XaiverMovingCountdown moving=new();
    public readonly record struct Sample(bool Active,float Left,float Before,bool Showing,bool NativeBusy,bool Available);
    public Sample Read(bool available,bool active,bool showing,uint addon,uint initiator,float left,float before,long now)
    {
        if(!available){Reset();return default;}
        var observed=moving.Observe(showing,addon,initiator,left,now);
        var valid=XaiverMachinistLivePolicy.ReadMachinistCountdown(active,showing,addon,initiator,left,before)??observed;
        return new(valid.HasValue || active&&float.IsFinite(left)&&left==0,left,before,showing,active||showing,true);
    }
    public void Reset()=>moving.Reset();
}
