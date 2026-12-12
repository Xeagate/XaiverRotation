using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverDmuOrderedObservation;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDmuOrderedBombObserverTests
{
    private const ulong Local = 7, Boss = 100;
    private const uint Zone = 1363;

    internal static void Run()
    {
        var live = Open(true);
        var opening = E(P4GrandCrossComponentEntered, 1, 110, Boss, 0x482B, 49884);
        Check(!live.ObserveDmuOrderedEvent(opening with { Provenance = XaiverDmuEvidenceProvenance.Unknown }) &&
            !live.ObserveDmuOrderedEvent(opening with { Provenance = XaiverDmuEvidenceProvenance.ClientStatusSnapshot }) &&
            !live.ObserveDmuOrderedEvent(opening with { Provenance = XaiverDmuEvidenceProvenance.BossModAdvisory }),
            "Hints and arbitrary snapshots cannot present themselves as ordered native events.");
        var raw = E(PartyBombGained, 880, 2100, Local, 0, 5546, slot: 0, token: 3, expiry: 2105);
        Check(!live.ObserveDmuOrderedEvent(raw with { Provenance = XaiverDmuEvidenceProvenance.ClientStatusSnapshot }) &&
            !live.ObserveDmuOrderedEvent(raw with { Provenance = XaiverDmuEvidenceProvenance.BossModAdvisory }),
            "Untrusted evidence neither suppresses nor consumes sequence of future valid observations.");
        Check(live.ObserveDmuOrderedEvent(E(P4GrandCrossComponentEntered, 1, 110, Boss, 0x482B, 49884)) &&
            !live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 2, 120, 401, 0x4C33, 2056, 0x462)) &&
            live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 3, 130, 400, 0x4C36, 2056, 0x462)),
            "Known P4 source and exact truth dealer/status are required.");
        Check(live.ObserveDmuOrderedEvent(E(GrandCrossFinished, 4, 140, 400, 0x4C36, 47892)),
            "A valid completion opens a later set but does not drop the previous truth assigned to follow-on gains.");
        for (int i = 0; i < 3; i++)
            Check(live.ObserveDmuOrderedEvent(E(PartyBombGained, 10 + i, 150, (ulong)(50 + i), 0, 5546,
                slot: i + 1, token: 2, expiry: 2100)), "Distinct party holders may share their own status-slot token.");
        Check(live.EvaluateObservedDmuControl(F(160), []).Kind == XaiverDmuControl.None &&
            !live.ObserveDmuOrderedEvent(E(PartyBombGained, 13, 155, Local, 0, 5546, slot: 0, token: 3, expiry: 2100)),
            "No local receipt, no suppression; cannot inject a gain earlier than an evaluated frame.");
        Check(live.ObserveDmuOrderedEvent(E(PartyBombGained, 13, 200, Local, 0, 5546, slot: 0, token: 3, expiry: 2100)),
            "Exact local identity, distinct later gain and valid slot.");
        live.Process();
        Check(live.NextLiveSkill() is not null, "The authorized authored action is queued before Stay.");
        var ownScope = new XaiverTimelineContext(Local, 31, Zone);
        live.UpdateDmuStaySuppression(ownScope, 1000);
        Check(live.DmuStaySuppressesXaiver && live.NextLiveSkill() is null,
            "Shared dispatch pauses and removes pending authored actions without ending the session.");
        Check(live.EvaluateObservedDmuControl(F(1000), []) ==
            new XaiverDmuControlIntent(XaiverDmuControl.SelectSelf, true, Target: Local),
            "Real imported/playback route yields Stay suppression, not from caller-injected Bomb.");
        live.UpdateDmuStaySuppression(ownScope, 2200);
        var hintedLoss = E(PartyBombLost, 880, 2201, Local, 0, 5546, slot: 0, token: 3)
            with { Provenance = XaiverDmuEvidenceProvenance.BossModAdvisory };
        Check(!live.ObserveDmuOrderedEvent(hintedLoss) && live.DmuStaySuppressesXaiver &&
            live.EvaluateObservedDmuControl(F(2200, Local), []).PauseAutomaticActions &&
            !live.ObserveDmuOrderedEvent(E(PartyBombLost, 14, 2201, Local, 0, 5546, slot: 0, token: 4)),
            "Expiry alone and a mismatched local status loss cannot resume.");
        Check(live.ObserveDmuOrderedEvent(E(PartyBombLost, 15, 2202, Local, 0, 5546, slot: 0, token: 3)) &&
            live.EvaluateObservedDmuControl(F(2202, Local), []).Kind == XaiverDmuControl.RestoreTarget &&
            live.EvaluateObservedDmuControl(F(2203, Local), []).Kind != XaiverDmuControl.RestoreTarget,
            "Only verified loss can prompt single restoration.");
        live.UpdateDmuStaySuppression(ownScope, 2203);
        Check(!live.DmuStaySuppressesXaiver && live.InProgress && live.NextLiveSkill() is null,
            "Resolution reopens dispatch; canceled actions do not replay.");

        live = Open(true);
        Check(live.ObserveDmuOrderedEvent(E(P4GrandCrossComponentEntered, 1, 110, Boss, 0x482B, 49884)) &&
            live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 2, 120, 400, 0x4C36, 2056, 0x462)) &&
            !live.ObserveDmuOrderedEvent(E(PartyBombGained, 3, 120, Local, 0, 5546, slot: 0, token: 3, expiry: 2100)) &&
            live.EvaluateObservedDmuControl(F(1000), []) == default, "Same-frame ambiguous truth+gain cannot suppress.");

        live = Open(true);
        Check(live.ObserveDmuOrderedEvent(E(P4GrandCrossComponentEntered, 1, 110, Boss, 0x482B, 49884)) &&
            live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 2, 120, 400, 0x4C36, 2056, 0x462)) &&
            !live.ObserveDmuOrderedEvent(E(GrandCrossFinished, 3, 121, Boss, 0x482B, 47892)) &&
            !live.ObserveDmuOrderedEvent(E(GrandCrossFinished, 4, 122, 401, 0x4C36, 47892)) &&
            live.ObserveDmuOrderedEvent(E(GrandCrossFinished, 5, 123, 400, 0x4C36, 47892)) &&
            live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 6, 130, 400, 0x4C36, 2056, 0x461)),
            "Only the same Neo Exdeath can complete Grand Cross; Kefka or a lookalike must not advance it.");
        for (int i = 0; i < 4; i++)
            Check(live.ObserveDmuOrderedEvent(E(PartyBombGained, 10 + i, 150, i == 0 ? Local : (ulong)(50 + i),
                0, 5546, slot: i, token: 3, expiry: 2100)), "In-order second-set gains.");
        live.UpdateDmuStaySuppression(ownScope, 1000);
        Check(!live.DmuStaySuppressesXaiver, "Shared Stay guard does not consume Move.");
        Check(live.EvaluateObservedDmuControl(F(1000), []).Kind == XaiverDmuControl.Jump,
            "Second set may be Move although first set was Stay.");
        var death = new XaiverTimelineContext(Local, 31, Zone);
        live.Observe(death, true, 1100, isPlayerDead: true);
        Check(live.EvaluateObservedDmuControl(F(1100), []) == default, "Death clears actuation.");
        live.Stop();
        Check(!live.ObserveDmuOrderedEvent(E(PartyBombLost, 14, 2200, Local, 0, 5546, slot: 0, token: 3)),
            "No stale event after pull stop.");
        live = Open(true);
        Check(live.ObserveDmuOrderedEvent(opening) &&
            !live.ObserveDmuOrderedEvent(E(PartyBombGained, 2, 120, Local, 0, 5546, slot: 0, token: 3, expiry: 2100)) &&
            !live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 3, 120, 400, 0x4C36, 2056, 0x462)),
            "Reversed same-frame polling order also cannot be treated as authoritative.");
        live.UpdateDmuStaySuppression(ownScope, 1000);
        Check(!live.DmuStaySuppressesXaiver, "Ambiguous snapshots do not activate any runtime sender pause.");
        live = Open(true);
        Check(live.ObserveDmuOrderedEvent(opening) &&
            live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 2, 120, 400, 0x4C36, 2056, 0x462)) &&
            live.ObserveDmuOrderedEvent(E(GrandCrossFinished, 3, 125, 400, 0x4C36, 47892)),
            "First set closes normally.");
        for (int i = 0; i < 4; i++)
            Check(live.ObserveDmuOrderedEvent(E(PartyBombGained, 10 + i, 130, i == 0 ? Local : (ulong)(50 + i),
                0, 5546, slot: i, token: 3, expiry: 1450)), "Attributable only when the frame closes.");
        live.UpdateDmuStaySuppression(ownScope, 130);
        Check(!live.DmuStaySuppressesXaiver &&
            !live.ObserveDmuOrderedEvent(E(NeoExdeathTruthGained, 14, 130, 400, 0x4C36, 2056, 0x461)),
            "A new set arriving after same-tick gains invalidates their attribution before use.");
        live.UpdateDmuStaySuppression(ownScope, 140);
        Check(!live.DmuStaySuppressesXaiver, "Later-set reverse order also remains inactive.");
        Check(!Open(false).ObserveDmuOrderedEvent(E(P4GrandCrossComponentEntered, 1, 110, Boss, 0x482B, 49884)),
            "Author field alone cannot enable an unpermitted runtime.");
    }

    private static XaiverDmuOrderedEvent E(XaiverDmuOrderedObservation kind, long seq, long tick,
        ulong actor, uint oid, uint row, uint param = 0, int slot = -1, long token = 0, long expiry = 0) =>
        new(kind, seq, tick, Zone, Local, actor, oid, row, param, slot, token, expiry,
            XaiverDmuEvidenceProvenance.VerifiedNativeOrdered); // Synthetic fixture asserts this provenance; no game capture.
    private static XaiverDmuMechanicFrame F(long tick, ulong target = Boss) =>
        new(Zone, Local, false, false, tick, target, true, default, 0, 0, false);
    private static XaiverTimelinePlayback Open(bool permitted)
    {
        var plan = XaiverTimelinePlan.Parse("""
            {"Meta":{"TerritoryId":1363,"DmuMechanics":{"AccelerationBomb":true}},
             "Root":{"Type":"action","Actions":[{"Type":"queueaction","JobId":31,"ActionId":2878}]}}
            """);
        var live = new XaiverTimelinePlayback();
        live.Load(plan);
        var context = new XaiverTimelineContext(Local, 31, Zone);
        Check(live.Arm(context, false, useLiveSkills: permitted), "Real loader permits timeline author opt-in.");
        live.Observe(context, true, 100);
        return live;
    }
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }
}
