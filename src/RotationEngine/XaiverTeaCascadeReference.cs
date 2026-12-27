namespace XaiverRotation.Engine;

/// <summary>First actual Living Liquid Cascade only. The BMR opening Fluid Swing
/// is an instantaneous effect, not a cast predicate. Require positive full-HP
/// idle, noncombat, unique actor samples just before a genuine native combat
/// edge, then that same living actor's first real cast. No schedule inference.</summary>
internal sealed class XaiverTeaCascadeReference
{
    private enum Stage { Await, Ready, Cast, Done, Invalid }
    private Stage stage;
    private ulong boss,target;
    private uint maxHp;
    private bool prepared;
    private long prepAt=-1,sampled=-1,onset=-1,end=-1;
    public void Reset(){stage=Stage.Await;boss=target=0;maxHp=0;prepared=false;prepAt=sampled=onset=end=-1;}
    public void Invalidate(){stage=Stage.Invalid;prepared=false;}
    private static XaiverTeaActor? Unique(IReadOnlyList<XaiverTeaActor> actors)
    {
        // Hand spawns during P1; it and all other live selectable phase actors
        // invalidate the first-cast evidence. Dormant untargetable future bosses
        // may legitimately exist throughout the fight.
        if(actors.Any(a=>a.Oid==XaiverTeaRaidPreview.LiquidHand&&a.Instance!=0&&!a.Dead||
                         a.Oid!=XaiverTeaRaidPreview.LivingLiquid&&a.Targetable&&!a.Dead))return null;
        var rows=actors.Where(a=>a.Oid==XaiverTeaRaidPreview.LivingLiquid&&a.Instance!=0).Take(2).ToArray();
        return rows.Length==1&&rows[0].Targetable&&!rows[0].Dead&&rows[0].Hp>1&&rows[0].MaxHp>=rows[0].Hp&&rows[0].NativeSampleValid
            ? rows[0]:null;
    }
    public void Prepare(IReadOnlyList<XaiverTeaActor> actors,long tick,bool safe)
    {
        if(stage!=Stage.Await)return;
        if(!safe||tick<0||Unique(actors) is not { } a||a.NativeCombat||a.IsCasting||a.Cast!=0||a.Hp!=a.MaxHp)
        {prepared=false;boss=0;maxHp=0;prepAt=-1;return;}
        prepared=boss==a.Instance&&maxHp==a.MaxHp&&prepAt>=0&&tick-prepAt is >0 and <=500;
        boss=a.Instance;maxHp=a.MaxHp;prepAt=tick;
    }
    public XaiverUcobGigaflareEvidence? Observe(XaiverTeaRaidPreview preview,long tick,long elapsed,
        IReadOnlyList<XaiverTeaActor> actors,bool combat,bool suppressed)
    {
        if(stage is Stage.Invalid or Stage.Done)return null;
        XaiverUcobGigaflareEvidence? Fail(){Invalidate();return null;}
        if(!combat||suppressed||elapsed<0||tick<0||sampled>=0&&(elapsed<sampled||elapsed-sampled>500)||
           preview.Phase!=1||Unique(actors) is not { } a||!a.NativeCombat||boss!=a.Instance||maxHp!=a.MaxHp)return Fail();
        sampled=elapsed;
        if(stage==Stage.Await)
        {
            // Positive actual combat edge after a fresh armed noncombat witness,
            // not merely an idle boss found mid-fight. No first cast already in flight.
            if(!prepared||prepAt<0||tick-prepAt is <=0 or >500||elapsed>500||
               a.IsCasting||a.Cast!=0)return Fail();
            stage=Stage.Ready;return null;
        }
        bool centered=a.NativeCastTarget==0||a.NativeCastTarget==0xE0000000||a.NativeCastTarget==boss;
        if(stage==Stage.Ready)
        {
            if(!a.IsCasting&&a.Cast==0)return null;
            if(!a.IsCasting||a.Cast!=18470||!centered||a.CastOnset<0||
               elapsed-a.CastOnset is <0 or >900||Math.Abs(a.NativeCastLength-4000)>150)return Fail();
            onset=a.CastOnset;end=onset+a.NativeCastLength;target=a.NativeCastTarget;stage=Stage.Cast;
        }
        if(stage==Stage.Cast)
        {
            bool same=a.IsCasting&&a.Cast==18470&&centered&&a.NativeCastTarget==target&&
                Math.Abs(a.CastOnset-onset)<=150&&Math.Abs(a.NativeCastLength-(end-onset))<=150;
            if(!same)
            {
                if(elapsed<end-150||a.IsCasting||a.Cast!=0)return Fail();
                stage=Stage.Done;return null;
            }
            if(elapsed>=end)return null;
            return new(boss,a.Oid,1,onset,end,887);
        }
        return null;
    }
}
