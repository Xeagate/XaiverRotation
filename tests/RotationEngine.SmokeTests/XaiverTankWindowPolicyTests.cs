using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverTankWindowPolicy;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTankWindowPolicyTests
{
    internal static void Run()
    {
        CheckTankDefense();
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
            if (self[0].Row != shortRow || self[^1].Row != longRow ||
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
        Console.WriteLine("PASS: four tanks, known AID recipient and geometry fail-closed, ordinary-pull pressure, resources and opt-in weave protection.");
    }
}
