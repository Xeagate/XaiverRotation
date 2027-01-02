namespace XaiverRotation.Engine;

public enum XaiverPartyMitigationTarget { Hostile, Self, GroundAtSelf, OwnPet }

public readonly record struct XaiverPartyMitigationAction(uint Row, uint Parent, uint Level, uint JobCategory,
    string Name, XaiverPartyMitigationTarget Target, int Radius, uint[] EquivalentStatuses,
    bool Role = false, bool Resource = false, float Latest = 5f);

/// <summary>Independent non-tank opt-in; only exact, unlocked PvE abilities, under the adapter's legal weave.</summary>
public static class XaiverPartyMitigationPolicy
{
    private static readonly uint[] PhysicalRanged = [1934u, 1951u, 1826u];
    private static readonly XaiverPartyMitigationAction Feint =
        new(7549,7549,22,114,"Feint",XaiverPartyMitigationTarget.Hostile,10,[1195],Role:true);
    private static readonly XaiverPartyMitigationAction Addle =
        new(7560,7560,8,116,"Addle",XaiverPartyMitigationTarget.Hostile,25,[1203],Role:true);

    public static bool Supported(uint job) => job is 20 or 22 or 30 or 34 or 39 or 41
        or 23 or 31 or 38 or 25 or 27 or 35 or 42 or 24 or 28 or 33 or 40;
    public static bool Enabled(uint job, IReadOnlySet<uint>? jobs) => Supported(job) && jobs?.Contains(job) == true;
    // Only the two user-requested multi-action jobs split their existing
    // opt-in. No saved entry preserves the legacy group's exact eligibility.
    public static bool SplitSupported(uint job) => job is 31 or 35;
    public static bool ActionEnabled(uint job,uint action,IReadOnlySet<uint>? jobs,
        IReadOnlyDictionary<uint,HashSet<uint>>? split)
    {
        if(!Enabled(job,jobs)||!Actions(job).Any(a=>a.Row==action))return false;
        return !SplitSupported(job)||split is null||!split.TryGetValue(job,out var selected)
            ||selected?.Contains(action)==true;
    }

    public static bool SetAction(uint job,uint action,bool enabled,HashSet<uint> jobs,
        Dictionary<uint,HashSet<uint>> split)
    {
        var allowed=Actions(job).Select(a=>a.Row).ToHashSet();
        if(!SplitSupported(job)||!allowed.Contains(action))return false;
        if(!split.TryGetValue(job,out var selected))
            split[job]=selected=Enabled(job,jobs)?allowed.ToHashSet():new();
        else if(selected is null)split[job]=selected=new();
        // A closed legacy group must not reactivate a stale stored member.
        if(!Enabled(job,jobs))selected.Clear();
        selected.IntersectWith(allowed);
        if(enabled)selected.Add(action);else selected.Remove(action);
        if(selected.Count>0)jobs.Add(job);else jobs.Remove(job);
        return true;
    }

    public static bool Legal(uint job, IReadOnlySet<uint>? jobs, bool combat, bool training, bool timeline,
        bool weave, bool channel) => Enabled(job, jobs) && combat && !training && !timeline && weave && !channel;

    // IDs, class categories, levels and shape pinned from XIVAPI Action and Status sheets
    // 5d45773d35a859bf2ea25c20616554cb508bc5ae. Durations/coverage cross-checked in BMR.
    // Lower sync returns an empty list where that job has no legally learned mitigation.
    public static XaiverPartyMitigationAction[] Actions(uint job) => job switch
    {
        20 or 22 or 30 or 34 or 39 or 41 => [Feint],
        23 => [new(7405,7405,62,24,"Troubadour",XaiverPartyMitigationTarget.Self,30,PhysicalRanged)],
        31 => [
            new(16889,16889,56,96,"Tactician",XaiverPartyMitigationTarget.Self,30,PhysicalRanged),
            new(2887,2887,62,96,"Dismantle",XaiverPartyMitigationTarget.Hostile,25,[860])],
        38 => [new(16012,16012,56,150,"Shield Samba",XaiverPartyMitigationTarget.Self,30,PhysicalRanged)],
        25 or 27 => [Addle],
        35 => [Addle, new(25857,25857,86,112,"Magick Barrier",XaiverPartyMitigationTarget.Self,30,[2707])],
        // Grassa is a verified native morph, never starts the preceding Coat by itself.
        42 => [Addle, new(34686,34685,88,197,"Tempera Grassa",XaiverPartyMitigationTarget.Self,30,[3687])],
        24 => [new(16536,16536,80,25,"Temperance",XaiverPartyMitigationTarget.Self,30,[1872,1873])],
        28 => [
            new(188,188,50,29,"Sacred Soil",XaiverPartyMitigationTarget.GroundAtSelf,12,[298,299],Resource:true),
            new(25868,25868,90,29,"Expedient",XaiverPartyMitigationTarget.Self,30,[2711]),
            new(16538,16538,40,29,"Fey Illumination",XaiverPartyMitigationTarget.OwnPet,15,[317,1875])],
        33 => [
            new(37031,16559,100,99,"Sun Sign",XaiverPartyMitigationTarget.Self,30,[3896]),
            // Collective's tap effect is 5 seconds. Leave margin and release only our own accepted channel.
            new(3613,3613,58,99,"Collective Unconscious",XaiverPartyMitigationTarget.Self,30,[849],Latest:3.5f)],
        40 => [
            new(24298,24298,50,181,"Kerachole",XaiverPartyMitigationTarget.Self,30,[2618],Resource:true),
            new(24310,24310,76,181,"Holos",XaiverPartyMitigationTarget.Self,30,[3003])],
        _ => [],
    };

    public static bool WithinLead(float? seconds, float lead, float latest) =>
        seconds is float value && float.IsFinite(value) && value is >= .6f and <= 5f &&
        value <= lead && value <= latest;

    public static bool VerifiedGround(float feetY,float hitY,float normalY) =>
        float.IsFinite(feetY) && float.IsFinite(hitY) && float.IsFinite(normalY) &&
        MathF.Abs(feetY-hitY) <= .20f && normalY >= .7f;

    public static bool Covered(XaiverPartyMitigationAction action, IEnumerable<(uint Status, float Remaining)> statuses,
        float seconds) => statuses.Any(s => action.EquivalentStatuses.Contains(s.Status) &&
            (!float.IsFinite(s.Remaining) || s.Remaining > seconds));
    public static bool ExactRow(XaiverPartyMitigationAction action, uint job, uint level, uint row,
        uint category, uint rowJob, uint nativeLevel, bool role, bool pvp, bool playerAction,
        uint actionCategory, bool targetArea, bool hostile, bool self, int castTime) =>
        Supported(job) && Actions(job).Any(a => a.Row == action.Row) && row == action.Row &&
        category == action.JobCategory && (action.Role || rowJob == job) &&
        role == action.Role && !pvp && playerAction && actionCategory == 4 && castTime == 0 &&
        level >= action.Level && nativeLevel == action.Level && targetArea == (action.Target == XaiverPartyMitigationTarget.GroundAtSelf) &&
        hostile == (action.Target == XaiverPartyMitigationTarget.Hostile) &&
        (action.Target is XaiverPartyMitigationTarget.Hostile or XaiverPartyMitigationTarget.GroundAtSelf || self);
}

// Cross-source receipt: a single cast and BMR hint for the same damage window cannot spend two
// different mitigations; a stuck prediction stays consumed until it stops being an active hint.
public readonly record struct XaiverPartyMitigationEvent(ulong Caster, uint Action, long Impact, bool BmrOnly);
public sealed class XaiverPartyMitigationReceipt
{
    private readonly Queue<XaiverPartyMitigationEvent> accepted = new();
    private readonly HashSet<XaiverPartyMitigationEvent> typedReceipts = new();
    private bool bmrPending;
    public void Reset() { accepted.Clear(); typedReceipts.Clear(); bmrPending = false; }
    public void ObserveBmr(float? remaining, long now = -1)
    {
        if (remaining is null || !float.IsFinite(remaining.Value) || remaining.Value is < .0f or > 5)
        {
            bmrPending = false;
            return;
        }
        if (now >= 0 && remaining is >= .6f and <= 5)
        {
            var impact = now + (long)(remaining.Value*1000);
            if (accepted.Any(x => !typedReceipts.Contains(x) && Math.Abs(x.Impact-impact) <= 1500)) bmrPending = true;
        }
    }

    public bool Allows(XaiverPartyMitigationEvent e) => (!e.BmrOnly || !bmrPending) &&
        !accepted.Any(x => (x.BmrOnly || e.BmrOnly || (x.Caster == e.Caster && x.Action == e.Action)) &&
            Math.Abs(x.Impact - e.Impact) <= 1500);
    // The scoped native event already has an immutable lease. Never let a
    // nearby BMR-only ETA impersonate its actor/cast or consume its receipt.
    public bool AllowsNative(XaiverPartyMitigationEvent e) => !e.BmrOnly && e.Caster != 0 && e.Action != 0 &&
        !accepted.Any(x => !x.BmrOnly && x.Caster == e.Caster && x.Action == e.Action &&
            Math.Abs(x.Impact - e.Impact) <= 1500);
    public void Accepted(XaiverPartyMitigationEvent e, bool sameBmr, bool typed = false)
    {
        if (e.BmrOnly || sameBmr) bmrPending = true;
        if (accepted.Count >= 8) typedReceipts.Remove(accepted.Dequeue());
        accepted.Enqueue(e);
        if (typed) typedReceipts.Add(e);
    }
}
