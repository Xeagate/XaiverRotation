namespace XaiverRotation.Engine;

/// <summary>Only individually source-verified, targetable, self-centred raidwide
/// recipes. A cast ID, forecast or reference timestamp alone is never authority.</summary>
public readonly record struct XaiverPartyRaidwideSpec(uint Territory, uint Phase, uint BossOid, uint Action,
    int CastMs, int Radius, int MaxOrdinal, string Label, uint SyncLevel=70, uint CastType=5, uint ActionCategory=3)
{
    public static XaiverPartyRaidwideSpec? For(uint territory) => territory switch
    {
        733 => new(733,3,XaiverUcobRaidPreview.Bahamut,9942,6000,80,4,"十億火光"),
        // BMR .3900 UWUStates L548 and L713. The third L902 is cast
        // during suppression while untargetable (L841–917): reference only.
        777 => new(777,4,XaiverUwuRaidPreview.Ultima,11143,4000,40,2,"魔導火光"),
        // BMR .3900 TOPStates L250/257: unique P3 return, one 5s raidwide.
        1122 => new(1122,3,XaiverTopRaidPreview.OmegaP3,31573,5000,100,1,"Hello, World",90,2,4),
        // BMR .3900 FRUStates P1BurnishedGlory; first exact return only.
        1238 => new(1238,1,XaiverFruRaidPreview.Fatebreaker,40170,5000,40,1,"光焰圓光",100,2,3),
        // BMR .3900 TEAStates P1Cascade; only unique armed opening cast.
        887 => new(887,1,XaiverTeaRaidPreview.LivingLiquid,18470,4000,80,1,"傾瀉",80,5,3),
        // BMR .3900 DSW1 MainPhase opens with Adelphel first Holiest of Holy.
        968 => new(968,1,XaiverDsrRaidPreview.Adelphel,25300,4000,80,1,"至聖",90,2,3),
        _ => null,
    };
    public bool Matches(uint territory,uint boss,uint action,int ordinal,long castMs) =>
        Territory==territory && BossOid==boss && Action==action && ordinal>=1 && ordinal<=MaxOrdinal &&
        castMs>=CastMs-150 && castMs<=CastMs+150;
}
