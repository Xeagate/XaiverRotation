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
        VerifyTargetRelation();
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
            XaiverDecisionReason.BossModPositionWait};
        var labels=new[]{
            "bossModGaze","bossModNoAttack","bossModCastWindow","bossModTargetBlocked","bossModUnsafeAction",
            "encounterTargetImmune","encounterOwnStatusStop","nativeOwnStatusRestricted","nativeRangeOrSightRejected",
            "nativeTargetMissing","nativeQueuePending","nativeCasting","nativeConfirmationPending",
            "nativeInvalidAnimationLock","noWeaveWindow","plannerRangeGate","rangedFallbackUnavailable","bossModPositionWait"};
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
            ("過場後原戰鬥授權失效",XaiverAnonymousGate.IntermissionScopeLost)};
        foreach(var (gate,expected) in gates)
        {
            var state=new XaiverRuntimeGateState(32,XaiverFloatingMode.Auto,false,true,true,false,false,gate);
            if(XaiverAnonymousCheckpoint.From(state,false).Gate!=expected ||
                XaiverAnonymousCheckpoint.From(state with {Gate=gate+" arbitrary"},false).Gate!=XaiverAnonymousGate.Unknown)
                throw new Exception("Only exact allowlisted intermission checkpoint labels are exported.");
        }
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
