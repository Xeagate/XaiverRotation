namespace XaiverRotation.Engine;

/// <summary>Strict one-event P3 native evidence, requiring the same actual boss
/// hidden before its selectable return and an idle pre-cast sample. The existing
/// TOP observer supplies the phase and attackable identity; no scheduled times.</summary>
internal sealed class XaiverTopHelloWorldReference
{
    private enum Stage { Await, Hidden, Ready, Cast, Done, Invalid }
    private Stage stage;
    private ulong boss,target;
    private long sampled=-1,onset=-1,end=-1;
    public void Reset(){stage=Stage.Await;boss=target=0;sampled=onset=end=-1;}
    public void Invalidate()=>stage=Stage.Invalid;
    public XaiverUcobGigaflareEvidence? Observe(XaiverTopLiveObservation preview,long elapsed,
        IReadOnlyList<XaiverTopActor> actors,bool combat,bool suppressed)
    {
        if(stage is Stage.Invalid or Stage.Done)return null;
        XaiverUcobGigaflareEvidence? Fail(){Invalidate();return null;}
        if(!combat||suppressed||elapsed<0||sampled>=0&&(elapsed<sampled||elapsed-sampled>500))return Fail();
        sampled=elapsed;
        if(actors.Any(a=>a.Targetable&&!a.Dead&&a.Oid is XaiverTopRaidPreview.OmegaP5 or XaiverTopRaidPreview.AlphaOmega))return Fail();
        var p3=actors.Where(a=>a.Oid==XaiverTopRaidPreview.OmegaP3&&a.Instance!=0).Take(2).ToArray();
        if(stage==Stage.Await&&p3.Length==0)return null;
        if(p3.Length!=1||p3[0].Dead||p3[0].Hp<=1||boss!=0&&boss!=p3[0].Instance)return Fail();
        var a=p3[0];
        bool attackable=a.Targetable&&preview.Stage==XaiverTopStage.HelloWorldPhase&&
            preview.CurrentAttackableBoss is { } bound&&bound.Instance==a.Instance&&bound.BaseId==a.Oid&&bound.Phase==3;
        if(stage==Stage.Await)
        {
            if(a.Targetable||preview.Stage!=XaiverTopStage.Waiting||a.CastAction==XaiverTopRaidPreview.HelloWorld)return Fail();
            boss=a.Instance;stage=Stage.Hidden;return null;
        }
        if(stage==Stage.Hidden)
        {
            if(!a.Targetable)return preview.Stage==XaiverTopStage.Waiting&&a.CastAction!=XaiverTopRaidPreview.HelloWorld?null:Fail();
            if(!attackable||a.CastAction!=0)return Fail();
            stage=Stage.Ready;return null;
        }
        if(!attackable)return Fail();
        bool centered=a.NativeCastTarget==0||a.NativeCastTarget==0xE0000000||a.NativeCastTarget==boss;
        if(stage==Stage.Ready)
        {
            if(a.CastAction==0)return null;
            if(a.CastAction!=XaiverTopRaidPreview.HelloWorld||!centered||a.CastOnset<0||
               elapsed-a.CastOnset is <0 or >900||Math.Abs(a.NativeCastLength-5000)>150)return Fail();
            onset=a.CastOnset;end=onset+a.NativeCastLength;target=a.NativeCastTarget;stage=Stage.Cast;
        }
        if(stage==Stage.Cast)
        {
            bool same=a.CastAction==XaiverTopRaidPreview.HelloWorld&&centered&&a.NativeCastTarget==target&&
                Math.Abs(a.CastOnset-onset)<=150&&Math.Abs(a.NativeCastLength-(end-onset))<=150;
            if(!same)
            {
                if(elapsed<end-150||a.CastAction==XaiverTopRaidPreview.HelloWorld)return Fail();
                stage=Stage.Done;return null;
            }
            if(elapsed>=end)return null;
            return new(boss,a.Oid,1,onset,end,1122);
        }
        return null;
    }
}
