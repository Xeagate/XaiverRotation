namespace XaiverRotation.Engine;

public enum XaiverTankDefenseKind { None, SelfBuster, AllyBuster, Raidwide, Trash }
public readonly record struct XaiverTankDefenseAction(uint Row, uint Parent, uint Level, string Name, bool Recipient = false, int Mp = 0, int Oath = 0);

// Accepted mitigation receipt, not a damage receipt. Same cast uses its
// source/action/recipient and estimated end; BMR hints remain locked until
// observed absent or outside danger, never repeatedly consume from a stuck timer.
public readonly record struct XaiverTankDefenseEvent(ulong Source, uint Action, ulong Recipient,
    long CastEndsAt, bool BossModOnly = false);
public sealed class XaiverTankDefenseReceipt
{
    private readonly Queue<XaiverTankDefenseEvent> accepted = new();
    private bool bossModPending;
    public void Reset() { accepted.Clear(); bossModPending = false; }
    public void ObserveBossMod(float? remaining)
    {
        if (remaining is null || remaining is > 5) bossModPending = false;
    }
    public bool Allows(XaiverTankDefenseEvent e) =>
        e.BossModOnly ? !bossModPending :
        !accepted.Any(previous => previous.Source == e.Source && previous.Action == e.Action &&
            previous.Recipient == e.Recipient && Math.Abs(previous.CastEndsAt-e.CastEndsAt) <= 1500);
    public void Accepted(XaiverTankDefenseEvent e)
    {
        if(e.BossModOnly) bossModPending = true;
        else { if (accepted.Count >= 8) accepted.Dequeue(); accepted.Enqueue(e); }
    }
}

public static class XaiverTankDefensePolicy
{
    public static bool Supported(uint job) => job is 19 or 21 or 32 or 37;
    public static bool Legal(bool enabled, bool fighting, bool training, bool timeline, bool weave, bool continuation) =>
        enabled && fighting && !training && !timeline && weave && !continuation;
    public static bool CastImminent(float current, float total, float latest = 3.5f) =>
        float.IsFinite(current) && float.IsFinite(total) && current >= 0 && total > current &&
        total-current >= .6f && total-current <= latest && latest is >= .6f and <= 5f;
    public static bool Tankbuster(uint aid, ulong castTarget, ulong recipient, uint recipientJob) =>
        XaiverDefensiveActionIds.IsTankbuster(aid) && !XaiverDefensiveActionIds.IsAmbiguous(aid) &&
        castTarget != 0 && castTarget != 0xE000_0000 && castTarget == recipient && Supported(recipientJob);
    public static bool RaidwideCast(uint aid, bool centered, bool playerAction, bool pvp,
        bool ground, int range, int radius) =>
        XaiverDefensiveActionIds.IsRaidwideCandidate(aid) && !XaiverDefensiveActionIds.IsAmbiguous(aid) &&
        centered && !playerAction && !pvp && !ground && range == 0 && radius >= 30;
    public static bool TrashPressure(int enemies, uint hp, uint maxHp) =>
        enemies >= 3 && maxHp > 0 && hp > 0 && hp <= maxHp && (ulong)hp*100 <= (ulong)maxHp*70;
    public static bool Protected(IEnumerable<uint> statuses) => statuses.Any(id => id is
        71 or 74 or 82 or 87 or 88 or 89 or 409 or 728 or 735 or 746 or 747 or 810 or 811 or 1174 or 1178 or
        1832 or 1834 or 1836 or 1840 or 1857 or 1858 or 2674 or 2675 or 2678 or 2679 or 2680 or
        2682 or 2683 or 2684 or 3255 or 3829 or 3832 or 3835 or 3838);
    public static bool GroupProtected(IEnumerable<uint> statuses) => statuses.Any(id => id is
        726 or 727 or 1457 or 1839 or 1894 or 1934 or 1951 or 1826);
    public static bool Resources(XaiverTankDefenseAction action, uint level, int mp, int oath) =>
        level >= action.Level && mp >= action.Mp && oath >= action.Oath;

    public static XaiverTankDefenseAction[] Actions(uint job, uint level, XaiverTankDefenseKind kind)
    {
        var shortSelf = job switch
        {
            19 => level >= 82 ? new XaiverTankDefenseAction(25746,3542,82,"Holy Sheltron",Oath:50) : new(3542,3542,35,"Sheltron",Oath:50),
            21 => level >= 82 ? new(25751,3551,82,"Bloodwhetting") : new(3551,3551,56,"Raw Intuition"),
            32 => new(7393,7393,70,"The Blackest Night",true,3000),
            37 => level >= 82 ? new(25758,16161,82,"Heart of Corundum",true) : new(16161,16161,68,"Heart of Stone",true),
            _ => default
        };
        var longSelf = job switch
        {
            19 => level >= 92 ? new XaiverTankDefenseAction(36920,17,92,"Guardian") : new(17,17,38,"Sentinel"),
            21 => level >= 92 ? new(36923,44,92,"Damnation") : new(44,44,38,"Vengeance"),
            32 => level >= 92 ? new(36927,3636,92,"Shadowed Vigil") : new(3636,3636,38,"Shadow Wall"),
            37 => level >= 92 ? new(36935,16148,92,"Great Nebula") : new(16148,16148,38,"Nebula"),
            _ => default
        };
        if (!Supported(job)) return [];
        if (kind is XaiverTankDefenseKind.SelfBuster or XaiverTankDefenseKind.Trash)
            return [shortSelf, new(7531,7531,8,"Rampart"), longSelf];
        if (kind == XaiverTankDefenseKind.AllyBuster)
            return job switch
            {
                19 => [new(7382,7382,62,"Intervention",true,Oath:50)],
                21 => [new(16464,16464,76,"Nascent Flash",true)],
                32 => [shortSelf,new(25754,25754,82,"Oblation",true)],
                37 => [shortSelf],
                _ => []
            };
        if (kind == XaiverTankDefenseKind.Raidwide)
            return job switch
            {
                19 => [new(3540,3540,56,"Divine Veil")],
                21 => [new(7388,7388,68,"Shake It Off")],
                32 => [new(16471,16471,66,"Dark Missionary")],
                37 => [new(16160,16160,64,"Heart of Light")],
                _ => []
            };
        return [];
    }
}
