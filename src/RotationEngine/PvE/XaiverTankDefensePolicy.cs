namespace XaiverRotation.Engine;

public enum XaiverTankDefenseKind { None, SelfBuster, Raidwide, Trash }
public readonly record struct XaiverTankDefenseAction(uint Row, uint Parent, uint Level, string Name, bool ExplicitSelf = false, int Mp = 0, int Oath = 0);

// Accepted mitigation receipt, not a damage receipt. Same cast uses its
// source/action/recipient and estimated end; BMR hints remain locked until
// observed absent or outside danger, never repeatedly consume from a stuck timer.
public readonly record struct XaiverTankDefenseEvent(ulong Source, uint Action, ulong Recipient,
    long CastEndsAt, bool BossModOnly = false);
public sealed class XaiverTankDefenseReceipt
{
    private readonly Queue<XaiverTankDefenseEvent> accepted = new();
    private readonly HashSet<XaiverTankDefenseEvent> typedRaidwideReceipts = new();
    private bool bossModPending;
    private bool busterPending;
    private XaiverTankDefenseEvent? observedBuster;
    private long typedGigaflareEnd = -1;

    public void Reset()
    {
        accepted.Clear(); typedRaidwideReceipts.Clear(); bossModPending = busterPending = false; observedBuster = null; typedGigaflareEnd = -1;
    }
    // An accepted native typed cast must not become an unbound BMR forecast again
    // if the user stops the timeline mid-cast. The exact observed end (+150ms)
    // is a conservative quarantine, never a correlation to BMR's countdown.
    public void AcceptedTypedGigaflare(XaiverTankDefenseEvent e)
    { if(e.Action==9942) AcceptedTypedRaidwide(e); }
    public void AcceptedTypedRaidwide(XaiverTankDefenseEvent e)
    {
        if (e is not { BossModOnly: false, Action: 9942 or 11143 or 31573 or 40170 or 18470 or 25300, Source: not 0, Recipient: 0 } || e.CastEndsAt < 0)
            return;
        Accepted(e);
        typedRaidwideReceipts.Add(e);
        typedGigaflareEnd = e.CastEndsAt;
    }
    public bool SuppressUnboundBmrAfterTypedGigaflare(long now) =>
        now >= 0 && typedGigaflareEnd >= 0 && now - typedGigaflareEnd <= 150;

    public void ObserveBossMod(float? remaining, long now = -1)
    {
        if (remaining is null || !float.IsFinite(remaining.Value) || remaining is < 0 or > 5)
        {
            bossModPending = false;
            return;
        }
        if (RaidwideForecast(remaining, now) is { } forecast &&
            accepted.Any(previous => !typedRaidwideReceipts.Contains(previous) && SameRaidwide(previous, forecast)))
            bossModPending = true;
    }

    public static XaiverTankDefenseEvent? RaidwideForecast(float? remaining, long now) =>
        now >= 0 && remaining is float seconds && float.IsFinite(seconds) && seconds is >= .6f and <= 5
            ? new(0,0,0,now+(long)(seconds*1000),true) : null;

    // A BMR-only forecast has no invoker/AID. Correlate only an actual accepted
    // impact window; never let an unbound continuously visible timer suppress
    // another independent native cast. Native/native still uses exact identity.
    public static bool SameRaidwide(XaiverTankDefenseEvent first, XaiverTankDefenseEvent second) =>
        first.Recipient == 0 && second.Recipient == 0 &&
        (first.BossModOnly || second.BossModOnly
            ? first.CastEndsAt > 0 && second.CastEndsAt > 0
            : first.Source == second.Source && first.Action == second.Action) &&
        Math.Abs(first.CastEndsAt - second.CastEndsAt) <= 1500;

    public void ObserveBossModBuster(XaiverTankDefenseEvent? buster)
    {
        if (buster is not { BossModOnly: true, Recipient: not 0 } sample)
        {
            observedBuster = null;
            busterPending = false;
            return;
        }
        if (observedBuster?.Recipient != sample.Recipient)
            busterPending = false;
        observedBuster = sample;
        // Also handles a confirmed raw cast which was accepted before BMR
        // made its matching prediction available on a subsequent frame.
        if (accepted.Any(previous => SameBuster(previous, sample)))
            busterPending = true;
    }

    // Native AIDs and sources distinguish two known casts; a BMR-only event has
    // no AID/caster, so only co-recipient and overlapping activation can link it.
    public static bool SameBuster(XaiverTankDefenseEvent first, XaiverTankDefenseEvent second) =>
        first.Recipient != 0 && first.Recipient == second.Recipient &&
        (first.BossModOnly || second.BossModOnly ||
            (first.Source == second.Source && first.Action == second.Action)) &&
        Math.Abs(first.CastEndsAt-second.CastEndsAt) <= 1500;

    public bool Allows(XaiverTankDefenseEvent e)
    {
        if (e.BossModOnly && e.Recipient == 0)
            return !bossModPending && !accepted.Any(previous => !typedRaidwideReceipts.Contains(previous) && SameRaidwide(previous,e));
        // A continuously visible BMR buster remains one event even if its
        // countdown is stuck. The latch only gates BMR: a stale provider cannot
        // suppress a distinct, independently verified native cast. Matching
        // raw casts still de-duplicate against the accepted activation receipt.
        if (e.BossModOnly && e.Recipient != 0 && busterPending)
            return false;
        return !accepted.Any(previous => e.Recipient != 0 ? SameBuster(previous, e) :
            SameRaidwide(previous,e));
    }

    // Exact scoped lease ownership remains independent of unidentified forecasts.
    public bool AllowsNativeRaidwide(XaiverTankDefenseEvent e) =>
        e is { BossModOnly: false, Source: not 0, Action: not 0, Recipient: 0 } &&
        !accepted.Any(previous => !previous.BossModOnly && SameRaidwide(previous,e));

    public void Accepted(XaiverTankDefenseEvent e, bool matchedBmrRaidwide = false)
    {
        if (e.Recipient == 0 && (e.BossModOnly || matchedBmrRaidwide)) bossModPending = true;
        if (e.BossModOnly && e.Recipient == 0 && e.CastEndsAt <= 0) return;
        if (e.Recipient != 0 && (e.BossModOnly || observedBuster is { } sample && SameBuster(sample, e)))
            busterPending = true;
        if (accepted.Count >= 8) typedRaidwideReceipts.Remove(accepted.Dequeue());
        accepted.Enqueue(e);
    }
}

public static class XaiverTankDefensePolicy
{
    public static bool Supported(uint job) => job is 19 or 21 or 32 or 37;
    // Source-pinned Action.csv 5d45773d35a859bf2ea25c20616554cb508bc5ae:
    // level-sync Sentinel/Vengeance use their base-class categories, not the
    // unsynced job-only category. Match only exact rows approved in this policy.
    public static uint ExpectedActionCategory(uint job, uint action) => (job, action) switch
    {
        (19, 17) => 38,
        (21, 40 or 44) => 44,
        (19, 22 or 3542 or 25746 or 36920 or 3540) => 20,
        (21, 3551 or 25751 or 36923 or 7388) => 22,
        (32, 7393 or 3634 or 3636 or 36927 or 16471) => 98,
        (37, 16161 or 25758 or 16148 or 36935 or 16160 or 16140) => 149,
        (_, 7531 or 7535) when Supported(job) => 113,
        _ => 0
    };
    public static HashSet<uint> MigrateReprisalJobs(IEnumerable<uint>? oldDefense, IEnumerable<uint>? explicitReprisal)
        => (oldDefense ?? []).Concat(explicitReprisal ?? []).Where(Supported).ToHashSet();
    public static HashSet<uint> MigrateRaidwideJobs(IEnumerable<uint>? oldDefense, IEnumerable<uint>? explicitGroup)
        => (oldDefense ?? []).Concat(explicitGroup ?? []).Where(Supported).ToHashSet();
    public static bool MayUseReprisal(bool enabled, bool confirmedCast, bool inRange, bool protectedCaster)
        => enabled && confirmedCast && inRange && !protectedCaster;
    public static bool Legal(bool enabled, bool fighting, bool training, bool timeline, bool weave, bool continuation) =>
        enabled && fighting && !training && !timeline && weave && !continuation;
    // The driver may carry a confirmed invulnerable caster as a mitigation-only anchor.
    // A ready GCD is idle in that branch just as it is with no offensive target.
    public static bool DefenseWindow(bool safeWeave, bool gcdReady, bool mitigationOnly,
        bool hasAnchor, bool confirmedAnchorImmunity) =>
        safeWeave || (mitigationOnly && gcdReady && (!hasAnchor || confirmedAnchorImmunity));
    // A committed GNB combo normally wins its weave. An already verified
    // local tankbuster may preempt only when the remaining time matches its
    // event and the next weaponskill would likely close the defense window.
    public static bool UrgentSelfBusterMayPreemptContinuation(XaiverTankDefenseEvent e, ulong self,
        long now, float remaining) => self != 0 && self != 0xE000_0000 && e.Recipient == self &&
        (e.BossModOnly ? e.Source == 0 && e.Action == 0 : e.Source != 0 && e.Action != 0) &&
        float.IsFinite(remaining) && remaining is >= .6f and <= 1.5f && now >= 0 &&
        e.CastEndsAt > now && e.CastEndsAt - now is >= 599 and <= 1500 &&
        MathF.Abs((e.CastEndsAt - now) / 1000f - remaining) <= .01f;
    public static bool CastImminent(float current, float total, float latest = 3.5f) =>
        float.IsFinite(current) && float.IsFinite(total) && current >= 0 && total > current &&
        total-current >= .6f && total-current <= latest && latest is >= .6f and <= 5f;
    public static bool SelfTankbuster(uint aid, ulong castTarget, ulong self, uint selfJob) =>
        XaiverDefensiveActionIds.IsTankbuster(aid) && !XaiverDefensiveActionIds.IsAmbiguous(aid) &&
        castTarget != 0 && castTarget != 0xE000_0000 && castTarget == self && Supported(selfJob);
    public static bool RaidwideCast(uint aid, bool centered, bool playerAction, bool pvp,
        bool ground, int range, int radius) =>
        XaiverDefensiveActionIds.IsRaidwideCandidate(aid) && !XaiverDefensiveActionIds.IsAmbiguous(aid) &&
        centered && !playerAction && !pvp && !ground && range == 0 && radius >= 30;
    public static bool TrashPressure(int enemies, uint hp, uint maxHp) =>
        enemies >= 3 && maxHp > 0 && hp > 0 && hp <= maxHp && (ulong)hp*100 <= (ulong)maxHp*70;
    public static bool Protected(IEnumerable<uint> statuses) => statuses.Any(id => id is
        71 or 74 or 77 or 82 or 87 or 88 or 89 or 409 or 728 or 735 or 746 or 747 or 810 or 811 or 1174 or 1178 or
        1832 or 1834 or 1836 or 1840 or 1857 or 1858 or 2674 or 2675 or 2678 or 2679 or 2680 or
        2682 or 2683 or 2684 or 3255 or 3829 or 3832 or 3835 or 3838);
    // Pinned Status.csv: 1857 Nascent Flash is caster heal-on-weaponskill,
    // while 1858 Nascent Glint is recipient damage reduction. The former alone
    // cannot prove mitigation of an already-confirmed self tankbuster.
    public static bool SelfBusterProtected(IEnumerable<uint> statuses) =>
        Protected(statuses.Where(id => id != 1857u));
    // Shake It Off consumes specific WAR mitigation (Thrill, Vengeance/
    // Damnation, Raw Intuition/Bloodwhetting), not either Rampart status.
    // Keep the prior conservative policy for every other personal status.
    public static bool WarriorShakeItOffBlocked(IEnumerable<uint> statuses) =>
        Protected(statuses.Where(id => id is not (71u or 1191u)));
    // Native Status sheet 71 and 1191 are both Rampart; 1191 includes the
    // healing-recovery variant (Enhanced Rampart Lv94). Only the ordinary
    // trash coverage guard is changed; existing self-buster/timeline rules stay independent.
    public static bool OrdinaryTrashProtected(IEnumerable<uint> statuses) =>
        statuses.Contains(1191u) || Protected(statuses);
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
            return job switch
            {
                19 when level >= 52 => [shortSelf, new(7531,7531,8,"Rampart"), new(22,22,52,"Bulwark"), longSelf],
                32 when level >= 45 => [shortSelf, new(3634,3634,45,"Dark Mind"), new(7531,7531,8,"Rampart"), longSelf],
                // Thrill is eHP, not a percentage reduction; fallback after ordinary mitigations.
                21 when level >= 30 => [shortSelf, new(7531,7531,8,"Rampart"), longSelf, new(40,40,30,"Thrill of Battle")],
                37 when level >= 6 => [shortSelf, new(7531,7531,8,"Rampart"), longSelf, new(16140,16140,6,"Camouflage")],
                _ => [shortSelf, new(7531,7531,8,"Rampart"), longSelf]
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
