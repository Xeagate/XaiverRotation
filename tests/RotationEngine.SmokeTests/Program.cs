using XaiverRotation.Engine;
using XaiverRotation.SmokeTests;
using XaiverRotation.Engine.Resolvers;
using XaiverRotation.Simulation;
using XaiverRotation.Spatial;
using XaiverRotation.Extensions;

if (args is ["--mch-finite-window-replay"])
{
    MachinistFiniteWindowReplayTests.Run();
    return;
}

if (args is ["--ae-public-preview-network-smoke"])
{
    var cache = Path.Combine(Path.GetTempPath(), "xaiver-public-list-" + Guid.NewGuid().ToString("N"), "cache.json");
    var center = new XaiverPublicListCenter(cache);
    if (center.TryReadCache() is not null) throw new Exception("Expected empty isolated cache.");
    var pulled = await center.RefreshAsync();
    var restored = center.TryReadCache() ?? throw new Exception("Verified cache did not round-trip.");
    if (!pulled.Lists.Select(x => x.Count).SequenceEqual(XaiverPublicListCenter.Sources.Select(x => x.ExpectedCount)) ||
        !pulled.Lists.Zip(restored.Lists).All(entry => entry.First.SequenceEqual(entry.Second)))
        throw new Exception("Source snapshot did not round-trip.");
    Console.WriteLine("PASS: fixed public GET, eight verified production files, cache round-trip: " +
        string.Join(",", pulled.Lists.Select(x => x.Count)));
    return;
}

if (args is ["--audit-108", var auditRound] && int.TryParse(auditRound, out var round108))
{
    XaiverOfflineAudit108.Run(round108);
    return;
}
XaiverOfflineAudit108.Run();
MachinistFiniteWindowReplayTests.Run();
XaiverManualMacroQueueTests.Run();
XaiverOverlayVisibilityTests.Run();
XaiverSamuraiConservePolicyTests.Run();
XaiverMeleeFacingTests.Run();
XaiverManualChannelTests.Run();
XaiverStockBmrTests.Run();
XaiverDancerSaberThresholdTests.Run();
XaiverTimelineQuickModeTests.Run();
XaiverJobOptionsTests.Run();
XaiverObservedMedicineWindowTests.Run();
XaiverMedicineCoverageReplayTests.Run();
XaiverMedicineEvidenceReviewTests.Run();
XaiverDefensiveActionIdsTests.Run();
{
    var selected = new Dictionary<XaiverPotionStat, uint>
    {
        [XaiverPotionStat.Dexterity] = 49235,
        [XaiverPotionStat.Strength] = 45000,
    };
    string? Item(uint row) => row switch
    {
        49235 => "Grade 4 Gemdraught of Dexterity",
        45000 => "Grade 2 Tincture of Dexterity",
        _ => null,
    };
    if (XaiverBurstMedicineChoice.Resolve(31, selected, true, Item) != 49235 ||
        XaiverBurstMedicineChoice.Resolve(23, selected, true, Item) != 49235 ||
        XaiverBurstMedicineChoice.Resolve(31, selected, false, Item) is not null ||
        XaiverBurstMedicineChoice.Resolve(19, selected, true, Item) is not null ||
        XaiverBurstMedicineChoice.Resolve(42, selected, true, Item) is not null ||
        XaiverBurstMedicineChoice.Resolve(0, selected, true, Item) is not null ||
        XaiverBurstMedicineChoice.Resolve(31, null, true, Item) is not null ||
        XaiverBurstMedicineChoice.JobStat(43) != XaiverPotionStat.Strength ||
        XaiverBurstMedicineChoice.JobStat(36) != XaiverPotionStat.Intelligence ||
        XaiverBurstMedicineChoice.ItemStat("Grade 1 Gemdraught of Vitality") is not null ||
        XaiverBurstMedicineChoice.ItemStat("Grade 4 Gemdraught of Dexterity counterfeit") is not null)
        throw new Exception("Burst medicines must resolve one explicit, enabled, job-appropriate item only.");
    foreach (var job in Enumerable.Range(0, 100).Select(id => (uint)id))
    {
        var automatic = job is >= 19 and <= 42 && job is not (26 or 29 or 36);
        if (XaiverBurstMedicineChoice.HasAutomaticTiming(job) != automatic ||
            XaiverBurstMedicineChoice.ResolveAutomatic(job, selected, true, Item) != (job is 23 or 30 or 31 or 38 or 41 ? 49235u : (uint?)null) ||
            XaiverBurstMedicineChoice.ResolveAutomatic(job, selected, false, Item) is not null)
            throw new Exception($"Unexpected burst-medicine timing availability for job {job}.");
    }
    var slots = new Dictionary<XaiverPotionStat, uint>
    {
        [XaiverPotionStat.Strength] = 1,
        [XaiverPotionStat.Dexterity] = 2,
        [XaiverPotionStat.Intelligence] = 3,
        [XaiverPotionStat.Mind] = 4,
    };
    string? AllSlots(uint row) => row is >= 1 and <= 4
        ? $"Grade 1 Tincture of {(XaiverPotionStat)(row - 1)}" : null;
    foreach (var job in new uint[] { 36, 43 })
    {
        if (XaiverBurstMedicineChoice.Resolve(job, slots, true, AllSlots) is null ||
            XaiverBurstMedicineChoice.ResolveAutomatic(job, slots, true, AllSlots) is not null)
            throw new Exception($"A configured slot must not activate an unsupported job ({job}).");
    }
    var profileGroups = new (XaiverPotionStat Stat, uint[] Jobs)[]
    {
        (XaiverPotionStat.Strength, [19, 21, 32, 37, 20, 22, 34, 39, 43]),
        (XaiverPotionStat.Dexterity, [30, 41, 23, 31, 38]),
        (XaiverPotionStat.Intelligence, [25, 27, 35, 42, 36]),
        (XaiverPotionStat.Mind, [24, 28, 33, 40]),
    };
    var profiles = XaiverBurstMedicineChoice.JobProfiles;
    if (profiles.Count != 23 || !profiles.ToHashSet().SetEquals(profileGroups.SelectMany(group => group.Jobs)))
        throw new Exception("The settings must expose exactly 23 distinct job profiles including BLU/BST.");
    foreach (var (stat, jobs) in profileGroups)
        foreach (var job in jobs)
            if (XaiverBurstMedicineChoice.JobStat(job) != stat ||
                XaiverBurstMedicineChoice.Resolve(job, slots, true, AllSlots) != slots[stat])
                throw new Exception($"Incorrect burst-medicine preview for profile {job}.");
    foreach (var job in new uint[] { 25, 27, 35, 42 })
        if (XaiverBurstMedicineChoice.ResolveAutomatic(job, slots, true, AllSlots) != 3 ||
            XaiverBurstMedicineChoice.ResolveAutomatic(job, slots, false, AllSlots) is not null)
            throw new Exception("Observed caster timing must select only enabled intelligence medicine.");
    foreach (var (job, medicine) in new (uint, uint)[] { (19, 1), (20, 1), (21, 1), (22, 1), (24, 4), (28, 4), (30, 2), (32, 1), (33, 4), (34, 1), (37, 1), (38, 2), (39, 1), (40, 4), (41, 2) })
        if (XaiverBurstMedicineChoice.ResolveAutomatic(job, slots, true, AllSlots) != medicine ||
            XaiverBurstMedicineChoice.ResolveAutomatic(job, slots, false, AllSlots) is not null)
            throw new Exception("Observed ranged/melee timing must preserve the correct explicit stat slot.");
    if (XaiverBurstMedicineChoice.AvailableItemAction(49235, true, false) != 1049235 ||
        XaiverBurstMedicineChoice.AvailableItemAction(49235, true, true) != 1049235 ||
        XaiverBurstMedicineChoice.AvailableItemAction(49235, false, true) != 49235 ||
        XaiverBurstMedicineChoice.AvailableItemAction(49235, false, false) is not null ||
        XaiverBurstMedicineChoice.AvailableItemAction(1049235, true, true) is not null)
        throw new Exception("Incorrect medicine quality selection or missing-HQ-only handling.");
    slots[XaiverPotionStat.Dexterity] = 1;
    if (XaiverBurstMedicineChoice.ResolveAutomatic(31, slots, true, AllSlots) is not null)
        throw new Exception("An incorrect Dexterity item must not fall back to a different slot.");
    Console.WriteLine("PASS: burst-medicine slot resolution, explicit native timing gate, and no wrong-stat fallback.");
}
XaiverOffensiveAoeTests.Run();
XaiverNativeSubmissionStatusTests.Run();
XaiverVerifiedStatusGateTests.Run();
XaiverLimitedJobsTests.Run();
XaiverLimitedJobPilotTests.Run();
XaiverLimitedJobResourceTests.Run();
XaiverJobCombatOptionsTests.Run();
XaiverSystemOptionsTests.Run();
XaiverPresentationOptionsTests.Run();
XaiverNextHudAndPostCombatTests.Run();
XaiverMachinistPlannerTests.Run();
XaiverStatusDurationTests.Run();
XaiverEncounterListsTests.Run();
XaiverMachinistLivePolicyTests.Run();
XaiverSamuraiQuickPolicyTests.Run();
XaiverMeleeQuickPolicyTests.Run();
XaiverReaperQuickOptionTests.Run();
XaiverTimelineEditHistoryTests.Run();
XaiverTimelineFileOriginTests.Run();
XaiverFruTcReplayTests.Run();
XaiverFruLiveObservationTests.Run();
XaiverMachinistActionRowsTests.Run();
XaiverMachinistFillerTests.Run();
XaiverPveActionIdentityTests.Run();
XaiverMachinistBurstReplayTests.Run();
XaiverBatteryPlannerTests.Run();
XaiverRangedRotationTests.Run();
XaiverTankRotationTests.Run();
XaiverTankWindowPolicyTests.Run();
XaiverTankActionRowsTests.Run();
XaiverHealerRotationTests.Run();
XaiverCasterRotationTests.Run();
XaiverBlackMagePolyglotTests.Run();
XaiverMeleeRotationTests.Run();
XaiverCommandRegistrationTests.Run();
XaiverRoleLabTests.Run();
XaiverAllJobAuditTests.Run();
XaiverAutoRunTests.Run();
XaiverEncounterRecoveryTests.Run();
XaiverFloatingControlStateTests.Run();
var selectedPullPermission = new XaiverSelectedPull();
if (selectedPullPermission.CanAttempt(false, true, false, true, false) ||
    selectedPullPermission.CanAttempt(true, false, false, true, false) ||
    selectedPullPermission.CanAttempt(true, true, true, true, false) ||
    selectedPullPermission.CanAttempt(true, true, false, false, false) ||
    selectedPullPermission.CanAttempt(true, true, false, true, true))
    throw new Exception("Opt-out, mode off, combat, death or practice must prevent pulling.");
for (var round = 0; round < 3; ++round)
{
    if (!selectedPullPermission.CanAttempt(true, true, false, true, false))
        throw new Exception("A saved opt-in must permit each new encounter.");
    selectedPullPermission.MarkSubmitted(42, 9);
    selectedPullPermission.ObserveContext(0, 0, false);
    selectedPullPermission.ObserveContext(42, 9, false);
    if (selectedPullPermission.CanAttempt(true, true, false, true, false))
        throw new Exception("No duplicate in the accepted-to-combat gap, even after a missing actor frame.");
    selectedPullPermission.ObserveContext(42, 9, true);
    if (selectedPullPermission.CanAttempt(true, true, true, true, false))
        throw new Exception("Combat entry cannot start a second pull.");
    selectedPullPermission.ObserveContext(42, 9, false);
}
selectedPullPermission.MarkSubmitted(42, 9);
selectedPullPermission.ObserveContext(42, 10, false);
if (selectedPullPermission.AwaitingCombat) throw new Exception("A territory change ends the original pull.");
selectedPullPermission.MarkSubmitted(42, 10);
selectedPullPermission.ObserveContext(43, 10, false);
if (selectedPullPermission.AwaitingCombat) throw new Exception("Another actor cannot inherit a pending send.");

XaiverFloatingLayoutTests.Run();
XaiverTargetRankingTests.Run();
XaiverWeaveBudgetTests.Run();
XaiverRotationFollowupTests.Run();
XaiverPvpCatalogTests.Run();
XaiverRotationEngineTests.Run();
XaiverPvpPracticeTests.Run();
XaiverPvpJobMechanicTests.Run();
var pvpAudit = XaiverPvpPracticeAudit.RunAll();
if (pvpAudit.Count != 21 * Enum.GetValues<XaiverPvpExercise>().Length || pvpAudit.Any(result => !result.Passed))
    throw new Exception("PvP synthetic audit failed: " + string.Join("; ", pvpAudit.Where(result => !result.Passed)));
Console.WriteLine($"PASS: {pvpAudit.Count} synthetic PvP scenarios; {pvpAudit.Count * XaiverPvpPracticeAudit.ReplaysPerScenario} independent executions.");
XaiverPveTargetPolicyTests.Run();
XaiverRangedAutoPolicyTests.Run();
XaiverMeleeLivePolicyTests.Run();
XaiverMonkLivePolicyTests.Run();
XaiverMonkRangedChakraTests.Run();
XaiverPositionalTests.Run();
XaiverSixMeleePositionalReplayTests.Run();
XaiverBossModProviderReloadTests.Run();
XaiverStockBmrActionHoldTests.Run();
XaiverBmrAnimationProviderTests.Run();
XaiverMitigationJournalTests.Run();
XaiverStandaloneGazeTests.Run();
XaiverDmuBossModMonitorTests.Run();
XaiverBmrDamageForecastTests.Run();
XaiverPositionalRouteReplayTests.Run();
XaiverEmbeddedEncounterHazardsTests.Run();
XaiverEncounterModuleTests.Run();
XaiverNativeRaidTests.Run();
XaiverStatusRegistryTests.Run();
XaiverNinjaTenChiJinTests.Run();
var phantomOpening = new XaiverNinjaOpeningGcdGate(true);
phantomOpening.Submitted(10, 10);
phantomOpening.Observe(10);
if (phantomOpening.Ready) throw new Exception("A rejected Ninja action must not unlock Phantom.");
phantomOpening.Submitted(10, 11);
phantomOpening.Observe(10);
phantomOpening.Observe(11);
phantomOpening.Observe(11);
if (phantomOpening.Ready) throw new Exception("One accepted Ninja GCD must not unlock Phantom.");
phantomOpening.Submitted(11, 12);
if (phantomOpening.Ready) throw new Exception("An unconfirmed second GCD must not unlock Phantom.");
phantomOpening.Observe(12);
if (!phantomOpening.Ready || !new XaiverNinjaOpeningGcdGate(false).Ready)
    throw new Exception("Two confirmed GCDs unlock Phantom; resumed combat is unaffected.");

XaiverCasterLivePolicyTests.Run();
XaiverCasterMovementTests.Run();
XaiverActionTraceTests.Run();
XaiverTimelinePlanTests.Run();
XaiverTimelineAutoHintTests.Run();
XaiverTimelineNoticeTests.Run();
XaiverUcobPldStAutoMitigationTests.Run();
XaiverUcobSheltronTests.Run();
XaiverUcobDrkMitigationTests.Run();
XaiverUcobGigaflareReferenceTests.Run();
XaiverUcobGigaflareTypedTests.Run();
XaiverUwuTypedRaidwideTests.Run();
XaiverTopTypedRaidwideTests.Run();
XaiverBuiltinPartyTimelineTests.Run();
XaiverUcobGoldenSoloTests.Run();
XaiverUcobTeamPlanTests.Run();
XaiverUcobP4LayeredTests.Run();
XaiverUcobDrkTeamBurstTests.Run();
XaiverTimelineBurstControlTests.Run();
XaiverSixtySecondBurstTests.Run();
XaiverLinkedCombatOverlayTests.Run();
XaiverTeachingPendingAndSixtyTests.Run();
XaiverVisualCountdownEvidenceTests.Run();
XaiverTimedMedicineTests.Run();
XaiverCooldownMedicineTests.Run();
XaiverDrkSaltStabilityTests.Run();
XaiverUcobSharedBusterTests.Run();
XaiverUcobP3DowntimeTests.Run();
XaiverUcobObservedRotationHoldTests.Run();
XaiverObservedEventDraftTests.Run();
XaiverUcobAuthoredDefenseTests.Run();
XaiverJobTimelineRowsTests.Run();
XaiverTankPullDefenseTests.Run();
XaiverBundledUcobConsentTests.Run();
XaiverMachinistTimelineGaugePreviewTests.Run();
XaiverTimelineRobustnessTests.Run();
XaiverTimelineDraftTests.Run();
var ffLink = XaiverFfLogsPublicClient.ParseLink("https://www.fflogs.com/reports/ZX91DgqnkdVahvW7#fight=1&type=casts");
if (ffLink != ("ZX91DgqnkdVahvW7", 1)) throw new Exception("FF Logs link parsed incorrectly");
foreach (var badLink in new[] { "https://evil.example/reports/ZX91DgqnkdVahvW7#fight=1", "http://www.fflogs.com/reports/ZX91DgqnkdVahvW7#fight=1", "https://www.fflogs.com/reports/ZX91DgqnkdVahvW7" })
{
    try { XaiverFfLogsPublicClient.ParseLink(badLink); throw new Exception("Unsafe or ambiguous link accepted"); }
    catch (FormatException) { }
}
XaiverUltimateTimelinesTests.Run();
XaiverUwuAnchorAuditTests.Run();
XaiverRaidBindingExecutionPolicyTests.Run();
XaiverLateUltimateProtectedBindingTests.Run();
XaiverTopRaidPreviewTests.Run();
XaiverTopLiveObservationTests.Run();
XaiverDsrRescueEvidenceTests.Run();
XaiverFfLogsPublicClientTests.Run();
XaiverJobOpenerDraftTests.Run();
XaiverPrOpenerTextTests.Run();
XaiverTimelineInspectionTests.Run();
XaiverCombatRecordFlowTests.Run();
XaiverCastSourceTests.Run();
XaiverDiagnosticsExportTests.Run();
XaiverTrainingHintTests.Run();
XaiverHealerLivePolicyTests.Run();
XaiverDispelTests.Run();
XaiverSkillSwitchTests.Run();
XaiverSemanticRotationTests.Run();
foreach (var healer in new[] { "WHM", "SCH", "AST", "SGE" })
{
    var observation = XaiverHealerDiagnostics.Inspect(healer, new double[] { 100, 50, 0 }, 60, 3, 3, 2000, 3000);
    if (observation.LivingMembers != 2 || observation.FallenMembers != 1 ||
        observation.MembersBelowThreshold != 1 || observation.MeanLivingHealth != 75 ||
        !observation.ResourceCapped || !observation.MpBelowReserve)
        throw new Exception("Healer observation regression: " + healer);
    var empty = XaiverHealerDiagnostics.Inspect(healer, Array.Empty<double>(), 60, 0, 3, 3000, 3000);
    if (empty.MeanLivingHealth != null || empty.ResourceCapped || empty.MpBelowReserve)
        throw new Exception("Empty healer snapshot regression: " + healer);
}

foreach (var melee in new[] { "MNK", "DRG", "NIN", "SAM", "RPR", "VPR" })
{
    var capped = XaiverMeleeDiagnostics.Inspect(melee, 100, 100, 0, 0, 4, 3);
    if (!capped.ResourceCapped || !capped.ComboExpired || !capped.BuffExpired ||
        !capped.TargetOutsideConfiguredRange)
        throw new Exception("Melee boundary regression: " + melee);
    var normal = XaiverMeleeDiagnostics.Inspect(melee, 50, 100, 10, 10, 3, 3);
    if (normal.ResourceCapped || normal.ComboExpired || normal.BuffExpired ||
        normal.TargetOutsideConfiguredRange)
        throw new Exception("Melee normal state regression: " + melee);
}

foreach (var caster in new[] { "BLM", "SMN", "RDM", "PCT" })
{
    var warning = XaiverCasterDiagnostics.Inspect(caster, 100, 100, 1000, 2000, true, 1, 0);
    if (!warning.ResourceCapped || !warning.MpBelowReserve ||
        !warning.MovingDuringCast || !warning.TimerExpired)
        throw new Exception("Caster boundary regression: " + caster);
    var normal = XaiverCasterDiagnostics.Inspect(caster, 50, 100, 2000, 2000, false, 1, 10);
    if (normal.ResourceCapped || normal.MpBelowReserve ||
        normal.MovingDuringCast || normal.TimerExpired)
        throw new Exception("Caster normal state regression: " + caster);
}
foreach (var invalidRoleInput in new Action[]
{
    () => XaiverHealerDiagnostics.Inspect("WHM", new[] { double.NaN }, 60, 0, 3, 0, 0),
    () => XaiverHealerDiagnostics.Inspect("SCH", new[] { 101.0 }, 60, 0, 3, 0, 0),
    () => XaiverHealerDiagnostics.Inspect("AST", Array.Empty<double>(), 60, 4, 3, 0, 0),
    () => XaiverHealerDiagnostics.Inspect("SGE", Array.Empty<double>(), 60, 0, 3, -1, 0),
    () => XaiverMeleeDiagnostics.Inspect("MNK", double.NaN, 100, 0, 0, 0, 3),
    () => XaiverMeleeDiagnostics.Inspect("DRG", 101, 100, 0, 0, 0, 3),
    () => XaiverMeleeDiagnostics.Inspect("NIN", 0, 100, 0, 0, 0, 0),
    () => XaiverCasterDiagnostics.Inspect("BLM", 0, 100, -1, 0, false, 0, 0),
    () => XaiverCasterDiagnostics.Inspect("SMN", 0, 100, 0, 0, false, double.PositiveInfinity, 0),
    () => XaiverCasterDiagnostics.Inspect("RDM", 101, 100, 0, 0, false, 0, 0),
    () => XaiverCasterDiagnostics.Inspect("PCT", 0, 100, 0, 0, false, 0, -1)
})
{
    var rejected = false;
    try { invalidRoleInput(); }
    catch (ArgumentException) { rejected = true; }
    if (!rejected) throw new Exception("Invalid role diagnostic input was accepted.");
}
XaiverRangedDiagnosticsTests.Run();
foreach (var tank in new[] { "PLD", "WAR", "DRK", "GNB" })
{
    if (XaiverTankDiagnostics.Inspect(tank, 100, 100, 0, 2, 1000, 2000).Count != 4 ||
        XaiverTankDiagnostics.Inspect(tank, 50, 100, 100, 1, 2000, 2000).Count != 0)
        throw new Exception($"Tank diagnostic regression: {tank}");
}
foreach (var invalidTankInput in new Action[]
{
    () => XaiverTankDiagnostics.Inspect("MCH", 0, 100, 100, 0),
    () => XaiverTankDiagnostics.Inspect("PLD", 101, 100, 100, 0),
    () => XaiverTankDiagnostics.Inspect("WAR", 0, 100, double.NaN, 0),
    () => XaiverTankDiagnostics.Inspect("DRK", 0, 100, 100, 0, 1000),
    () => XaiverTankDiagnostics.Inspect("GNB", 0, 100, 100, -1)
})
{
    var rejected = false;
    try { invalidTankInput(); }
    catch (ArgumentException) { rejected = true; }
    if (!rejected) throw new Exception("Invalid tank diagnostic input was accepted.");
}
XaiverMachinistResourceLedgerTests.Run();
XaiverMachinistCooldownLedgerTests.Run();

var snapshot = new CombatSnapshot(
    DateTimeOffset.UnixEpoch, "TEST", true, 0,
    new Dictionary<uint, ActionSnapshot>
    {
        [100] = new(100, true, true, 0, 1, 1, false),
        [200] = new(200, true, false, 0, 0, 1, true)
    }, new HashSet<uint>(), new HashSet<uint>());

var pipeline = new ResolverPipeline(new IResolver[]
{
    new UsableActionResolver("low-priority", 10, 100, "fallback action"),
    new UsableActionResolver("high-priority", 100, 200, "unusable action"),
    new UsableActionResolver("primary", 50, 100, "primary action")
});
var evaluation = pipeline.EvaluateDetailed(new RotationContext(snapshot, new Dictionary<string, bool>()));
var decision = evaluation.Decision;
if (evaluation.Trace.Count != 2 || evaluation.Trace[0].Matched || evaluation.Trace[0].Accepted || !evaluation.Trace[1].Matched || !evaluation.Trace[1].Accepted)
    throw new Exception("Resolver trace did not record the unavailable high-priority action as a non-match.");
if (decision.ActionId != 100 || decision.Resolver != "primary")
    throw new Exception($"Unexpected decision: {decision}");

var invalidSnapshotEvaluation = pipeline.EvaluateDetailed(new RotationContext(
    snapshot with { GlobalCooldownRemainingSeconds = double.NaN },
    new Dictionary<string, bool>()));
if (invalidSnapshotEvaluation.Decision.Kind != DecisionKind.NoAction ||
    invalidSnapshotEvaluation.Trace.Count != 1 ||
    invalidSnapshotEvaluation.Trace[0].Resolver != "snapshot-validation")
    throw new Exception("Resolver pipeline did not reject an invalid snapshot before invoking resolvers.");


var gcdBlockedSnapshot = snapshot with
{
    GlobalCooldownRemainingSeconds = 1.5,
    Actions = new Dictionary<uint, ActionSnapshot>
    {
        [300] = new(300, true, true, 0, 1, 1, true),
        [301] = new(301, true, true, 0, 1, 1, false)
    }
};
var gcdBlockedPipeline = new ResolverPipeline(new IResolver[]
{
    new UsableActionResolver("gcd-action", 100, 300, "GCD action"),
    new UsableActionResolver("off-gcd-action", 50, 301, "oGCD action")
});
var gcdBlockedEvaluation = gcdBlockedPipeline.EvaluateDetailed(
    new RotationContext(gcdBlockedSnapshot, new Dictionary<string, bool>()));
if (gcdBlockedEvaluation.Decision.ActionId != 301 ||
    gcdBlockedEvaluation.Trace.Count != 2 ||
    gcdBlockedEvaluation.Trace[0].Accepted ||
    !gcdBlockedEvaluation.Trace[0].Reason.Contains("Global cooldown", StringComparison.Ordinal))
    throw new Exception("Resolver pipeline did not reject a blocked GCD action and fall through to an available oGCD action.");

var noChargesSnapshot = snapshot with
{
    Actions = new Dictionary<uint, ActionSnapshot>
    {
        [400] = new(400, true, true, 0, 0, 2, false),
        [401] = new(401, true, true, 0, 1, 1, false)
    }
};
var noChargesPipeline = new ResolverPipeline(new IResolver[]
{
    new UsableActionResolver("empty-charge-action", 100, 400, "empty charges"),
    new UsableActionResolver("fallback-action", 50, 401, "fallback")
});
var noChargesEvaluation = noChargesPipeline.EvaluateDetailed(
    new RotationContext(noChargesSnapshot, new Dictionary<string, bool>()));
if (noChargesEvaluation.Decision.ActionId != 401 ||
    noChargesEvaluation.Trace[0].Accepted ||
    !noChargesEvaluation.Trace[0].Reason.Contains("remaining charges", StringComparison.Ordinal))
    throw new Exception("Resolver pipeline did not reject an action with zero remaining charges.");


var clock = new VirtualClock();
clock.Advance(TimeSpan.FromSeconds(2));
if (clock.Now != DateTimeOffset.UnixEpoch.AddSeconds(2))
    throw new Exception("Virtual clock did not advance deterministically.");

var simulationClock = new VirtualClock();
var simulationState = new SimulationState();
simulationState.RegisterAction(new SimulatedActionState(500, 2, 2, TimeSpan.FromSeconds(10)));
var simulator = new SimulationEngine(simulationClock, simulationState);
if (!simulator.TryUseAction(500) || !simulator.TryUseAction(500) || simulator.TryUseAction(500))
    throw new Exception("Action charge consumption did not enforce available charges.");
simulator.AdvanceTo(DateTimeOffset.UnixEpoch.AddSeconds(10));
if (simulationState.Actions[500].CurrentCharges != 1)
    throw new Exception("First action charge did not recover sequentially.");
simulator.AdvanceTo(DateTimeOffset.UnixEpoch.AddSeconds(20));
if (simulationState.Actions[500].CurrentCharges != 2)
    throw new Exception("Second action charge did not recover sequentially.");

var statusClock = new VirtualClock();
var statusState = new SimulationState();
var statusSimulator = new SimulationEngine(statusClock, statusState);
statusSimulator.SetGlobalCooldown(DateTimeOffset.UnixEpoch.AddSeconds(4));
if (statusState.IsGlobalCooldownReady(DateTimeOffset.UnixEpoch.AddSeconds(3)))
    throw new Exception("Global cooldown became ready too early.");
if (!statusState.IsGlobalCooldownReady(DateTimeOffset.UnixEpoch.AddSeconds(4)))
    throw new Exception("Global cooldown did not become ready at its scheduled time.");
statusSimulator.ApplyStatus(900, 1, DateTimeOffset.UnixEpoch.AddSeconds(5));
statusSimulator.AdvanceTo(DateTimeOffset.UnixEpoch.AddSeconds(2));
statusSimulator.ApplyStatus(900, 2, DateTimeOffset.UnixEpoch.AddSeconds(8));
statusSimulator.AdvanceTo(DateTimeOffset.UnixEpoch.AddSeconds(5));
if (!statusState.Statuses.TryGetValue(900, out var refreshed) || refreshed.Stacks != 2)
    throw new Exception("A stale expiration event removed a refreshed status.");
statusSimulator.AdvanceTo(DateTimeOffset.UnixEpoch.AddSeconds(8));
if (statusState.Statuses.ContainsKey(900))
    throw new Exception("Refreshed status did not expire at its latest expiry time.");

var arena = new ArenaBounds(0, 0, 10, 10);
var hazard = new CircleShape(new Vec2(5, 5), 2);
if (!hazard.Contains(new Vec2(5, 5)) || hazard.Contains(new Vec2(1, 1)))
    throw new Exception("Circle geometry containment is incorrect.");
var donut = new DonutShape(new Vec2(5, 5), 1, 3);
if (donut.Contains(new Vec2(5, 5)) || !donut.Contains(new Vec2(7, 5)))
    throw new Exception("Donut geometry containment is incorrect.");
var cone = new ConeShape(new Vec2(0, 0), 0, Math.PI / 4, 5);
if (!cone.Contains(new Vec2(3, 0)) || cone.Contains(new Vec2(0, 3)))
    throw new Exception("Cone geometry containment is incorrect.");
var polygon = new PolygonShape(new[] { new Vec2(1, 1), new Vec2(4, 1), new Vec2(4, 4), new Vec2(1, 4) });
if (!polygon.Contains(new Vec2(2, 2)) || polygon.Contains(new Vec2(5, 5)))
    throw new Exception("Polygon geometry containment is incorrect.");
var safePoint = new SafeZonePlanner().FindBestPoint(arena, new[] { hazard }, 1);
if (safePoint is null || hazard.Contains(safePoint.Position) || !arena.Contains(safePoint.Position))
    throw new Exception("Safe-zone planner did not find a valid point.");
var path = new GridPathPlanner().FindPath(new Vec2(1, 5), new Vec2(9, 5), arena, new[] { hazard }, 1);
if (path is null || path.Count < 2 || path.Any(hazard.Contains))
    throw new Exception("Grid path preview failed to route around a synthetic hazard.");
if (new GridPathPlanner().FindPath(new Vec2(-1, 5), new Vec2(9, 5), arena, Array.Empty<IShape2D>(), 1) is not null)
    throw new Exception("Path planner accepted a start point outside the arena.");

var manifest = new ExtensionManifest(1, "sample.rotation-helper", "Sample Helper", "1.2.3",
    "plugins/Sample.Helper.dll", "MIT", new string('A', 64),
    new[] { "read-combat-snapshot", "read-timeline" }, "https://example.org/source");
if (!ExtensionManifestValidator.Validate(manifest).IsValid)
    throw new Exception("Valid extension manifest was rejected.");
if (!ExtensionManifestValidator.Validate(manifest with { Id = "x" }).IsValid)
    throw new Exception("A valid single-character extension identifier was rejected.");

var unsafeManifest = manifest with { EntryAssembly = "../outside.dll", Permissions = new[] { "live-game-control" } };
var unsafeResult = ExtensionManifestValidator.Validate(unsafeManifest);
if (unsafeResult.IsValid || unsafeResult.Errors.Count < 2)
    throw new Exception("Unsafe extension path or permission was accepted.");
var extensionRoot = Path.Combine(Path.GetTempPath(), "xaiver-extension-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(extensionRoot, "plugins"));
try
{
    var artifactBytes = System.Text.Encoding.UTF8.GetBytes("synthetic extension artifact");
    var artifactPath = Path.Combine(extensionRoot, "plugins", "Sample.Helper.dll");
    File.WriteAllBytes(artifactPath, artifactBytes);
    var artifactHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(artifactBytes));
    var artifactManifest = manifest with { Sha256 = artifactHash };
    var artifactCheck = ExtensionArtifactVerifier.Verify(
        extensionRoot, artifactManifest, new HashSet<string>(StringComparer.Ordinal) { "MIT", "BSD-3-Clause" });
    if (!artifactCheck.IsValid || artifactCheck.ActualSha256 != artifactHash)
        throw new Exception("Valid local extension artifact failed hash/license verification.");
    var tamperedCheck = ExtensionArtifactVerifier.Verify(
        extensionRoot, artifactManifest with { Sha256 = new string('0', 64) },
        new HashSet<string>(StringComparer.Ordinal) { "MIT" });
    if (tamperedCheck.IsValid || !tamperedCheck.Errors.Any(error => error.Contains("SHA-256", StringComparison.Ordinal)))
        throw new Exception("Extension artifact hash mismatch was not rejected.");
    var incompatibleLicense = ExtensionArtifactVerifier.Verify(
        extensionRoot, artifactManifest,
        new HashSet<string>(StringComparer.Ordinal) { "Apache-2.0" });
    if (incompatibleLicense.IsValid)
        throw new Exception("Extension license outside the caller's compatibility policy was accepted.");
}
finally
{
    Directory.Delete(extensionRoot, recursive: true);
}



var timelineJson = """
{
  "schemaVersion": 1,
  "title": "Deterministic test",
  "durationSeconds": 10,
  "events": [
    { "id": "boss-cast", "name": "Boss cast", "startSeconds": 1, "durationSeconds": 2, "category": "boss" },
    { "id": "mitigation", "name": "Use mitigation", "startSeconds": 3, "durationSeconds": 1, "category": "mitigation" }
  ]
}
""";
var timeline = TimelineScenarioLoader.Parse(timelineJson);
var timelineStart = DateTimeOffset.UnixEpoch;
var timelineReport = TimelineScenarioRunner.Run(timeline, timelineStart);
if (timelineReport.Count != 4)
    throw new Exception("Timeline orchestration did not emit start and end boundaries.");
if (timelineReport[0].EventId != "boss-cast" || !timelineReport[0].IsStart ||
    timelineReport[1].EventId != "mitigation" || !timelineReport[1].IsStart ||
    timelineReport[2].EventId != "boss-cast" || timelineReport[2].IsStart)
    throw new Exception("Timeline boundaries were not ordered deterministically (starts must precede ends at equal time).");
if (timelineReport[2].At != timelineStart.AddSeconds(3) ||
    timelineReport[3].At != timelineStart.AddSeconds(4))
    throw new Exception("Timeline occurrence timestamps are incorrect.");

var duplicateTimelineJson = timelineJson.Replace(
    "\"id\": \"mitigation\"", "\"id\": \"boss-cast\"");
try
{
    TimelineScenarioLoader.Parse(duplicateTimelineJson);
    throw new Exception("Timeline parser accepted duplicate event ids.");
}
catch (FormatException) { }

var outOfBoundsTimelineJson = timelineJson.Replace(
    "\"durationSeconds\": 10", "\"durationSeconds\": 2");
try
{
    TimelineScenarioLoader.Parse(outOfBoundsTimelineJson);
    throw new Exception("Timeline parser accepted an event beyond the timeline duration.");
}
catch (FormatException) { }


var scenarioReport = TimelineScenarioReporter.Create(timeline, timelineStart);
if (scenarioReport.EventCount != 2 || scenarioReport.OccurrenceCount != 4 ||
    scenarioReport.Categories.Count != 2 || scenarioReport.EndAt != timelineStart.AddSeconds(10))
    throw new Exception("Timeline report summary is incorrect.");
var reportJson = TimelineScenarioReporter.ToJson(scenarioReport);
if (!reportJson.Contains("\"ScenarioTitle\": \"Deterministic test\"", StringComparison.Ordinal))
    throw new Exception("Timeline JSON report did not include its scenario metadata.");
var reportCsv = TimelineScenarioReporter.ToCsv(scenarioReport);
if (!reportCsv.StartsWith("timestamp,event_id,event_name,category,boundary", StringComparison.Ordinal) ||
    !reportCsv.Contains("\"Boss cast\"", StringComparison.Ordinal) ||
    !reportCsv.Contains("\"start\"", StringComparison.Ordinal) ||
    !reportCsv.Contains("\"end\"", StringComparison.Ordinal))
    throw new Exception("Timeline CSV report is missing expected fields or boundaries.");


var integratedClock = new VirtualClock();
var integratedState = new SimulationState();
integratedState.RegisterAction(new SimulatedActionState(700, 1, 1, TimeSpan.FromSeconds(20)));
var integratedEngine = new SimulationEngine(integratedClock, integratedState);
var integratedResult = TimelineSimulationOrchestrator.Run(
    timeline,
    new[]
    {
        new TimelineEffectBinding("boss-cast", TimelineEffectKind.ApplyStatus, 990, 2),
        new TimelineEffectBinding("mitigation", TimelineEffectKind.UseAction, 700)
    },
    integratedEngine,
    timelineStart);
if (integratedResult.AppliedEffects != 2 || integratedResult.RejectedEffects != 0 ||
    integratedResult.Trace.Count != 4 || integratedResult.FinalState.ActionCharges[700] != 0)
    throw new Exception("Timeline effects were not applied to the offline simulation deterministically.");
if (integratedResult.Trace[0].Outcome != "status-applied" ||
    integratedResult.Trace[1].Outcome != "action-used" ||
    integratedResult.Trace[2].After.StatusStacks.ContainsKey(990) ||
    integratedResult.FinishedAt != timelineStart.AddSeconds(10))
    throw new Exception("Timeline integration trace or status expiry is incorrect.");


var simulationJson = TimelineSimulationReportExporter.ToJson(integratedResult);
if (!simulationJson.Contains("\"action-used\"", StringComparison.Ordinal) ||
    !simulationJson.Contains("\"ActionCharges\"", StringComparison.Ordinal) ||
    !simulationJson.Contains("\"StatusStacks\"", StringComparison.Ordinal))
    throw new Exception("Timeline simulation JSON export omitted outcomes or state snapshots.");
var simulationCsv = TimelineSimulationReportExporter.ToCsv(integratedResult);
if (!simulationCsv.StartsWith("timestamp,event_id,event_name,category,boundary,outcome,", StringComparison.Ordinal) ||
    !simulationCsv.Contains("\"action-used\"", StringComparison.Ordinal) ||
    !simulationCsv.Contains("990", StringComparison.Ordinal) ||
    !simulationCsv.Contains("action_charges_before", StringComparison.Ordinal))
    throw new Exception("Timeline simulation CSV export omitted state-diff columns or values.");

var exhaustedClock = new VirtualClock();
var exhaustedState = new SimulationState();
exhaustedState.RegisterAction(new SimulatedActionState(701, 1, 0, TimeSpan.FromSeconds(5)));
var exhaustedEngine = new SimulationEngine(exhaustedClock, exhaustedState);
var rejectedResult = TimelineSimulationOrchestrator.Run(
    timeline,
    new[] { new TimelineEffectBinding("mitigation", TimelineEffectKind.UseAction, 701) },
    exhaustedEngine,
    timelineStart);
if (rejectedResult.RejectedEffects != 1 ||
    !rejectedResult.Trace.Any(item => item.Outcome == "action-rejected"))
    throw new Exception("Unavailable action use was not recorded as a rejected simulation effect.");

var multiEffectEngine = new SimulationEngine(new VirtualClock(), new SimulationState());
var multiEffectResult = TimelineSimulationOrchestrator.Run(
    timeline,
    new[]
    {
        new TimelineEffectBinding("boss-cast", TimelineEffectKind.ApplyStatus, 991, 2),
        new TimelineEffectBinding("boss-cast", TimelineEffectKind.SetGlobalCooldown)
    },
    multiEffectEngine,
    timelineStart);
if (multiEffectResult.AppliedEffects != 2 ||
    multiEffectResult.Trace[0].Outcome != "status-applied;global-cooldown-set" ||
    multiEffectResult.Trace[0].After.StatusStacks[991] != 2 ||
    multiEffectResult.Trace[0].After.GlobalCooldownReadyAt != timelineStart.AddSeconds(3))
    throw new Exception("Multiple effects on one timeline event did not execute in declared order.");

Console.WriteLine("PASS: timeline JSON validation and deterministic start/end orchestration.");



var gcdClock = new VirtualClock();
var gcdState = new SimulationState();
var gcdEngine = new SimulationEngine(gcdClock, gcdState);
var gcdResult = TimelineSimulationOrchestrator.Run(
    timeline,
    new[] { new TimelineEffectBinding("boss-cast", TimelineEffectKind.SetGlobalCooldown) },
    gcdEngine,
    timelineStart);
if (gcdResult.AppliedEffects != 1 ||
    gcdResult.Trace[0].Outcome != "global-cooldown-set" ||
    !gcdResult.Trace[2].After.IsGlobalCooldownReady)
    throw new Exception("Timeline global-cooldown binding did not become ready at the event boundary.");

try
{
    TimelineSimulationOrchestrator.Run(
        timeline,
        new[] { new TimelineEffectBinding("missing-event", TimelineEffectKind.UseAction, 700) },
        new SimulationEngine(new VirtualClock(), new SimulationState()),
        timelineStart);
    throw new Exception("Timeline orchestrator accepted a binding for an unknown event.");
}
catch (ArgumentException) { }

try
{
    TimelineSimulationOrchestrator.Run(
        timeline,
        new[] { new TimelineEffectBinding("mitigation", TimelineEffectKind.UseAction, 0) },
        new SimulationEngine(new VirtualClock(), new SimulationState()),
        timelineStart);
    throw new Exception("Timeline orchestrator accepted a zero action id.");
}
catch (ArgumentOutOfRangeException) { }

var movingHazard = new MovingCircleHazard(
    new Vec2(2, 5), new Vec2(1, 0), 1, DateTimeOffset.UnixEpoch);
var movingNow = movingHazard.At(DateTimeOffset.UnixEpoch);
var movingLater = movingHazard.At(DateTimeOffset.UnixEpoch.AddSeconds(3));
if (!movingNow.Contains(new Vec2(2, 5)) || !movingLater.Contains(new Vec2(5, 5)) ||
    movingLater.Contains(new Vec2(2, 5)))
    throw new Exception("Moving hazard prediction did not translate the circle at the requested time.");
var piecewiseHazard = new PiecewiseLinearCircleHazard(
    new[]
    {
        new HazardWaypoint(DateTimeOffset.UnixEpoch, new Vec2(0, 0)),
        new HazardWaypoint(DateTimeOffset.UnixEpoch.AddSeconds(2), new Vec2(4, 0)),
        new HazardWaypoint(DateTimeOffset.UnixEpoch.AddSeconds(4), new Vec2(4, 4))
    }, 0.5);
if (piecewiseHazard.At(DateTimeOffset.UnixEpoch.AddSeconds(1)).Center != new Vec2(2, 0) ||
    piecewiseHazard.At(DateTimeOffset.UnixEpoch.AddSeconds(3)).Center != new Vec2(4, 2) ||
    piecewiseHazard.At(DateTimeOffset.UnixEpoch.AddSeconds(8)).Center != new Vec2(4, 4))
    throw new Exception("Piecewise-linear hazard interpolation or endpoint behavior is incorrect.");
var piecewiseSafe = new MovingHazardPlanner().FindBestPoint(
    new ArenaBounds(-2, -2, 6, 6), new IMovingCircleHazard[] { piecewiseHazard },
    DateTimeOffset.UnixEpoch.AddSeconds(3), 1);
if (piecewiseSafe is null || piecewiseHazard.At(DateTimeOffset.UnixEpoch.AddSeconds(3)).Contains(piecewiseSafe.Position))
    throw new Exception("Safe-zone planner did not evaluate the piecewise hazard at the requested time.");
try
{
    _ = new PiecewiseLinearCircleHazard(
        new[]
        {
            new HazardWaypoint(DateTimeOffset.UnixEpoch, new Vec2(0, 0)),
            new HazardWaypoint(DateTimeOffset.UnixEpoch, new Vec2(1, 0))
        }, 1);
    throw new Exception("Piecewise hazard accepted duplicate waypoint timestamps.");
}
catch (ArgumentException) { }

var futureSafePoint = new MovingHazardPlanner().FindBestPoint(
    new ArenaBounds(0, 0, 10, 10), new[] { movingHazard },
    DateTimeOffset.UnixEpoch.AddSeconds(3), 1);
if (futureSafePoint is null || movingLater.Contains(futureSafePoint.Position))
    throw new Exception("Moving hazard planner selected a point inside a predicted future hazard.");
var temporalPlanner = new TimeExpandedPathPlanner();
var temporalBounds = new ArenaBounds(0, 0, 10, 4);
var initiallyOccupiedPath = temporalPlanner.FindPath(
    new Vec2(1, 2), new Vec2(9, 2), temporalBounds,
    Array.Empty<IShape2D>(),
    new[] { new MovingCircleHazard(new Vec2(1, 2), new Vec2(0, 0), 0.75, DateTimeOffset.UnixEpoch) },
    DateTimeOffset.UnixEpoch, 1, TimeSpan.FromSeconds(1), 12);
if (initiallyOccupiedPath is not null)
    throw new Exception("Time-expanded planner accepted a start point already inside a moving hazard.");

var piecewiseTemporalPath = temporalPlanner.FindPath(
    new Vec2(1, 2), new Vec2(9, 2), temporalBounds,
    Array.Empty<IShape2D>(), new IMovingCircleHazard[] { piecewiseHazard },
    DateTimeOffset.UnixEpoch, 1, TimeSpan.FromSeconds(1), 12);
if (piecewiseTemporalPath is null || piecewiseTemporalPath[^1] != new Vec2(9, 2))
    throw new Exception("Time-expanded route planner did not accept a piecewise-linear hazard trajectory.");
var crossingHazard = new MovingCircleHazard(
    new Vec2(5, 0), new Vec2(0, 1), 0.65, DateTimeOffset.UnixEpoch);
var temporalPath = temporalPlanner.FindPath(
    new Vec2(1, 2), new Vec2(9, 2), temporalBounds,
    Array.Empty<IShape2D>(), new[] { crossingHazard },
    DateTimeOffset.UnixEpoch, 1, TimeSpan.FromSeconds(1), 12);
if (temporalPath is null || temporalPath.Count < 2 ||
    temporalPath[0] != new Vec2(1, 2) || temporalPath[^1] != new Vec2(9, 2))
    throw new Exception("Time-expanded planner failed to find a route around a crossing moving hazard.");
var blockedTemporalPath = temporalPlanner.FindPath(
    new Vec2(1, 2), new Vec2(9, 2), temporalBounds,
    Array.Empty<IShape2D>(),
    new[] { new MovingCircleHazard(new Vec2(5, 2), new Vec2(0, 0), 20, DateTimeOffset.UnixEpoch) },
    DateTimeOffset.UnixEpoch, 1, TimeSpan.FromSeconds(1), 12);
if (blockedTemporalPath is not null)
    throw new Exception("Time-expanded planner crossed a hazard that covers the entire arena.");
try
{
    temporalPlanner.FindPath(new Vec2(1, 2), new Vec2(9, 2), temporalBounds,
        Array.Empty<IShape2D>(), Array.Empty<MovingCircleHazard>(),
        DateTimeOffset.UnixEpoch, 1, TimeSpan.Zero, 12);
    throw new Exception("Time-expanded planner accepted a zero time step.");
}
catch (ArgumentOutOfRangeException) { }


Console.WriteLine("PASS: resolver trace, deterministic simulation, timeline orchestration, spatial geometry/path preview/moving hazards, and extension manifest validation.");

XaiverAcrFoundationTests.Run();
XaiverSnapshotSourceContractTests.Run();
XaiverProfileDocumentTests.Run();
