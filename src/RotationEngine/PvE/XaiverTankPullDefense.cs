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
    long SampledAt,uint Hp,uint MaxHp)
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
    private long sampled=-1, loss=-1;
    public void Reset() { scope=default;options=default;pack=[];hp=maxHp=0;sampled=loss=-1; }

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
        { loss=-1;pack=nextPack; }
        else if(currentHp<hp) loss=now;
        (scope,options,sampled,hp,maxHp)=(context,preference,now,currentHp,currentMaxHp);
        return loss>=0 && now-loss is >=0 and <=8000 &&
            (ulong)currentHp*100<=(ulong)currentMaxHp*(uint)preference.HpLimitPercent
            ? new(context,preference,now,currentHp,currentMaxHp):null;
    }
}
