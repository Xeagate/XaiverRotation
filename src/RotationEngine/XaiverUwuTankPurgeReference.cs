namespace XaiverRotation.Engine;

/// <summary>Ordinal evidence for only the first two targetable Tank Purges.
/// P4 native Ultima -> real targetable return -> Purge1 -> completed Predation
/// and disappearance/return -> completed Annihilation and disappearance/return -> Purge2.
/// All durations are verified cast lengths, never planned delays. No reconstruction
/// from a missed actor/sample, canceled cast or BMR forecast.</summary>
internal sealed class XaiverUwuTankPurgeReference
{
    private enum Stage { Initial, InitialCast, InitialReturn, First, Purge1, Predation,
        PredationCast, PredationHide, PredationReturn, Annihilation, AnnihilationCast,
        AnnihilationHide, AnnihilationReturn, Second, Purge2, Done, Invalid }
    private Stage stage;
    private int phase;
    private long sampledAt=-1, onset=-1,end=-1;
    private uint expectedCast;
    private ulong boss,target;
    private bool initialHidden;
    public void Reset(){stage=Stage.Initial;phase=0;sampledAt=onset=end=-1;expectedCast=0;boss=target=0;initialHidden=false;}
    public void Invalidate()=>stage=Stage.Invalid;
    public XaiverUcobGigaflareEvidence? Observe(XaiverUwuRaidPreview preview,long elapsed,
        IReadOnlyList<XaiverUwuActor> actors,bool nativeCombat,bool suppressed)
    {
        if(stage is Stage.Invalid or Stage.Done)return null;
        XaiverUcobGigaflareEvidence? Invalid(){Invalidate();return null;}
        var current=preview.Phase;
        if(current==0)return null;
        if(suppressed || elapsed<0 || (sampledAt>=0&&(elapsed<sampledAt||elapsed-sampledAt>500)) ||
           current<phase||current>phase+1)return Invalid();
        sampledAt=elapsed;phase=current;
        if(current<4)return null; // original observer proves positive primal retirement.
        var candidates=actors.Where(a=>a.BaseId==XaiverUwuRaidPreview.Ultima&&a.Id!=0).Take(2).ToArray();
        if(candidates.Length!=1 || candidates[0].Dead || candidates[0].Hp<=1)return Invalid();
        var a=candidates[0];
        if(boss!=0&&boss!=a.Id)return Invalid();
        bool attackable=a.Targetable && preview.CurrentAttackableBoss is { } bound &&
            bound.Instance==a.Id&&bound.BaseId==a.BaseId&&bound.Phase==4;
        bool centered=a.NativeCastTarget==0||a.NativeCastTarget==0xE000_0000||a.NativeCastTarget==a.Id;
        bool Begin(uint cast,long length,Stage next,bool requireAttackable)
        {
            if(a.Cast!=cast||a.CastOnset<0||elapsed-a.CastOnset is <0 or >900||
               Math.Abs(a.NativeCastLength-length)>150||!centered||!nativeCombat||a.SuppressHint||
               requireAttackable&&!attackable)return false;
            expectedCast=cast;onset=a.CastOnset;end=onset+a.NativeCastLength;target=a.NativeCastTarget;
            stage=next;return true;
        }
        bool Same()=>a.Cast==expectedCast&&Math.Abs(a.CastOnset-onset)<=150&&
            Math.Abs(a.NativeCastLength-(end-onset))<=150&&a.NativeCastTarget==target&&centered;
        bool Completed()=>elapsed>=end-150 && !Same();
        // Every one of these phases must follow the positively observed initial
        // cast. No late pull or arbitrary 11143 may manufacture an ordinal.
        if(stage==Stage.Initial)
        {
            boss=a.Id;
            if(!Begin(11147,5000,Stage.InitialCast,false))return Invalid();
            initialHidden=!a.Targetable;
            return null;
        }
        if(stage==Stage.InitialCast)
        {
            initialHidden|=!a.Targetable;
            if(!Completed())return Same() ? null:Invalid();
            if(a.Cast==11147)return Invalid();
            stage=Stage.InitialReturn;
        }
        if(stage==Stage.InitialReturn)
        {
            initialHidden|=!a.Targetable;
            if(!attackable)
                return a.Cast==0 ? null:Invalid();
            if(!initialHidden)return Invalid();
            stage=Stage.First;
        }
        if(stage==Stage.First)
        {
            if(!attackable)return Invalid();
            if(a.Cast==0)return null;
            if(!Begin(11143,4000,Stage.Purge1,true))return Invalid();
        }
        if(stage is Stage.Purge1 or Stage.Purge2)
        {
            var ordinal=stage==Stage.Purge1?1:2;
            if(!attackable||!nativeCombat)return Invalid();
            if(!Completed())
            {
                if(!Same()||a.SuppressHint)return Invalid();
                return new(boss,a.BaseId,ordinal,onset,end,777);
            }
            // A distinct cast before the original actual end was not completion.
            if(a.Cast==11143)return Invalid();
            stage=ordinal==1?Stage.Predation:Stage.Done;
            if(stage==Stage.Done)return null;
        }
        if(stage==Stage.Predation||stage==Stage.Annihilation)
        {
            if(!attackable||a.Cast is 11143 or 11597)return Invalid();
            uint cast=stage==Stage.Predation?11126u:11596u;
            if(a.Cast!=cast)return null;
            if(!Begin(cast,3000,stage==Stage.Predation?Stage.PredationCast:Stage.AnnihilationCast,true))return Invalid();
            return null;
        }
        if(stage is Stage.PredationCast or Stage.AnnihilationCast)
        {
            bool pred=stage==Stage.PredationCast;
            if(!Completed())return Same()&&attackable ? null:Invalid();
            if(a.Cast==expectedCast||a.Cast==11143)return Invalid();
            stage=pred?Stage.PredationHide:Stage.AnnihilationHide;
        }
        if(stage is Stage.PredationHide or Stage.AnnihilationHide)
        {
            if(a.Cast is 11143 or 11597)return Invalid();
            if(a.Targetable)return attackable?null:Invalid();
            if(a.Cast!=0)return Invalid();
            stage=stage==Stage.PredationHide?Stage.PredationReturn:Stage.AnnihilationReturn;
        }
        if(stage is Stage.PredationReturn or Stage.AnnihilationReturn)
        {
            if(!a.Targetable)return a.Cast==0?null:Invalid();
            if(!attackable)return Invalid();
            stage=stage==Stage.PredationReturn?Stage.Annihilation:Stage.Second;
            if(a.Cast is 11143 or 11597 && stage==Stage.Annihilation)return Invalid();
        }
        if(stage==Stage.Second)
        {
            if(!attackable||a.Cast==11597)return Invalid();
            if(a.Cast!=11143)return null;
            if(!Begin(11143,4000,Stage.Purge2,true))return Invalid();
            return new(boss,a.BaseId,2,onset,end,777);
        }
        return null;
    }
}
