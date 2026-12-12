using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverDmuEvidenceKind;
using static XaiverRotation.Engine.XaiverDmuEvidenceOrigin;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDmuBurstEvidenceJournalTests
{
    private static void Check(bool actual, string reason)
    {
        if (!actual) throw new Exception(reason);
    }

    internal static void Run()
    {
        const ulong player = 11, boss = 20;
        var replay = new XaiverDmuBurstEvidenceJournal(player, boss, verifiedMedicatedStatus: 9);
        XaiverDmuBurstEvidence Event(XaiverDmuEvidenceOrigin origin, XaiverDmuEvidenceKind kind,
            long seq, long ms, ulong source = player, ulong target = boss, uint oid = 0, uint status = 0) =>
            new(origin, kind, seq, ms, 1363, source, target, oid, status);

        Check(replay.TryRecord(Event(NativeSubmissionTrace, MedicineAccepted, 1, 381, target: player)),
            "Native acceptances are allowed as a separate observation.");
        Check(!replay.Snapshot().Any(e => e.Kind == MedicatedApplied),
            "Accepted potion must not create an inferred aura application.");
        Check(!replay.TryRecord(Event(FFLogs, P5Targetable, 1, 100, oid: 0x4C37)),
            "Report event/proxy hit does not prove targetability.");
        Check(!replay.TryRecord(Event(ObjectTable, P5Targetable, 1, 100, oid: 0x482B)) &&
            !replay.TryRecord(Event(ObjectTable, P5Targetable, 1, 100, oid: 0x4C37) with { Territory = 1 }) &&
            !replay.TryRecord(Event(ObjectTable, P5Targetable, 1, 100, target: 99, oid: 0x4C37)),
            "Wrong territory, predecessor OID, and wrong actor instance cannot start phase evidence.");
        Check(replay.TryRecord(Event(ObjectTable, P5Untargetable, 1, 100, oid: 0x4C37)) &&
            replay.FirstObservedP5TargetableMs is null &&
            replay.TryRecord(Event(ObjectTable, P5Targetable, 2, 110, oid: 0x4C37)) &&
            replay.TryRecord(Event(ObjectTable, P5Targetable, 3, 130, oid: 0x4C37)) &&
            replay.FirstObservedP5TargetableMs == 110, "Only the first positive object observation anchors P5.");

        // Synthetic aura fixture: status rows must be normalized by an audited adapter.
        Check(!replay.TryRecord(Event(FFLogs, MedicatedApplied, 1, 610, source: 12, target: player, status: 9)) &&
            !replay.TryRecord(Event(FFLogs, MedicatedApplied, 1, 610, status: 9)) &&
            !replay.TryRecord(Event(FFLogs, MedicatedApplied, 1, 610, target: player)) &&
            !replay.TryRecord(Event(FFLogs, MedicatedApplied, 1, 610, target: player, status: 10)) &&
            replay.TryRecord(Event(FFLogs, MedicatedApplied, 1, 610, target: player, status: 9)) &&
            replay.Snapshot().Any(e => e.Kind == MedicatedApplied),
            "Only a verified self aura applies; retains its own start and removal without binding a request.");
        // Relative only: Wildfire applied at +21.700 and removed at +31.671.
        Check(replay.TryRecord(Event(FFLogs, WildfireApplied, 2, 21_700, status: 861)) &&
            replay.TryRecord(Event(FFLogs, MedicatedRemoved, 3, 30_610, target: player, status: 9)) &&
            !replay.TryRecord(Event(FFLogs, WildfireRemoved, 3, 31_671, status: 861)) &&
            !replay.TryRecord(Event(FFLogs, WildfireRemoved, 4, 31_671, status: 1)) &&
            replay.TryRecord(Event(FFLogs, WildfireRemoved, 4, 31_671, status: 861)) &&
            !replay.Snapshot().Any(e => e.Kind == WildfireDamage), "Removal is not detonation, and duplicate/wrong statuses are rejected.");
        Check(!replay.TryRecord(Event(NativeStatus, WildfireDamage, 1, 31_671)) &&
            replay.TryRecord(Event(FFLogs, WildfireDamage, 5, 31_672)),
            "Only separately verified report damage proves detonation in this adapter model.");

        var live = new XaiverDmuBurstEvidenceJournal(player, 0);
        Check(live.TryRecord(Event(NativeSubmissionTrace, MedicineAccepted, 1, 50)) &&
            live.BindVerifiedP5Boss(boss) && !live.BindVerifiedP5Boss(21) &&
            live.TryRecord(Event(NativeStatus, WildfireObserved, 1, 100, status: 861)) &&
            !live.TryRecord(Event(NativeStatus, WildfireApplied, 2, 100, status: 861)) &&
            live.TryRecord(Event(NativeStatus, WildfireNoLongerObserved, 2, 200, status: 861)) &&
            !live.Snapshot().Any(e => e.Kind == WildfireDamage),
            "Allow pre-P5 accepted requests, retain identity once bound, and distinguish sampled edges from confirmed events.");

        var fullRoute = new XaiverDmuBurstEvidenceJournal(player, boss, verifiedPrecedingBosses: [31, 32]);
        Check(fullRoute.TryRecord(Event(FFLogs, WildfireApplied, 1, 300, target: 31, status: 861)) &&
            !fullRoute.TryRecord(Event(FFLogs, WildfireApplied, 2, 400, target: 33, status: 861)) &&
            !fullRoute.TryRecord(Event(ObjectTable, P5Targetable, 1, 500, target: 31, oid: 0x4C37)),
            "Audited earlier bosses may supply Wildfire evidence but cannot supply P5 evidence.");

        var bounded = new XaiverDmuBurstEvidenceJournal(player, boss, capacity: 2);
        for (long seq = 1; seq <= 3; seq++)
            Check(bounded.TryRecord(Event(NativeSubmissionTrace, WildfireAccepted, seq, seq)), "Unique native evidence.");
        Check(bounded.Evicted == 1 && bounded.Snapshot().Count == 2 &&
            !bounded.TryRecord(Event(NativeSubmissionTrace, WildfireAccepted, 1, 1)),
            "Eviction is visible and replay cannot re-admit a duplicate.");
    }
}
