using System.Text.Json;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDiagnosticsExportTests
{
    internal static void Run()
    {
        var trace = new XaiverRotationDiagnostics(3);
        trace.Record(new(31, XaiverDecisionStage.Candidate, XaiverDecisionReason.SkillDisabled, 16498, 0, "", 10));
        trace.Record(new(31, XaiverDecisionStage.Candidate, XaiverDecisionReason.SkillDisabled, 16498, 0, "", 11));
        trace.Record(new(31, XaiverDecisionStage.Submission, XaiverDecisionReason.NativeRejected, 16498, 0, "", 12));
        trace.Record(new(31, XaiverDecisionStage.Submission, XaiverDecisionReason.Accepted, 2874, 0, "", 13));
        if (trace.Snapshot(31).Count != 3 ||
            !trace.Snapshot(31).Select(x => x.Reason).SequenceEqual(new[] { XaiverDecisionReason.Accepted,
                XaiverDecisionReason.NativeRejected, XaiverDecisionReason.SkillDisabled }))
            throw new Exception("Candidate rejection must be distinct from native submission and deduplicated.");
        trace.Record(new(24, XaiverDecisionStage.RotationGate, XaiverDecisionReason.TargetUnavailable, 0, 0, "", 14));
        if (trace.Snapshot(31).Count != 2 || trace.Snapshot(24).Count != 1 || trace.Snapshot(30).Count != 0)
            throw new Exception("Per-job isolation or capacity is incorrect.");

        var sample = new[] {
            new XaiverTimelineJournalEntry("anchor:0", "同步", 2000, 2250, XaiverTimelineJournalState.Synced),
            new XaiverTimelineJournalEntry("step:0", "爆發藥", -3000, -2650, XaiverTimelineJournalState.Accepted, "", 987),
            new XaiverTimelineJournalEntry("step:1", "鑽頭", 0, null, XaiverTimelineJournalState.WaitingForTime, "", 16498)
        };
        using var json = JsonDocument.Parse(XaiverTimelineExport.Serialize("結構驗證", 31, 55, sample));
        var root = json.RootElement;
        var e = root.GetProperty("entries");
        if (root.GetProperty("format").GetString() != XaiverTimelineExport.Format ||
            root.GetProperty("schemaVersion").GetInt32() != 1 || root.GetProperty("acceptanceMeansHit").GetBoolean() ||
            root.GetProperty("plan").GetProperty("jobId").GetInt32() != 31 ||
            e[0].GetProperty("observedAt").GetInt32() != 2250 || e[0].GetProperty("rowId").ValueKind != JsonValueKind.Null ||
            e[1].GetProperty("plannedAt").GetInt32() != -3000 || e[1].GetProperty("state").GetString() != "accepted" ||
            e[1].GetProperty("rowId").GetInt32() != 987 || e[2].GetProperty("observedAt").ValueKind != JsonValueKind.Null)
            throw new Exception("Export changed signed time, unknown observation, row identity or acceptance semantics.");
        if (root.TryGetProperty("actorId", out _) || root.TryGetProperty("characterName", out _))
            throw new Exception("Do not export player identity.");
        VerifyAnonymousExport();
        VerifyTypedStops();
        VerifyDistinctObservationEpisodes();
        VerifyTargetRelation();
        var tank=new XaiverRotationDiagnostic(32,XaiverDecisionStage.RotationGate,XaiverDecisionReason.TankDefenseTrashCovered,0,0,"PRIVATE HP OBJECT 123456",2000);
        var tankRaw=XaiverAnonymousDiagnosticExport.Serialize(32,[tank],null,2000,DateTimeOffset.UnixEpoch);
        using var tankJson=JsonDocument.Parse(tankRaw);
        if(!tankRaw.Contains("tankDefenseTrashCovered") || tankRaw.Contains("PRIVATE") || tankRaw.Contains("123456") ||
            tankJson.RootElement.GetProperty("entries")[0].GetProperty("actionRow").ValueKind!=JsonValueKind.Null)
            throw new Exception("Anonymous tank decision reasons may not expose raw status or actor details.");
        Console.WriteLine("PASS: job diagnostic isolation, submission outcomes, timeline JSON and bounded anonymous runtime clipboard snapshot.");
    }

    private static void VerifyTargetRelation()
    {
        var snapshot=new XaiverTargetRelationSnapshot(XaiverVisibleSelectionKind.BattleNpc,true,true,true,false,
            XaiverObservedTargetRelation.PartyLiving,XaiverObservedCastRelation.ActiveActionCast,XaiverObservedTargetRelation.EnemySelf);
        const string privateText="NAME#123456 CAST#456789 C:/PRIVATE";
        var e=new XaiverRotationDiagnostic(32,XaiverDecisionStage.RotationGate,XaiverDecisionReason.VisibleTargetRelation,
            0,0,privateText,1000){TargetObservation=snapshot};
        var raw=XaiverAnonymousDiagnosticExport.Serialize(32,new[]{e,e with{Tick=999,Reason=XaiverDecisionReason.NoCandidate}},null,1000,DateTimeOffset.UnixEpoch);
        using var json=JsonDocument.Parse(raw);
        var rows=json.RootElement.GetProperty("entries");
        var target=rows[0].GetProperty("targetObservation");
        if(raw.Contains("123456") || raw.Contains("456789") || raw.Contains("PRIVATE") ||
            raw.Contains("objectId",StringComparison.OrdinalIgnoreCase) ||
            target.GetProperty("enemyTarget").GetString()!="partyLiving" ||
            target.GetProperty("castTarget").GetString()!="enemySelf" ||
            target.GetProperty("castObservation").GetString()!="activeActionCast" ||
            target.GetProperty("autoEligible").GetBoolean() ||
            rows[1].GetProperty("targetObservation").ValueKind!=JsonValueKind.Null)
            throw new Exception("Target relationship export is typed and only on its exact diagnostic reason.");
    }

    private static void VerifyTypedStops()
    {
        var ordered = new[]{
            XaiverDecisionReason.BossModGaze,XaiverDecisionReason.BossModNoAttack,
            XaiverDecisionReason.BossModCastWindow,XaiverDecisionReason.BossModTargetBlocked,
            XaiverDecisionReason.BossModUnsafeAction,
            XaiverDecisionReason.EncounterTargetImmune,XaiverDecisionReason.EncounterOwnStatusStop,
            XaiverDecisionReason.NativeOwnStatusRestricted,XaiverDecisionReason.NativeRangeOrSightRejected,
            XaiverDecisionReason.NativeTargetMissing,XaiverDecisionReason.NativeQueuePending,
            XaiverDecisionReason.NativeCasting,XaiverDecisionReason.NativeConfirmationPending,
            XaiverDecisionReason.NativeInvalidAnimationLock,XaiverDecisionReason.NoWeaveWindow,
            XaiverDecisionReason.PlannerRangeGate,XaiverDecisionReason.RangedFallbackUnavailable,
            XaiverDecisionReason.BossModPositionWait,
            XaiverDecisionReason.MonkRangedScopeMissing,XaiverDecisionReason.MonkRangedTargetUnconfirmed,
            XaiverDecisionReason.MonkRangedGaugeUnavailable,XaiverDecisionReason.MonkRangedSkillUnverified,
            XaiverDecisionReason.MonkRangedQuestUnverified,XaiverDecisionReason.MonkRangedCollateral,
            XaiverDecisionReason.MonkRangedSelectionMissing,XaiverDecisionReason.MonkRangedMeditationOnlyTarget};
        var labels=new[]{
            "bossModGaze","bossModNoAttack","bossModCastWindow","bossModTargetBlocked","bossModUnsafeAction",
            "encounterTargetImmune","encounterOwnStatusStop","nativeOwnStatusRestricted","nativeRangeOrSightRejected",
            "nativeTargetMissing","nativeQueuePending","nativeCasting","nativeConfirmationPending",
            "nativeInvalidAnimationLock","noWeaveWindow","plannerRangeGate","rangedFallbackUnavailable","bossModPositionWait",
            "monkRangedScopeMissing","monkRangedTargetUnconfirmed","monkRangedGaugeUnavailable","monkRangedSkillUnverified",
            "monkRangedQuestUnverified","monkRangedCollateral","monkRangedSelectionMissing","monkRangedMeditationOnlyTarget"};
        if (ordered.Take(5).Where((reason,i)=>XaiverDiagnosticReasonPolicy.FromBossMod(i+1)!=reason).Any() ||
            XaiverDiagnosticReasonPolicy.FromBossMod(0)!=null || XaiverDiagnosticReasonPolicy.FromBossMod(-1)!=null ||
            XaiverDiagnosticReasonPolicy.FromBossMod(6)!=null || XaiverDiagnosticReasonPolicy.FromBossMod(int.MaxValue)!=null ||
            ordered.Any(reason=>!XaiverDiagnosticReasonPolicy.IsExplicitWait(reason)) ||
            XaiverDiagnosticReasonPolicy.IsExplicitWait(XaiverDecisionReason.Accepted))
            throw new Exception("Typed gate reason must reflect only existing BMR 1–5 or independent verified native stop codes.");
        const long now=200_000;
        var events=ordered.Select((reason,i)=>new XaiverRotationDiagnostic(32,XaiverDecisionStage.Candidate,reason,
            3624,reason==XaiverDecisionReason.NativeRangeOrSightRejected?42u:0u,"PRIVATE NAME/STATUS/OBJECT 123456",now-i)).ToArray();
        var raw=XaiverAnonymousDiagnosticExport.Serialize(32,events,null,now,DateTimeOffset.UnixEpoch);
        using var json=JsonDocument.Parse(raw);
        var rows=json.RootElement.GetProperty("entries").EnumerateArray().ToArray();
        if(raw.Contains("PRIVATE")||raw.Contains("123456")||rows.Length!=labels.Length||
            !rows.Select(x=>x.GetProperty("reason").GetString()).SequenceEqual(labels)||
            rows[8].GetProperty("nativeStatus").GetInt32()!=42)
            throw new Exception("Stable reason codes/native action return code survive anonymous export, not arbitrary status text or identity.");
        var gates=new[]{
            ("已確認同場絕巴哈過場；暫停送出並保留原循環模式",XaiverAnonymousGate.ScopedIntermission),
            ("已確認過場後等待有效交戰目標；不開怪、不補放",XaiverAnonymousGate.AwaitIntermissionTarget),
            ("過場後原戰鬥授權失效",XaiverAnonymousGate.IntermissionScopeLost),
            ("絕巴哈雙子退場已確認；暫停普通循環並保留原模式。", XaiverAnonymousGate.UcobAddsRetired),
            ("絕巴哈雙子退場後等待黃金巴哈姆特實際讀條及有效選取；不開怪、不補放", XaiverAnonymousGate.UcobAwaitGolden),
            ("普通循環過場後原戰鬥授權失效", XaiverAnonymousGate.UcobOrdinaryScopeLost)};
        foreach(var (gate,expected) in gates)
        {
            var state=new XaiverRuntimeGateState(32,XaiverFloatingMode.Auto,false,true,true,false,false,gate);
            if(XaiverAnonymousCheckpoint.From(state,false).Gate!=expected ||
                XaiverAnonymousCheckpoint.From(state with {Gate=gate+" arbitrary"},false).Gate!=XaiverAnonymousGate.Unknown)
                throw new Exception("Only exact allowlisted intermission checkpoint labels are exported.");
        }
    }

    private static void VerifyDistinctObservationEpisodes()
    {
        const string privateText = "PRIVATE NAME/OBJECT 123456";
        const string noTarget = "共用選敵後無有效攻擊目標；僅可執行合法無目標技能";
        const string select = "已確認有效目標，進入職業技能選擇；不代表技能已送出";
        var ring = new XaiverRotationDiagnostics(12);
        var state = new XaiverRuntimeGateState(32, XaiverFloatingMode.Auto, false, true, true, false, false, noTarget);
        XaiverRotationDiagnostic Gate(string value, long tick, bool controller = true) =>
            new(32, XaiverDecisionStage.RotationGate, XaiverDecisionReason.RuntimeCheckpoint, 0, 0, value, tick)
                { Checkpoint = XaiverAnonymousCheckpoint.From(state with { Gate = value }, controller) };
        var stop = new XaiverRotationDiagnostic(32, XaiverDecisionStage.RotationGate,
            XaiverDecisionReason.RotationStopped, 0, 0, privateText, 1300)
            { StopTrigger = XaiverRotationStopTrigger.ExecutorHalted };
        ring.Record(Gate(noTarget, 1000));
        ring.Record(Gate("交給原共通循環入口", 1001, false));
        ring.Record(Gate(noTarget, 1100));
        ring.Record(Gate(select, 1200));
        ring.Record(Gate(noTarget, 1250)); // separate episode after positive selection
        ring.Record(stop);
        ring.Record(Gate(noTarget, 1350)); // separate after stop even if future mode restored
        ring.Record(stop with { Tick = 1400 });
        ring.Record(Gate(noTarget, 1500));
        ring.Record(Gate(noTarget, 8000)); // stale sampling gap separates episodes
        var recent = ring.Snapshot(32);
        var targetEpisodes = recent.Where(e => e.Checkpoint?.Gate == XaiverAnonymousGate.NoTarget).ToArray();
        if (targetEpisodes.Length != 5 || targetEpisodes.Last().FirstObservedTick != 1000 ||
            targetEpisodes.Last().Tick != 1100 || targetEpisodes.Last().ObservedCount != 2 ||
            targetEpisodes.Take(4).Any(e => e.ObservedCount != 1 || e.FirstObservedTick != e.Tick) ||
            recent.Count(e => e.Reason == XaiverDecisionReason.RotationStopped) != 2)
            throw new Exception("Checkpoint episodes must not merge across distinct state, stop, stale gap, or independent stream.");
        using var json = JsonDocument.Parse(XaiverAnonymousDiagnosticExport.Serialize(32, recent, new Version(0,1,428,0), 8000, DateTimeOffset.UnixEpoch));
        var entries = json.RootElement.GetProperty("entries");
        if (json.RootElement.GetProperty("schemaVersion").GetInt32() != 2 ||
            json.RootElement.GetProperty("observationCountsAreContinuousDuration").GetBoolean() ||
            entries[0].GetProperty("observedCount").GetInt32() != 1 ||
            entries[0].GetProperty("firstObservedAgeMs").GetInt32() != 0 ||
            !entries.EnumerateArray().Any(e => e.GetProperty("stopTrigger").GetString() == "executorHalted") ||
            json.RootElement.GetRawText().Contains(privateText) ||
            XaiverRotationStopClassifier.FromReason("退戰等待時間已到，自動循環已關閉。") != XaiverRotationStopTrigger.OutOfCombatStop ||
            XaiverRotationStopClassifier.FromReason(privateText) != XaiverRotationStopTrigger.Unknown)
            throw new Exception("Anonymous export must preserve typed stop only and valid bounded sampled counts.");
        // Even a malicious/malformed or cutoff-crossing first observation must
        // not expose age or claim all observations occurred inside export window.
        using var stale = JsonDocument.Parse(XaiverAnonymousDiagnosticExport.Serialize(32,
            new[] { stop with { FirstObservedTick = 1, Tick = 200_000, ObservedCount = 9 } }, null, 200_000, DateTimeOffset.UnixEpoch));
        if (stale.RootElement.GetProperty("entries")[0].GetProperty("firstObservedAgeMs").ValueKind != JsonValueKind.Null ||
            stale.RootElement.GetProperty("entries")[0].GetProperty("observedCount").ValueKind != JsonValueKind.Null)
            throw new Exception("A cutoff-crossing or invalid first sample is not part of the disclosed window.");
        var jobSwitch = new XaiverRotationDiagnostics(12);
        jobSwitch.Record(Gate(noTarget,1000));
        jobSwitch.Record(Gate(noTarget,1100) with {Job = 19});
        jobSwitch.Record(Gate(noTarget,1200));
        if(jobSwitch.Snapshot(32).Count != 2 || jobSwitch.Snapshot(32).Any(e=>e.ObservedCount!=1))
            throw new Exception("Job switch must break same-stream sampling episode.");
        var cap = new XaiverRotationDiagnostics(2);
        for (int i=0; i<100; i++) cap.Record(Gate(i%2==0?select:noTarget, 1000+i));
        if (cap.Snapshot(32).Count != 2) throw new Exception("Distinct episodes must still obey bounded ring capacity.");
    }

    private static void VerifyAnonymousExport()
    {
        const long now = 200_000;
        const string sensitive = "PLAYER/ENEMY#123456 CHAT C:/PRIVATE";
        var state = new XaiverRuntimeGateState(32, XaiverFloatingMode.Auto, false, true, true, true, false,
            "共用選敵後無有效攻擊目標；僅可執行合法無目標技能");
        var controller = XaiverAnonymousCheckpoint.From(state, true);
        var unknown = XaiverAnonymousCheckpoint.From(state with { Gate = sensitive }, false);
        var events = new XaiverRotationDiagnostic[] {
            new(32, XaiverDecisionStage.Submission, XaiverDecisionReason.NativeRejected, 3624, 0, sensitive, now - 1),
            new(32, XaiverDecisionStage.RotationGate, XaiverDecisionReason.RuntimeCheckpoint, 0, 0, sensitive, now - 2)
                { Checkpoint = controller },
            new(32, XaiverDecisionStage.RotationGate, XaiverDecisionReason.RuntimeCheckpoint, 0, 0, sensitive, now - 3)
                { Checkpoint = unknown },
            new(32, XaiverDecisionStage.Candidate, XaiverDecisionReason.NativeNotReady, 3624, 17, sensitive, now - 4),
            new(32, XaiverDecisionStage.RotationGate, XaiverDecisionReason.RuntimeCheckpoint, 0, 0, sensitive, now - 5),
            new(33, XaiverDecisionStage.Submission, XaiverDecisionReason.Accepted, 111, 0, sensitive, now),
            new(32, XaiverDecisionStage.Submission, XaiverDecisionReason.Accepted, 222, 0, sensitive, now + 1),
            new(32, XaiverDecisionStage.Submission, XaiverDecisionReason.Accepted, 333, 0, sensitive, now - 120_001),
            new(32, (XaiverDecisionStage)999, (XaiverDecisionReason)999, 444, 0, sensitive, now),
        };
        var captured = new DateTimeOffset(2026, 12, 28, 11, 1, 0, TimeSpan.FromHours(8));
        var output = XaiverAnonymousDiagnosticExport.Serialize(32, events, new Version(0, 1, 414, 0), now, captured);
        using var json = JsonDocument.Parse(output);
        var root = json.RootElement;
        var entries = root.GetProperty("entries");
        if (output.Contains("PLAYER") || output.Contains("ENEMY") || output.Contains("123456") ||
            output.Contains("CHAT") || output.Contains("PRIVATE") || output.Contains("detail", StringComparison.OrdinalIgnoreCase) ||
            output.Contains("objectId", StringComparison.OrdinalIgnoreCase) ||
            root.GetProperty("pluginVersion").GetString() != "0.1.414.0" ||
            root.GetProperty("exportedAtUtc").GetDateTimeOffset() != captured.ToUniversalTime() ||
            root.GetProperty("acceptanceMeansHit").GetBoolean() || !root.GetProperty("sampledAndDeduplicated").GetBoolean() ||
            root.GetProperty("jobId").GetInt32() != 32 || entries.GetArrayLength() != 5 ||
            entries[0].GetProperty("reason").GetString() != "nativeRejected" ||
            entries[0].GetProperty("actionRow").GetInt32() != 3624 ||
            entries[0].GetProperty("nativeStatus").ValueKind != JsonValueKind.Null ||
            entries[1].GetProperty("checkpoint").GetProperty("source").GetString() != "controller" ||
            entries[1].GetProperty("checkpoint").GetProperty("gate").GetString() != "noTarget" ||
            entries[1].GetProperty("checkpoint").GetProperty("controlsVisible").ValueKind != JsonValueKind.Null ||
            entries[2].GetProperty("checkpoint").GetProperty("gate").GetString() != "unknown" ||
            !entries[2].GetProperty("checkpoint").GetProperty("controlsVisible").GetBoolean() ||
            entries[3].GetProperty("nativeStatus").GetInt32() != 17 ||
            entries[4].GetProperty("checkpoint").ValueKind != JsonValueKind.Null)
            throw new Exception("Anonymous export must use only typed allowlisted checkpoint and decision data, with valid ages/job/version.");
        using var capped = JsonDocument.Parse(XaiverAnonymousDiagnosticExport.Serialize(32,
            Enumerable.Range(0, 140).Select(i => events[0] with { Tick = now - i }).Reverse().ToArray(), null, now, captured));
        if (capped.RootElement.GetProperty("entries").GetArrayLength() != 96 ||
            capped.RootElement.GetProperty("entries")[0].GetProperty("ageMs").GetInt32() != 0 ||
            capped.RootElement.GetProperty("pluginVersion").ValueKind != JsonValueKind.Null)
            throw new Exception("Anonymous export must be bounded newest-first with no invented version.");
        using var empty = JsonDocument.Parse(XaiverAnonymousDiagnosticExport.Serialize(0, events, null, now, captured));
        if (empty.RootElement.GetProperty("entries").GetArrayLength() != 0 ||
            empty.RootElement.GetProperty("jobId").ValueKind != JsonValueKind.Null)
            throw new Exception("No local job must never export other job data.");
    }
}
