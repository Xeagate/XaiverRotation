namespace XaiverRotation.Engine;

/// <summary>First P1 Burnished Glory only. Strict original BMR .3900 phase order:
/// same Fatebreaker opening Cyclonic, Powder Mark, Utopian Sky, positive hidden
/// then selectable idle return. No missing sample, effect, or nominal seconds.</summary>
internal sealed class XaiverFruBurnishedGloryReference
{
    private enum Stage { Await, Cyclonic, Powder, Sky, WaitHidden, Hidden, Ready, Live, Done, Invalid }
    private Stage stage;
    private ulong boss,target;
    private uint active;
    private long sampled=-1,onset=-1,end=-1;
    public void Reset(){stage=Stage.Await;boss=target=0;active=0;sampled=onset=end=-1;}
    public void Invalidate()=>stage=Stage.Invalid;
    public XaiverUcobGigaflareEvidence? Observe(XaiverFruRaidObserver preview,long elapsed,
        IReadOnlyList<XaiverFruActor> actors,bool combat,bool suppressed)
    {
        if(stage is Stage.Invalid or Stage.Done)return null;
        XaiverUcobGigaflareEvidence? Fail(){Invalidate();return null;}
        if(!combat||suppressed||elapsed<0||sampled>=0&&(elapsed<sampled||elapsed-sampled>500))return Fail();
        sampled=elapsed;
        if(actors.Any(a=>a.Oid!=XaiverFruRaidPreview.Fatebreaker&&a.Targetable&&!a.Dead))return Fail();
        var rows=actors.Where(a=>a.Oid==XaiverFruRaidPreview.Fatebreaker&&a.Instance!=0).Take(2).ToArray();
        if(rows.Length!=1||rows[0].Dead||!rows[0].NativeSampleValid||rows[0].Hp<=1||boss!=0&&boss!=rows[0].Instance)return Fail();
        var a=rows[0];
        if(preview.Phase!=FruReadOnlyPhase.P1)return Fail();
        bool attackable=a.Targetable&&preview.CurrentAttackableBoss is { } bound&&bound.Instance==a.Instance&&bound.BaseId==a.Oid&&bound.Phase==1;
        bool centered=a.NativeCastTarget==0||a.NativeCastTarget==0xE0000000||a.NativeCastTarget==a.Instance;
        if(stage==Stage.Await)
        {
            if(!attackable||a.CastAction!=0)return Fail();
            boss=a.Instance;stage=Stage.Cyclonic;return null;
        }
        if(stage==Stage.WaitHidden)
        {
            if(a.CastAction!=0)return Fail();
            if(!a.Targetable)stage=Stage.Hidden;
            else if(!attackable||elapsed>end+500)return Fail();
            return null;
        }
        if(stage==Stage.Hidden)
        {
            if(!a.Targetable)return a.CastAction==0?null:Fail();
            if(!attackable||a.CastAction!=0)return Fail();
            stage=Stage.Ready;return null;
        }
        var length=stage switch{Stage.Cyclonic=>6500,Stage.Powder=>5000,Stage.Sky=>4000,Stage.Ready=>5000,Stage.Live=>5000,_=>0};
        bool allowed=stage switch
        {
            Stage.Cyclonic=>a.CastAction is 40144 or 40148&&centered,
            Stage.Powder=>a.CastAction==40168&&XaiverUcobDrkMitigation.HasKnownTarget(a.NativeCastTarget)&&a.NativeCastTarget!=boss,
            Stage.Sky=>a.CastAction is 40154 or 40155&&centered,
            Stage.Ready or Stage.Live=>a.CastAction==40170&&centered,
            _=>false
        };
        if(active==0)
        {
            if(!attackable)return Fail();
            if(a.CastAction==0)return null;
            if(!allowed||a.CastOnset<0||elapsed-a.CastOnset is <0 or >900||Math.Abs(a.NativeCastLength-length)>150)return Fail();
            active=a.CastAction;onset=a.CastOnset;end=onset+a.NativeCastLength;target=a.NativeCastTarget;
            if(stage==Stage.Ready)stage=Stage.Live;
        }
        else if(a.CastAction!=active)
        {
            // Positive cast finish, never a missed/cancelled preamble. First raidwide
            // is retired whether or not any mitigation was accepted.
            if(a.CastAction!=0||elapsed<end-150||elapsed>end+500)return Fail();
            active=0;
            switch(stage)
            {
                case Stage.Cyclonic: if(!attackable)return Fail();stage=Stage.Powder;break;
                case Stage.Powder: if(!attackable)return Fail();stage=Stage.Sky;break;
                case Stage.Sky:
                    // This mechanic must really hide the original boss before
                    // returning. Allow one observed idle targetable sample as the cast ends.
                    if(a.Targetable){stage=Stage.WaitHidden;return null;}
                    stage=Stage.Hidden;return null;
                case Stage.Live: stage=Stage.Done;break;
            }
            return null;
        }
        else if(!allowed||!attackable||a.NativeCastTarget!=target||Math.Abs(a.CastOnset-onset)>150||Math.Abs(a.NativeCastLength-(end-onset))>150)return Fail();
        if(stage==Stage.Live&&elapsed<end)return new(boss,a.Oid,1,onset,end,1238);
        return null;
    }
}
