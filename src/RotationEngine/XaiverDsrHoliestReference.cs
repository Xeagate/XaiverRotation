namespace XaiverRotation.Engine;

/// <summary>Positive two-actor first P1 opening only. No P2 checkpoint or fixed combat clock fallback.</summary>
internal sealed class XaiverDsrHoliestReference
{
    private enum Stage { Await, Ready, Cast, Done, Invalid }
    private Stage stage;
    private ulong boss,other,target;
    private uint hp,otherHp;
    private long prep=-1,sampled=-1,onset=-1,end=-1;
    private bool prepared;
    public void Reset(){stage=Stage.Await;boss=other=target=0;hp=otherHp=0;prep=sampled=onset=end=-1;prepared=false;}
    public void Invalidate(){stage=Stage.Invalid;prepared=false;}
    private static bool Idle(XaiverDsrActor a)=>!a.IsCasting&&a.Cast==0;
    private static (XaiverDsrActor A,XaiverDsrActor G)? Pair(IReadOnlyList<XaiverDsrActor> actors)
    {
        var a=actors.Where(a=>a.Oid==XaiverDsrRaidPreview.Adelphel).Take(2).ToArray();
        var g=actors.Where(a=>a.Oid==XaiverDsrRaidPreview.Grinnaux).Take(2).ToArray();
        var c=actors.Where(a=>a.Oid==XaiverDsrRaidPreview.Charibert).Take(2).ToArray();
        if(a.Length!=1||g.Length!=1||c.Length>1||a[0].Id==g[0].Id||
           c.Any(x=>x.Id==0||x.Id==a[0].Id||x.Id==g[0].Id||x.Targetable||!Idle(x))||
           actors.Any(x=>x.Oid!=XaiverDsrRaidPreview.Adelphel&&x.Oid!=XaiverDsrRaidPreview.Grinnaux&&x.Oid!=XaiverDsrRaidPreview.Charibert&&x.Targetable&&!x.Dead))return null;
        static bool Positive(XaiverDsrActor x)=>x.Id!=0&&x.NativeSnapshot&&x.NativeSampleValid&&x.Targetable&&!x.Dead&&x.Hp>1&&x.MaxHp>=x.Hp;
        return Positive(a[0])&&Positive(g[0])?(a[0],g[0]):null;
    }
    public void Prepare(IReadOnlyList<XaiverDsrActor> actors,long tick,bool safe)
    {
        if(stage!=Stage.Await)return;
        if(!safe||tick<0||Pair(actors) is not {} pair||!Idle(pair.A)||!Idle(pair.G)||pair.A.NativeCombat||pair.G.NativeCombat||pair.A.Hp!=pair.A.MaxHp||pair.G.Hp!=pair.G.MaxHp)
        {prepared=false;boss=other=0;hp=otherHp=0;prep=-1;return;}
        var (a,g)=pair;
        prepared=boss==a.Id&&other==g.Id&&hp==a.MaxHp&&otherHp==g.MaxHp&&prep>=0&&tick-prep is >0 and <=500;
        boss=a.Id;other=g.Id;hp=a.MaxHp;otherHp=g.MaxHp;prep=tick;
    }
    public XaiverUcobGigaflareEvidence? Observe(XaiverDsrRaidPreview preview,long tick,long elapsed,IReadOnlyList<XaiverDsrActor> actors,bool combat,bool suppressed)
    {
        if(stage is Stage.Invalid or Stage.Done)return null;
        XaiverUcobGigaflareEvidence? Fail(){Invalidate();return null;}
        if(!combat||suppressed||elapsed<0||tick<0||sampled>=0&&(elapsed<sampled||elapsed-sampled>500)||
           preview.LatestObservedPhase>1||Pair(actors) is not {} pair)return Fail();
        var (a,g)=pair;
        if(!a.NativeCombat||!g.NativeCombat||a.Id!=boss||g.Id!=other||a.MaxHp!=hp||g.MaxHp!=otherHp||!Idle(g))return Fail();
        sampled=elapsed;
        if(stage==Stage.Await)
        {
            if(!prepared||prep<0||tick-prep is <=0 or >500||elapsed>500||!Idle(a))return Fail();
            stage=Stage.Ready;return null;
        }
        bool centered=a.NativeCastTarget==0||a.NativeCastTarget==0xE0000000||a.NativeCastTarget==boss;
        if(stage==Stage.Ready)
        {
            if(Idle(a))return null;
            if(!a.IsCasting||a.Cast!=25300||!centered||a.CastOnset<0||elapsed-a.CastOnset is <0 or >900||Math.Abs(a.NativeCastLength-4000)>150)return Fail();
            onset=a.CastOnset;end=onset+a.NativeCastLength;target=a.NativeCastTarget;stage=Stage.Cast;
        }
        if(stage==Stage.Cast)
        {
            bool same=a.IsCasting&&a.Cast==25300&&centered&&a.NativeCastTarget==target&&Math.Abs(a.CastOnset-onset)<=150&&Math.Abs(a.NativeCastLength-(end-onset))<=150;
            if(!same){if(elapsed<end-150||!Idle(a))return Fail();stage=Stage.Done;return null;}
            if(elapsed>=end)return null;
            return new(boss,a.Oid,1,onset,end,968,other);
        }
        return null;
    }
}
