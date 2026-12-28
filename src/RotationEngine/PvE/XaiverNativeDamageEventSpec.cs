namespace XaiverRotation.Engine;

/// <summary>Individually source-reviewed ordinary native cast facts. Neither this
/// registry nor matching data rows are permission to submit skills. Existing
/// consumer-specific recipient, party, range, timing, queue and scope gates apply.</summary>
public readonly record struct XaiverNativeDamageEventSpec(uint Territory,uint BossOid,uint Aid,
    XaiverNativeDamageKind Kind,int Cast100ms,int CastType,int Range,int Radius,uint AttackType,
    uint ActionCategory,bool CanTargetSelf,bool CanTargetHostile,int PartySize)
{
    public const uint StigmaTerritory=986;
    public const uint StigmaArchLambda=0x3416;
    public const string AeRevision="20c775dd73c4c98fb07f0ee67e647e7a7597aa19";
    public const string PrRevision="a2caabed7895d911fe73189cfd238f0fac430faf";
    public const string ActionSheetVersion="a6763f1ad063eb10";
    // AE D08stigmaEncounterScript / PR D082ArchLambda / XIVAPI Action 25524,25525.
    private static readonly XaiverNativeDamageEventSpec[] Entries =
    [
        new(StigmaTerritory,StigmaArchLambda,25525,XaiverNativeDamageKind.Tankbuster,50,1,6,0,3,4,false,true,4),
        new(StigmaTerritory,StigmaArchLambda,25524,XaiverNativeDamageKind.Raidwide,50,2,0,40,5,4,true,false,4),
        // Initial reviewed slice. Only separately verified non-delayable rows below are enabled.
        // Vanaspati: AE D031Snatcher L20,55-56; PR D031Snatcher L5,13,16,29,31.
        new(970,0x33E8,25141,XaiverNativeDamageKind.Tankbuster,50,1,6,0,1,3,false,true,4),
        new(970,0x33E8,25144,XaiverNativeDamageKind.Raidwide,50,2,100,40,5,3,true,false,4),
        // Ktisis: AE D041Lyssa L21,245-246; PR D041Lyssa L5,14,23,102-103.
        new(974,0x3323,25182,XaiverNativeDamageKind.Tankbuster,50,1,3,0,3,3,false,true,4),
        new(974,0x3323,25181,XaiverNativeDamageKind.Raidwide,50,2,100,50,3,3,true,false,4),
        // Aitiascope: AE D053Amon L22,430-431; PR D053Amon L5,17-18,62-63.
        new(978,0x346E,25700,XaiverNativeDamageKind.Tankbuster,50,1,100,0,5,2,false,true,4),
        new(978,0x346E,25701,XaiverNativeDamageKind.Raidwide,50,2,0,40,5,2,true,false,4),
        // Dead Ends: AE D063Rala L22,479; PR D063Rala L5,28,82.
        new(973,0x34C7,25950,XaiverNativeDamageKind.Raidwide,50,2,0,40,5,3,true,false,4),
        // Second slice: source-pinned AE/PR and exact XIVAPI rows. All cast-based.
        // AE D032Wrecker L21,92-93; PR D032Wrecker L5,18,21,111,113.
        new(970,0x33E9,25154,XaiverNativeDamageKind.Tankbuster,50,1,6,0,1,3,false,true,4),
        new(970,0x33E9,25153,XaiverNativeDamageKind.Raidwide,50,2,100,100,3,3,true,false,4),
        // AE D033Svarbhanu L22,391-392; PR D033Svarbhanu L5,25-26,250-251.
        new(970,0x33EB,25171,XaiverNativeDamageKind.Tankbuster,50,1,6,0,3,3,false,true,4),
        new(970,0x33EB,25170,XaiverNativeDamageKind.Raidwide,50,2,100,40,5,3,true,false,4),
        // AE D042LadonLord L22,483-484; PR D042LadonLord L5,17,27,118-119.
        new(974,0x3425,25743,XaiverNativeDamageKind.Tankbuster,50,1,6,0,1,3,false,true,4),
        new(974,0x3425,25741,XaiverNativeDamageKind.Raidwide,60,2,0,40,5,2,true,false,4),
        // AE D052Rhitahtyn L21,178; PR D052Rhitahtyn L5,25,211.
        new(978,0x346B,25685,XaiverNativeDamageKind.Raidwide,50,2,0,60,5,2,true,false,4),
        // AE D061CausticGrebuloff L20,50; PR D061CausticGrebuloff L5,21,195.
        new(973,0x34C4,25916,XaiverNativeDamageKind.Raidwide,50,2,0,40,5,3,true,false,4),
        // Delayable 25686/25920/25949 explicitly not registered.
    ];
    public static bool IsNewOrdinaryAid(uint aid)=>Entries.Any(e=>e.Territory!=StigmaTerritory&&e.Aid==aid);
    public static bool IsExactRange100Raidwide(uint aid)=>Entries.Any(e=>e.Aid==aid&&e.Kind==XaiverNativeDamageKind.Raidwide&&e.Range==100);
    public uint ContentFinder=>Territory switch { 970=>789,974=>787,978=>786,973=>792,_=>0 };

    public static XaiverNativeDamageEventSpec? Find(uint territory,uint aid)
    {
        foreach(var spec in Entries)if(spec.Territory==territory&&spec.Aid==aid)return spec;
        return null;
    }
    public static bool HasOrdinarySpec(uint territory)=>Entries.Any(s=>s.Territory==territory);
    // Multiple known bosses in a duty do not identify the active one.
    // Each observed cast must match its own OID/AID, and simultaneous
    // registered casts must fail the common ambiguity gate.
    public static uint? UniqueBossFor(uint territory)
    {
        var values=Entries.Where(s=>s.Territory==territory).Select(s=>s.BossOid).Distinct().Take(2).ToArray();
        return values.Length==1?values[0]:null;
    }
    public static bool HasMultipleBosses(uint territory)=>Entries.Where(s=>s.Territory==territory).Select(s=>s.BossOid).Distinct().Take(2).Count()>1;
    public static int? ExactPartySizeFor(uint territory)
    {
        var values=Entries.Where(s=>s.Territory==territory).Select(s=>s.PartySize).Distinct().Take(2).ToArray();
        return values.Length==1?values[0]:null;
    }
    public bool Matches(uint territory,uint boss,uint aid,float total,uint row,bool pvp,bool player,bool ground,
        uint category,int cast100ms,int castType,int range,int radius,uint attack,bool self,bool hostile)=>
        Territory==territory && BossOid==boss && Aid==aid && Aid==row && !pvp && !player && !ground &&
        float.IsFinite(total) && Math.Abs(total-Cast100ms/10f)<=.15f &&
        ActionCategory==category && Cast100ms==cast100ms && CastType==castType && Range==range &&
        Radius==radius && AttackType==attack && CanTargetSelf==self && CanTargetHostile==hostile;
    public bool MatchesRecipient(ulong actual,ulong caster,ulong expected)=>
        Kind==XaiverNativeDamageKind.Tankbuster ? actual==expected :
        actual==0||actual==0xE0000000||actual==caster;
}
public enum XaiverNativeDamageKind { Tankbuster,Raidwide }
