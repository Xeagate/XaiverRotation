namespace XaiverRotation.Engine;

/// <summary>Explicit UCoB V4 team profile only. The team's two observed clears
/// first stack raid buffs at 36-39s, but an actual early/late party change wins.
/// A missing buff never halts normal weaponskills or holds the opener indefinitely.</summary>
public static class XaiverUcobDrkTeamBurst
{
    public const long OpeningFallbackMs = 41500;

    public static bool InTeamBurst(IEnumerable<(uint Status,float Remaining)> self,
        IEnumerable<(uint Status,float Remaining)> enemy)
    {
        // Source-pinned existing buff IDs: Searing Light 2703, Divination 1878,
        // Embolden 1239, Chain Stratagem on the enemy 1221. Require at least two
        // distinct currently observed, still-useful effects, not wallpaper timer.
        static bool Fresh(float s) => float.IsFinite(s) && s >= 10 && s <= 30;
        var evidence = self.Where(s=>s.Status is 2703 or 1878 or 1239 && Fresh(s.Remaining))
            .Select(s=>s.Status).Distinct().Count();
        if(enemy.Any(s=>s.Status==1221 && Fresh(s.Remaining))) evidence++;
        return evidence >= 2;
    }

    public static bool HoldOpening(bool authorized, int phase, long? elapsed, bool alreadyReleased, bool actualTeamBurst)
        => authorized && phase is 0 or 1 && !alreadyReleased && elapsed is >= 0 and < OpeningFallbackMs && !actualTeamBurst;

    // Three observed team windows in this clear (P1 opening, P3 ~7:46,
    // P5 ~14:15). The envelopes qualify candidates only: actual party buffs,
    // native-ready Delirium, legal item weave, inventory and the user's
    // selected medicine / enable settings must independently prove execution.
    public static int MedicineSlot(bool authorized, int phase, long? elapsed, bool actualTeamBurst)
        => !authorized || !actualTeamBurst || elapsed is not long t ? 0 :
        phase == 1 && t is >= 25_000 and <= 45_000 ? 1 :
        phase == 3 && (t is >= 300_000 and <= 350_000 or >= 425_000 and <= 505_000) ? 2 :
        phase == 5 && t is >= 820_000 and <= 895_000 ? 3 : 0;

    /// <summary>V5 file-owned medicine windows use the existing observed envelopes.
    /// The P3 primary and backup windows continue to share a once-per-pull slot.
    /// No matching enabled node means no item, even if global medicine is enabled.</summary>
    public static uint NodeMedicineRow(IReadOnlyList<XaiverObservedEventDraft.MedicineNode> nodes,
        bool authorized, int phase, long? elapsed)
    {
        if(!authorized || elapsed is not long t) return 0;
        XaiverObservedEventDraft.MedicineWindow? window =
            phase==1 && t is >=25000 and <=45000 ? XaiverObservedEventDraft.MedicineWindow.P1Opening :
            phase==3 && t is >=300000 and <=350000 ? XaiverObservedEventDraft.MedicineWindow.P3First :
            phase==3 && t is >=425000 and <=505000 ? XaiverObservedEventDraft.MedicineWindow.P3Backup :
            phase==5 && t is >=820000 and <=895000 ? XaiverObservedEventDraft.MedicineWindow.P5 : null;
        return window.HasValue ? nodes.FirstOrDefault(x=>x.Window==window.Value).ItemId : 0;
    }

    // The V5 node owns its own temporary offensive hold only while its
    // explicit item and effective medicine/burst gate are enabled. Null is
    // the original V4/global path; preserve that existing behavior exactly.
    public static bool AllowsMedicineHold(uint? explicitRow, bool enabled) =>
        !explicitRow.HasValue || explicitRow.Value != 0 && enabled;

    // When a selected medicine is really ready, hold only the next ready
    // burst starter for these short, observed team alignment windows. No
    // GCD or mitigation is delayed; no time-only medicine dispatch.
    public static bool HoldMedicineStarter(bool authorized,int phase,long? elapsed,bool actualTeamBurst,bool used,bool itemReady)
        => authorized && !actualTeamBurst && !used && itemReady && elapsed is long t &&
           (phase==3 && (t is >=320_000 and <335_000 or >=450_000 and <470_000) ||
            phase==5 && t is >=840_000 and <860_000);

    public static bool MayPrepareMedicine(int slot, XaiverMedicineStart mode, bool alreadyUsed,
        bool nativeReady, bool validWeave, bool enabled)
        => slot is >= 1 and <= 3 && (mode==XaiverMedicineStart.Opening || mode==XaiverMedicineStart.SecondBurst&&slot>=2) &&
            !alreadyUsed && nativeReady && validWeave && enabled;
}
