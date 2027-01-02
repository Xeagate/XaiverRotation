namespace XaiverRotation.Engine;

// Fixed minute-window initiators/partners only; normal rotation, healing, charged
// resources, and already-committed morphs must not become burst-control actions.
public static class XaiverSixtySecondBurst
{
    public readonly record struct Member(uint Row, uint Minimum, uint DisplayThrough = 100);
    private static readonly IReadOnlyDictionary<uint, Member[]> Members = new Dictionary<uint, Member[]>
    {
        [19] = [new(20,2),new(7383,68,95),new(36921,96)],
        [21] = [new(38,6,69),new(7389,70)],
        [32] = [new(3625,35,67),new(7390,68),new(3641,56),new(3643,60)],
        [37] = [new(16138,2),new(16159,62),new(16164,76),new(25760,90)],
        [20] = [new(7395,68)],
        [22] = [new(85,30),new(3555,60)],
        [30] = [new(2258,18,91),new(36958,92),new(2264,50),new(2246,40,55),new(3566,56)],
        [34] = [new(7496,94),new(16481,94)], // Enhanced Hissatsu; 120 prior to 94.
        [39] = [new(24393,76)], // Gluttony only; not Enshroud or Sacrificium.
        [38] = [new(16013,72)],
        [27] = [new(25800,6,57),new(3581,58,69),new(7427,70),new(25831,80),new(36992,100),
            new(16508,10),new(16510,52)],
    };

    public static bool Supports(uint job) => Members.ContainsKey(job);
    public static bool SavedEnabled(uint job,IReadOnlyDictionary<uint,bool>? saved) =>
        Supports(job) && (saved is null || !saved.TryGetValue(job,out var enabled) || enabled);
    public static bool UsesLegacyMeleeFlag(uint job) => job is 20 or 22 or 30;
    // A lower learned root remains valid for native quest fallbacks; the UI shows
    // only the active rank (Demi phase alternatives remain native-adjusted).
    public static bool Contains(uint job,uint level,uint row) =>
        Members.TryGetValue(job,out var members) && members.Any(m=>m.Row==row && level>=m.Minimum);
    public static uint[] DisplayRows(uint job,uint level) =>
        Members.TryGetValue(job,out var members) ? members.Where(m=>level>=m.Minimum && level<=m.DisplayThrough)
            .Select(m=>m.Row).ToArray() : [];
    public static bool Holds(uint job,bool enabled,uint row,uint adjusted=0,uint level=100) =>
        !enabled && Contains(job,level,adjusted==0?row:adjusted);
    public static bool RegistrySkillFamily(uint job,IReadOnlyList<uint> rows) =>
        rows.Count>0 && rows.All(row=>Contains(job,100,row));
    public static bool GroupedSkillControl(uint job,uint level,IReadOnlyList<uint> rows) =>
        RegistrySkillFamily(job,rows) && rows.Any(row=>Contains(job,level,row));
    public static bool LinkedSkillPreference(uint job,uint level,IReadOnlyList<uint> rows,Func<uint,bool> allowed) =>
        GroupedSkillControl(job,level,rows) && rows.Where(row=>Contains(job,level,row)).All(allowed);
    public static bool LinkedEffective(bool master,bool individual) => master && individual;
    // Standalone consent is explicit and job-scoped. Missing old-profile data
    // never implies permission while the group is off. Native replacements share
    // a family; separate actions (e.g. Senei/Guren) only share a quick UI toggle.
    public static uint[] Family(uint job,uint row) => (job,row) switch
    {
        (19,7383 or 36921)=>[7383,36921], (21,38 or 7389)=>[38,7389],
        (32,3625 or 7390)=>[3625,7390], (30,2258 or 36958)=>[2258,36958],
        (30,2246 or 3566)=>[2246,3566],
        (27,25800 or 3581 or 7427 or 25831 or 36992)=>[25800,3581,7427,25831,36992],
        _=>Contains(job,100,row)?[row]:[],
    };
    public static uint[] LegacyRows(uint job,string flag) => Members.TryGetValue(job,out var members)
        ? members.Where(m=>LegacyOptionFor(job,m.Row)==flag).Select(m=>m.Row).ToArray() : [];
    public static bool StandaloneAllowed(IReadOnlyDictionary<uint,HashSet<uint>>? selections,uint job,uint level,uint row) =>
        Contains(job,level,row)&&selections?.TryGetValue(job,out var rows)==true&&rows is not null&&rows.Contains(row);
    public static bool MemberGate(uint job,uint level,uint row,bool master,bool timelineMasterControlled,
        IReadOnlyDictionary<uint,HashSet<uint>>? selections) =>
        !Contains(job,level,row)||master||!timelineMasterControlled&&StandaloneAllowed(selections,job,level,row);
    public static bool SetStandalone(Dictionary<uint,HashSet<uint>> selections,uint job,IEnumerable<uint> members,bool allowed)
    {
        var rows=members.SelectMany(row=>Family(job,row)).Distinct().ToArray();
        if(rows.Length==0)return false;
        if(!selections.TryGetValue(job,out var saved)||saved is null)
        {
            if(!allowed)return false;
            selections[job]=saved=new();
        }
        var changed=false;
        foreach(var row in rows)changed|=allowed?saved.Add(row):saved.Remove(row);
        if(saved.Count==0)selections.Remove(job);
        return changed;
    }
    public static bool ClearStandalone(Dictionary<uint,HashSet<uint>>? selections,uint job) =>
        selections?.Remove(job)==true;

    public static bool LegacyPreference(string flag,bool flagSet) => flag=="Gluttony" ? flagSet : !flagSet;
    public static string? LegacyOptionFor(uint job,uint row) => (job,row) switch
    {
        (38,16013)=>"NoFlourish",
        (27,25800 or 3581 or 7427 or 25831 or 36992)=>"NoDemi",
        (27,16508 or 16510)=>"NoAetherflow",
        (39,24393)=>"Gluttony",
        _=>null
    };
    // A group toggle never modifies or replaces an individual preference.
    // Only the renderer reads this presentation state; final send checks both.
    public static bool IndividualPreference(uint job,uint row,Func<uint,bool> skillAllowed,
        Func<string,bool> optionAllowed) =>
        skillAllowed(row) && (LegacyOptionFor(job,row) is not { } flag || optionAllowed(flag));
    public static bool GroupedLegacyOption(uint job,uint level,string flag) =>
        DisplayRows(job,level).Any(row=>LegacyOptionFor(job,row)==flag);
}
