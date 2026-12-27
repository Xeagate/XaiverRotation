namespace XaiverRotation.Engine;

/// <summary>Only individually source-verified, targetable, self-centred raidwide
/// recipes. A cast ID, forecast or reference timestamp alone is never authority.</summary>
public readonly record struct XaiverPartyRaidwideSpec(uint Territory, uint Phase, uint BossOid, uint Action,
    int CastMs, int Radius, int MaxOrdinal, string Label)
{
    public static XaiverPartyRaidwideSpec? For(uint territory) => territory switch
    {
        733 => new(733,3,XaiverUcobRaidPreview.Bahamut,9942,6000,80,4,"十億火光"),
        // BMR .3900 UWUStates L548 and L713. The third L902 is cast
        // during suppression while untargetable (L841–917): reference only.
        777 => new(777,4,XaiverUwuRaidPreview.Ultima,11143,4000,40,2,"魔導火光"),
        _ => null,
    };
    public bool Matches(uint territory,uint boss,uint action,int ordinal,long castMs) =>
        Territory==territory && BossOid==boss && Action==action && ordinal>=1 && ordinal<=MaxOrdinal &&
        castMs>=CastMs-150 && castMs<=CastMs+150;
}
