namespace XaiverRotation.Engine;

/// <summary>Independent per-job preference for an extra, earlier
/// ordinary-dungeon pull defence trigger. Existing 3/70 behaviour is unchanged.</summary>
public readonly record struct XaiverTankPullDefenseOptions(bool Enabled, int MinimumEnemies, int HpLimitPercent)
{
    public static XaiverTankPullDefenseOptions Default => new(true,2,100);
    public static XaiverTankPullDefenseOptions Disabled => new(false,2,100);
    public bool Valid => MinimumEnemies is >= 2 and <= 8 && HpLimitPercent is >= 1 and <= 100;
    public XaiverTankPullDefenseOptions Normalize() => Valid ? this : Disabled;
}

public readonly record struct XaiverTankPullScope(ulong Actor,uint Job,uint Territory,uint Duty,ulong Selected);
public readonly record struct XaiverTankPullEnemy(ulong Id,uint BaseId,float Distance,bool TargetsSelf,bool Damaged);
public readonly record struct XaiverTankPullProof(XaiverTankPullScope Scope,XaiverTankPullDefenseOptions Options,
    long SampledAt,uint Hp,uint MaxHp,long PackEpoch=0)
{
    public bool Fresh(XaiverTankPullScope scope,XaiverTankPullDefenseOptions options,long now,uint hp,uint maxHp) =>
        options.Enabled && options.Valid && Scope==scope && Options==options &&
        SampledAt>=0 && now-SampledAt is >= 0 and <= 150 && Hp==hp && MaxHp==maxHp;
}

/// <summary>Only observed, contiguous local HP and a stable, identifiable
/// close pack. Does not infer damage source or claim a player's attack landed.
/// Never persists or exports identities. A first full-HP sample cannot grant
/// the extra trigger; a later heal back to 100% may retain recent evidence.</summary>
public sealed class XaiverTankPullWitness
{
    private XaiverTankPullScope scope;
    private XaiverTankPullDefenseOptions options;
    private (ulong Id,uint BaseId)[] pack=[];
    private uint hp,maxHp;
    private long sampled=-1, loss=-1, packEpoch;
    private void NewPack() => packEpoch = packEpoch == long.MaxValue ? 1 : packEpoch + 1;
    public void Reset() { NewPack();scope=default;options=default;pack=[];hp=maxHp=0;sampled=loss=-1; }

    public XaiverTankPullProof? Observe(XaiverTankPullScope context,XaiverTankPullDefenseOptions preference,
        long now,uint currentHp,uint currentMaxHp,IReadOnlyList<XaiverTankPullEnemy> enemies)
    {
        if (!preference.Enabled || !preference.Valid || context.Actor is 0 or 0xE0000000 ||
            !XaiverTankDefensePolicy.Supported(context.Job) || context.Territory==0 || context.Duty==0 ||
            context.Selected is 0 or 0xE0000000 || now<0 || currentHp==0 || currentHp>currentMaxHp ||
            enemies.Count is <2 or >64 || enemies.Any(e=>e.Id is 0 or 0xE0000000 || e.BaseId==0 ||
                !float.IsFinite(e.Distance) || e.Distance is <0 or >25) ||
            enemies.Select(e=>e.Id).Distinct().Count()!=enemies.Count)
        { Reset();return null; }
        var close=enemies.Where(e=>e.TargetsSelf && e.Distance<=3).OrderBy(e=>e.Id).ToArray();
        if(close.Length<preference.MinimumEnemies || close.Length*10<=enemies.Count*3 ||
            !close.Any(e=>e.Damaged) || !close.Any(e=>e.Id==context.Selected))
        { Reset();return null; }
        var nextPack=close.Select(e=>(e.Id,e.BaseId)).ToArray();
        if(scope!=context || options!=preference || maxHp!=currentMaxHp || sampled<0 ||
            now-sampled is <0 or >500 || !pack.SequenceEqual(nextPack))
        { NewPack();loss=-1;pack=nextPack; }
        else if(currentHp<hp) loss=now;
        (scope,options,sampled,hp,maxHp)=(context,preference,now,currentHp,currentMaxHp);
        return loss>=0 && now-loss is >=0 and <=8000 &&
            (ulong)currentHp*100<=(ulong)currentMaxHp*(uint)preference.HpLimitPercent
            ? new(context,preference,now,currentHp,currentMaxHp,packEpoch):null;
    }
}

/// <summary>May release the existing five-second ordinary defense receipt only
/// when the exact DRK's admitted TBN became an observed own shield and then
/// disappeared substantially before its observed expiry. No action sender.
/// A new/different pack, actor, selected target, duty, option, gap, timeline,
/// unconfirmed/foreign status, or natural expiry cannot qualify.</summary>
public sealed class XaiverTankPullShieldRecovery
{
    private XaiverTankPullScope scope;
    private XaiverTankPullDefenseOptions options;
    private long epoch, accepted=-1, last=-1;
    private uint maxHp;
    private float remaining;
    private bool seen, broken;
    public bool Active => accepted>=0;
    public void Reset() { scope=default;options=default;epoch=0;accepted=last=-1;maxHp=0;remaining=0;seen=broken=false; }
    public void Arm(XaiverTankPullProof? proof,long now,float? ownShieldBefore)
    {
        Reset();
        if(proof is not {} p || p.Scope.Job!=32 || p.Scope.Actor is 0 or 0xE0000000 || p.Scope.Selected is 0 or 0xE0000000 ||
            p.Scope.Territory==0 || p.Scope.Duty==0 || p.PackEpoch<=0 || p.Hp==0 || p.Hp>p.MaxHp || ownShieldBefore!=0 ||
            !p.Fresh(p.Scope,p.Options,now,p.Hp,p.MaxHp)) return;
        (scope,options,epoch,maxHp,accepted,last)=(p.Scope,p.Options,p.PackEpoch,p.MaxHp,now,now);
    }
    public bool Observe(XaiverTankPullProof? proof,long now,float? ownShield)
    {
        bool Fail(){Reset();return false;}
        if(!Active || now-accepted is <0 or >=5000 || now-last is <0 or >250) return Fail();
        // The native sampler may withhold its cached proof briefly when HP
        // changes between poll samples. Never authorize during that gap. A
        // reset or different pack must return a different epoch on revalidation.
        if(proof is not {} p) return false;
        if(p.Scope!=scope || p.Options!=options || p.PackEpoch!=epoch ||
            p.Hp==0 || p.Hp>p.MaxHp || p.MaxHp!=maxHp || !p.Fresh(scope,options,now,p.Hp,p.MaxHp) || ownShield is not {} seconds || !float.IsFinite(seconds) || seconds<0 || seconds>15)
            return Fail();
        var gap=now-last; last=now;
        if(seconds>0)
        {
            if(broken || seen && seconds>remaining+.5f) return Fail(); // different/reacquired shield
            seen=true;remaining=seconds;return false;
        }
        if(!seen) return false; // native acceptance alone never proves protection
        if(!broken)
        {
            // A disappearing effect near natural expiry (including sample lag)
            // is deliberately not evidence of an early break.
            if(remaining*1000 <= gap+750) return Fail();
            broken=true;
        }
        return true;
    }
}
