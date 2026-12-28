using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverTankWindowPolicy;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTankWindowPolicyTests
{
    internal static void Run()
    {
        CheckTankDefense();
        var invuln = new (uint Job, uint Action, uint Level, uint ClassJobCategory)[] { (19, 30, 50, 20), (21, 43, 42, 44), (32, 3638, 50, 98), (37, 16152, 50, 149) };
        foreach (var (job, action, level, category) in invuln)
        {
            if (XaiverEmergencyInvulnerabilityPolicy.For(job)?.Row != action ||
                XaiverEmergencyInvulnerabilityPolicy.For(job)?.JobCategory != category ||
                !XaiverEmergencyInvulnerabilityPolicy.Enabled(job, new HashSet<uint>{job}) ||
                XaiverEmergencyInvulnerabilityPolicy.Enabled(job, null) ||
                XaiverEmergencyInvulnerabilityPolicy.Enabled(job, new HashSet<uint>{24}) ||
                !XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level, 1500, 10000, true, true) ||
                !XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level, 1, 10000, true, true) ||
                XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level, 1501, 10000, true, true) ||
                XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level, 0, 10000, true, true) ||
                XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level, 10, 0, true, true) ||
                XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level, 1500, 10000, false, true) ||
                XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level, 1500, 10000, true, false) ||
                XaiverEmergencyInvulnerabilityPolicy.ShouldTry(job, level - 1, 1500, 10000, true, true))
                throw new Exception("Independent tank emergency invulnerability threshold/level/opt-in/native readiness.");
        }
        if (XaiverEmergencyInvulnerabilityPolicy.For(24) is not null ||
            XaiverEmergencyInvulnerabilityPolicy.ShouldTry(24,100,1,10000,true,true))
            throw new Exception("Non-tanks must not submit emergency invulnerability.");
        Console.WriteLine("PASS: 4 independent tank emergency invulnerability options; 15% inclusive, level and native readiness.");
        XaiverPartyMitigationPolicyTests.Run();
        var copied = XaiverTankDefensePolicy.MigrateReprisalJobs([19u,24u,37u], [21u,42u]);
        if (!copied.SetEquals([19u,21u,37u]) ||
            XaiverTankDefensePolicy.MigrateReprisalJobs(null, null).Count != 0 ||
            !XaiverTankDefensePolicy.MayUseReprisal(true,true,true,false) ||
            XaiverTankDefensePolicy.MayUseReprisal(false,true,true,false) ||
            XaiverTankDefensePolicy.MayUseReprisal(true,false,true,false) ||
            XaiverTankDefensePolicy.MayUseReprisal(true,true,false,false) ||
            XaiverTankDefensePolicy.MayUseReprisal(true,true,true,true))
            throw new Exception("Independent Reprisal migration, explicit opt-in and exact native caster safety.");
        Console.WriteLine("PASS: independent Reprisal prior opt-in migration and confirmed-caster-only gate.");
        var migratedGroup = XaiverTankDefensePolicy.MigrateRaidwideJobs([19u, 24u, 37u], [21u, 25u]);
        if (!migratedGroup.SetEquals([19u,21u,37u]) ||
            XaiverTankDefensePolicy.MigrateRaidwideJobs(null, null).Count != 0 ||
            !XaiverTankDefensePolicy.Legal(true,true,false,false,true,false) ||
            XaiverTankDefensePolicy.Legal(false,true,false,false,true,false))
            throw new Exception("Separate tank raidwide opt-in preserves only previously opted-in supported tanks.");
        Console.WriteLine("PASS: separate tank group-mitigation migration retains supported prior opt-ins and existing native timeline gate.");
        if (XaiverBmrControlPolicy.RaidwideLead(null) != 5 ||
            XaiverBmrControlPolicy.SelfBusterLead(float.NaN) != 3.5f ||
            XaiverBmrControlPolicy.RaidwideLead(50) != 5 ||
            XaiverBmrControlPolicy.SelfBusterLead(-1) != .6f ||
            !XaiverBmrControlPolicy.InWindow(2.5f, 3) ||
            XaiverBmrControlPolicy.InWindow(3.1f, 3) ||
            XaiverBmrControlPolicy.InWindow(.59f, 5) ||
            XaiverBmrControlPolicy.InWindow(null, 5) ||
            XaiverBmrControlPolicy.InWindow(float.MaxValue, 5) ||
            XaiverBmrControlPolicy.CastLimit(0) != 0 ||
            XaiverBmrControlPolicy.CastLimit(float.MaxValue) != null ||
            XaiverBmrControlPolicy.HintCount(-1) != null)
            throw new Exception("BMR UI lead normalization, actual local window bounds and unknown telemetry.");
        Console.WriteLine("PASS: BMR lead controls preserve existing defaults and bound actual candidate; unknown hints remain unknown.");
        if (!SavePaladinFollowup(2, 8, 7, 2.5f) || SavePaladinFollowup(3, 8, 7, 2.5f) ||
            SavePaladinFollowup(0, 8, 7, 2.5f) || SavePaladinFollowup(2, 2, 7, 2.5f) ||
            SavePaladinFollowup(2, 8, 2.7f, 2.5f) || SavePaladinFollowup(2, 8, float.NaN, 2.5f))
            throw new Exception("PLD: save a real follow-up only if Goring and Fight or Flight both survive.");

        if (!TryWarriorPath(50, true, true, false) || TryWarriorPath(49, true, true, false) ||
            TryWarriorPath(100, false, true, false) || TryWarriorPath(100, true, false, false) ||
            TryWarriorPath(100, true, true, true))
            throw new Exception("WAR: Path is the alternate after Maim, not an unconditional replacement for Eye.");

        if (!MakeBloodRoom(62, 80, false, false, 2.5f, 2.5f) ||
            MakeBloodRoom(61, 80, false, false, 0, 2.5f) || MakeBloodRoom(100, 70, false, false, 0, 2.5f) ||
            MakeBloodRoom(100, 101, false, false, 0, 2.5f) || MakeBloodRoom(100, 80, true, false, 0, 2.5f) ||
            MakeBloodRoom(100, 80, false, true, 0, 2.5f) || MakeBloodRoom(100, 80, false, false, 2.6f, 2.5f) ||
            MakeBloodRoom(100, 80, false, false, float.PositiveInfinity, 2.5f))
            throw new Exception("DRK: only a confirmed imminent generator should override shadow banking.");

        foreach (var area in new[] { false, true })
        {
            var ready = new HashSet<XaiverTankIntent> { XaiverTankIntent.SingleCombo, XaiverTankIntent.AreaCombo };
            var state = new XaiverTankCombatState(XaiverTankJob.DarkKnight, true, true, area, true, false,
                false, 80, 100, 6000, 3000, false, false, false, false);
            if (XaiverDarkKnightPolicy.MaySpendBlood(80, false, false, 5, 0))
                throw new Exception("DRK: original banking scenario changed.");
            var spender = area ? XaiverTankIntent.Quietus : XaiverTankIntent.Bloodspiller;
            if (MakeBloodRoom(100, 80, false, false, 1, 2.5f)) ready.Add(spender);
            if (XaiverTankRotation.Evaluate(state, ready).Gcd != spender)
                throw new Exception("DRK: enabled spender did not reach rotation output.");
        }

        if (!ProtectReignBeforeFang(100, 0, 7.5f, 0, 3, 0, 2.5f) ||
            ProtectReignBeforeFang(99, 0, 7, 0, 3, 0, 2.5f) || ProtectReignBeforeFang(100, 1, 7, 0, 3, 0, 2.5f) ||
            ProtectReignBeforeFang(100, 0, 8, 0, 3, 0, 2.5f) || ProtectReignBeforeFang(100, 0, 2, 0, 3, 0, 2.5f) ||
            ProtectReignBeforeFang(100, 0, 7, 4, 3, 0, 2.5f) || ProtectReignBeforeFang(100, 0, 7, 0, 4, 0, 2.5f) ||
            ProtectReignBeforeFang(100, 0, 7, 0, 3, 5, 2.5f) || ProtectReignBeforeFang(100, 0, 7, 0, 3, 0, float.NaN))
            throw new Exception("GNB: no new chain at the cost of Reign; respect competing deadlines.");
        Console.WriteLine("PASS: PLD follow-up, WAR Maim fallback, DRK blood headroom, GNB Reign vs Fang.");
    }
    private static void CheckTankDefense()
    {
        var policy = XaiverTankDefenseKind.SelfBuster;
        if (!XaiverTankDefensePolicy.Legal(true,true,false,false,true,false) ||
            XaiverTankDefensePolicy.Legal(false,true,false,false,true,false) ||
            XaiverTankDefensePolicy.Legal(true,true,true,false,true,false) ||
            XaiverTankDefensePolicy.Legal(true,true,false,true,true,false) ||
            XaiverTankDefensePolicy.Legal(true,true,false,false,false,false) ||
            XaiverTankDefensePolicy.Legal(true,true,false,false,true,true))
            throw new Exception("Tank defense must only act in opted-in native weave outside timeline/training.");
        var urgent = new XaiverTankDefenseEvent(11,584,100,11500);
        var bmrUrgent = new XaiverTankDefenseEvent(0,0,100,10600,true);
        if (!XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent,100,10000,1.5f) ||
            !XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(bmrUrgent,100,10000,.6f) ||
            XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent,101,10000,1.5f) ||
            XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent with { Recipient = 0 },100,10000,1.5f) ||
            XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent with { Action = 0 },100,10000,1.5f) ||
            XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent with { CastEndsAt = 11501 },100,10000,1.501f) ||
            XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent with { CastEndsAt = 10599 },100,10000,.599f) ||
            XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent,100,10000,.8f) ||
            XaiverTankDefensePolicy.UrgentSelfBusterMayPreemptContinuation(urgent,100,10000,float.NaN))
            throw new Exception("Only the same verified imminent self tankbuster can preempt a committed GNB weave.");
        if (!XaiverTankDefensePolicy.SelfTankbuster(584, 100,100,19) ||
            XaiverTankDefensePolicy.SelfTankbuster(584, 100,101,19) ||
            XaiverTankDefensePolicy.SelfTankbuster(584, 100,100,24) ||
            XaiverTankDefensePolicy.SelfTankbuster(584, 0,0,19) ||
            XaiverTankDefensePolicy.SelfTankbuster(24522,100,100,19))
            throw new Exception("Known AID cannot infer a recipient; conflicts and non-tanks rejected.");
        if (!XaiverTankDefensePolicy.RaidwideCast(458,true,false,false,false,0,30) ||
            XaiverTankDefensePolicy.RaidwideCast(458,false,false,false,false,0,30) ||
            XaiverTankDefensePolicy.RaidwideCast(458,true,false,false,true,0,30) ||
            XaiverTankDefensePolicy.RaidwideCast(458,true,false,false,false,0,29) ||
            XaiverTankDefensePolicy.RaidwideCast(24522,true,false,false,false,0,100))
            throw new Exception("Area AID alone cannot authorize raidwide; require room-scale geometry.");
        if (!XaiverTankDefensePolicy.CastImminent(2,4) ||
            XaiverTankDefensePolicy.CastImminent(0,10) ||
            XaiverTankDefensePolicy.CastImminent(4,4) ||
            XaiverTankDefensePolicy.CastImminent(float.NaN,4) ||
            !XaiverTankDefensePolicy.TrashPressure(3,7000,10000) ||
            XaiverTankDefensePolicy.TrashPressure(2,6000,10000) ||
            XaiverTankDefensePolicy.TrashPressure(3,7001,10000))
            throw new Exception("Ordinary dungeon pressure and cast bounds.");
        foreach(var (job, shortRow, longRow, groupRow) in new (uint,uint,uint,uint)[]{
            (19,25746,36920,3540),(21,25751,36923,7388),
            (32,7393,36927,16471),(37,25758,36935,16160)})
        {
            var self = XaiverTankDefensePolicy.Actions(job,100,policy);
            var group = XaiverTankDefensePolicy.Actions(job,100,XaiverTankDefenseKind.Raidwide);
            if (self[0].Row != shortRow || self[job is 19 or 32 ? 3 : 2].Row != longRow ||
                self[0].ExplicitSelf != (job is 32 or 37) || group[0].Row != groupRow ||
                self.Concat(group).Any(a => a.Row is 30 or 43 or 3638 or 16152 or 7382 or 16464 or 25754))
                throw new Exception($"Incorrect tank defense route for {job}.");
        }
        if (XaiverTankDefensePolicy.Resources(XaiverTankDefensePolicy.Actions(19,100,policy)[0],100,10000,49) ||
            XaiverTankDefensePolicy.Resources(XaiverTankDefensePolicy.Actions(32,100,policy)[0],100,2999,0) ||
            !XaiverTankDefensePolicy.Resources(XaiverTankDefensePolicy.Actions(32,100,policy)[0],100,3000,0) ||
            XaiverTankDefensePolicy.Actions(19,50,policy)[0].Row != 3542 ||
            XaiverTankDefensePolicy.Actions(21,60,policy)[0].Row != 3551 ||
            XaiverTankDefensePolicy.Actions(37,70,policy)[0].Row != 16161 ||
            !XaiverTankDefensePolicy.Protected([1178u]) || !XaiverTankDefensePolicy.Protected([1836u]) ||
            !XaiverTankDefensePolicy.Protected([3255u]) || !XaiverTankDefensePolicy.GroupProtected([1826u]) ||
            XaiverTankDefensePolicy.GroupProtected([71u]))
            throw new Exception("Resources, synced mitigation and existing protected statuses.");
        var syncedDrk = XaiverTankDefensePolicy.Actions(32,70,XaiverTankDefenseKind.SelfBuster);
        if (!syncedDrk.Select(a => a.Row).SequenceEqual(new uint[] {7393,3634,7531,3636}) ||
            XaiverTankDefensePolicy.ExpectedActionCategory(32,3634) != 98 ||
            XaiverTankDefensePolicy.ExpectedActionCategory(19,3634) != 0 ||
            !XaiverTankDefensePolicy.Protected([746u]) ||
            XaiverTankDefensePolicy.Resources(syncedDrk[1],44,10000,0) ||
            !XaiverTankDefensePolicy.Resources(syncedDrk[1],45,0,0) ||
            XaiverTankDefensePolicy.Actions(32,44,XaiverTankDefenseKind.SelfBuster).Any(a => a.Row == 3634) ||
            XaiverTankDefensePolicy.Actions(32,70,XaiverTankDefenseKind.Raidwide).Any(a => a.Row == 3634))
            throw new Exception("Dark Mind is a verified personal fallback after TBN, not party mitigation.");
        var receipts = new XaiverTankDefenseReceipt();
        var cast = new XaiverTankDefenseEvent(11,584,100,15000);
        receipts.Accepted(cast);
        if (receipts.Allows(cast with { CastEndsAt = 15100 }) ||
            !receipts.Allows(cast with { CastEndsAt = 21000 }) ||
            !receipts.Allows(cast with { Recipient = 101 }))
            throw new Exception("One accepted mitigation per cast receipt.");
        var bmr = new XaiverTankDefenseEvent(0,0,0,0,true);
        receipts.Accepted(bmr);
        receipts.ObserveBossMod(3);
        if (receipts.Allows(bmr)) throw new Exception("Stuck BMR timer must not consume again.");
        receipts.ObserveBossMod(6);
        if (!receipts.Allows(bmr)) throw new Exception("New BMR window releases receipt.");
        var independent=new XaiverTankDefenseReceipt();
        var forecast=XaiverTankDefenseReceipt.RaidwideForecast(2,5000)!.Value;
        independent.Accepted(forecast);
        independent.ObserveBossMod(2,5100);
        var sameRaid=new XaiverTankDefenseEvent(11,458,0,7100);
        if(independent.Allows(forecast)||independent.Allows(sameRaid)||
            !independent.AllowsNativeRaidwide(sameRaid)||
            !independent.Allows(sameRaid with {CastEndsAt=15000}))
            throw new Exception("One matching BMR impact dedup; scope and independent native remain separate.");
        independent.Accepted(sameRaid with {CastEndsAt=15000});
        independent.ObserveBossMod(null,14000);
        independent.ObserveBossMod(1,14000);
        if(independent.Allows(XaiverTankDefenseReceipt.RaidwideForecast(1,14000)!.Value)||
            independent.Allows(XaiverTankDefenseReceipt.RaidwideForecast(1,20000)!.Value))
            throw new Exception("Late matching prediction latches against already accepted native cast.");

        CheckVerifiedDefenseCategories();
        CheckBmrBusterReceipt();
        Console.WriteLine("PASS: four tanks, known AID recipient and geometry fail-closed, ordinary-pull pressure, resources and opt-in weave protection.");
    }

    private static void CheckVerifiedDefenseCategories()
    {
        // The Action sheet verifies the base-class categories of synced
        // Sentinel/Vengeance, and the exact role category of Rampart/Reprisal.
        (uint Job, uint Row, uint Category)[] pinned =
        [
            (19, 17, 38), (19, 22, 20), (19, 3542, 20), (19, 25746, 20), (19, 36920, 20), (19, 3540, 20),
            (21, 40, 44), (21, 44, 44), (21, 3551, 22), (21, 25751, 22), (21, 36923, 22), (21, 7388, 22),
            (32, 7393, 98), (32, 3634, 98), (32, 3636, 98), (32, 36927, 98), (32, 16471, 98),
            (37, 16161, 149), (37, 25758, 149), (37, 16148, 149), (37, 36935, 149), (37, 16160, 149), (37, 16140, 149)
        ];
        foreach (var (job, row, category) in pinned)
        {
            if (XaiverTankDefensePolicy.ExpectedActionCategory(job, row) != category ||
                XaiverTankDefensePolicy.ExpectedActionCategory(job == 19 ? 21u : 19u, row) != 0)
                throw new Exception($"Synced native tank mitigation category mismatch {job}/{row}.");
        }
        // UCoB synchronizes to level 70: these exact long mitigation rows
        // must pass the runtime category gate rather than be silently rejected.
        var pldDefenses = XaiverTankDefensePolicy.Actions(19, 70, XaiverTankDefenseKind.SelfBuster);
        var pldSync = pldDefenses[^1];
        if (!pldDefenses.Any(a => a is { Row: 22, Parent: 22, Level: 52, Name: "Bulwark" }) ||
            XaiverTankDefensePolicy.Actions(19, 51, XaiverTankDefenseKind.SelfBuster).Any(a => a.Row == 22) ||
            XaiverTankDefensePolicy.Actions(21, 70, XaiverTankDefenseKind.SelfBuster).Any(a => a.Row == 22) ||
            !XaiverTankDefensePolicy.Protected([77u]))
            throw new Exception("Synced Paladin Bulwark must be considered and not duplicated.");
        // Explicit mitigation-only idle GCD: no offensive target, or a still-confirmed immune anchor.
        // When the anchor becomes damageable or its immunity is uncertain, normal weave-only rules return.
        foreach (var (weave, gcd, mitigationOnly, hasAnchor, immune, expected) in new[]
        {
            (false,true,true,false,false,true), (false,true,true,true,true,true),
            (false,true,true,true,false,false), (false,true,false,true,true,false),
            (false,true,false,false,false,false), (false,false,true,true,true,false),
            (false,false,true,false,false,false), (true,false,false,true,false,true),
            (true,false,true,true,true,true), (true,false,true,false,false,true)
        })
            if (XaiverTankDefensePolicy.DefenseWindow(weave,gcd,mitigationOnly,hasAnchor,immune) != expected)
                throw new Exception("Idle mitigation-only GCD: confirmed immune anchor or no target; otherwise safe weave only.");
        var warActions = XaiverTankDefensePolicy.Actions(21, 70, XaiverTankDefenseKind.SelfBuster);
        var warSync = warActions[2];
        if (!warActions.Select(a => a.Row).SequenceEqual(new uint[] { 3551, 7531, 44, 40 }) ||
            warActions[3].Level != 30 || XaiverTankDefensePolicy.ExpectedActionCategory(21, 40) != 44 ||
            !XaiverTankDefensePolicy.Protected([87u]) ||
            XaiverTankDefensePolicy.Resources(warActions[3],29,10000,0))
            throw new Exception("Synced WAR Thrill is a last-resort eHP skill, not an early priority.");
        if (pldSync.Row != 17 || pldSync.Parent != 17 || pldSync.Level != 38 ||
            XaiverTankDefensePolicy.ExpectedActionCategory(19, pldSync.Row) != 38 ||
            warSync.Row != 44 || warSync.Parent != 44 || warSync.Level != 38 ||
            XaiverTankDefensePolicy.ExpectedActionCategory(21, warSync.Row) != 44)
            throw new Exception("Level-70 UCoB Paladin/Warrior long mitigation must retain exact synchronized native categories.");
        // Camouflage is a level-six personal mitigation, not a raidwide.
        foreach (var kind in new[] { XaiverTankDefenseKind.SelfBuster, XaiverTankDefenseKind.Trash })
        {
            var candidates = XaiverTankDefensePolicy.Actions(37, 70, kind);
            var camouflage = candidates[^1];
            if (candidates.Length != 4 || camouflage.Row != 16140 || camouflage.Parent != 16140 ||
                camouflage.Level != 6 || camouflage.Name != "Camouflage" ||
                XaiverTankDefensePolicy.Resources(camouflage, 5, 0, 0) ||
                !XaiverTankDefensePolicy.Resources(camouflage, 6, 0, 0) ||
                !XaiverTankDefensePolicy.Protected([1832u]) ||
                XaiverTankDefensePolicy.Actions(37, 70, XaiverTankDefenseKind.Raidwide).Any(a => a.Row == 16140))
                throw new Exception("Gunbreaker's Camouflage must be a native-verified personal fallback at its exact unlock, never a raidwide.");
        }
        foreach (var job in new uint[] { 19, 21, 32, 37 })
        {
            if (XaiverTankDefensePolicy.ExpectedActionCategory(job, 7531) != 113 ||
                XaiverTankDefensePolicy.ExpectedActionCategory(job, 7535) != 113 ||
                XaiverTankDefensePolicy.ExpectedActionCategory(job, 30) != 0)
                throw new Exception($"Defense whitelist role rows incorrect for {job}.");
        }
        if (XaiverTankDefensePolicy.ExpectedActionCategory(24, 7531) != 0)
            throw new Exception("Non-tank cannot acquire a tank role row through the category gate.");
        Console.WriteLine("PASS: exact action-sheet categories (including synced Sentinel/Vengeance), role rows and wrong-job exclusions.");
    }

    private static void CheckBmrBusterReceipt()
    {
        var receipt = new XaiverTankDefenseReceipt();
        var raw = new XaiverTankDefenseEvent(11, 584, 100, 15000);
        var forecast = new XaiverTankDefenseEvent(0, 0, 100, 15400, true);
        var raid = new XaiverTankDefenseEvent(0, 0, 0, 0, true);
        receipt.ObserveBossModBuster(forecast);
        if (!receipt.Allows(raw) || !receipt.Allows(forecast))
            throw new Exception("New matching raw/BMR pair must permit one accepted submission.");
        receipt.Accepted(raw);
        if (receipt.Allows(forecast) || !receipt.Allows(raid) ||
            receipt.Allows(raw with { CastEndsAt = 15100 }))
            throw new Exception("Raw-first receipt must consume overlapping BMR buster, not raidwide.");
        receipt.ObserveBossModBuster(null);
        if (receipt.Allows(forecast))
            throw new Exception("A transient disappearance must not erase the timed accepted receipt.");
        var later = forecast with { CastEndsAt = 22000 };
        receipt.ObserveBossModBuster(later);
        if (!receipt.Allows(later)) throw new Exception("Later independently observed buster must permit mitigation.");
        receipt.Accepted(later);
        if (receipt.Allows(raw with { CastEndsAt = 22100 }) ||
            !receipt.Allows(raw with { Recipient = 101, CastEndsAt = 22100 }))
            throw new Exception("BMR-first receipt must suppress matching native self cast, not a different recipient.");
        receipt.ObserveBossModBuster(later with { CastEndsAt = 24000 });
        if (receipt.Allows(later with { CastEndsAt = 24000 }))
            throw new Exception("A stuck BMR countdown must never consume consecutive skills.");
        if (!receipt.Allows(raw with { CastEndsAt = 24000 }))
            throw new Exception("A stuck or obsolete BMR forecast cannot suppress a distinct, confirmed native cast.");
        receipt.Accepted(raid);
        receipt.ObserveBossModBuster(null);
        if (receipt.Allows(raid) || !receipt.Allows(later with { CastEndsAt = 30000 }))
            throw new Exception("BMR raidwide receipt and self-buster reset are independent.");
        receipt.Reset();
        receipt.Accepted(raw);
        receipt.ObserveBossModBuster(forecast);
        if (receipt.Allows(forecast)) throw new Exception("BMR appearing after accepted raw cast must not consume again.");
        Console.WriteLine("PASS: native-first and BMR-first self-buster receipts merge, survive transient gaps, and remain separate from raidwide.");
    }
}
