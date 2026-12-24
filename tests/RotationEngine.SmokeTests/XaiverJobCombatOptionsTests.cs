using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverJobCombatOptionsTests
{
    internal static void Run()
    {
        const XaiverJobCombatOption all = XaiverJobCombatOption.HoldBurst |
            XaiverJobCombatOption.AllowInterrupt | XaiverJobCombatOption.AllowSelfProtection;
        const XaiverJobCombatOption utilities = XaiverJobCombatOption.AllowInterrupt | XaiverJobCombatOption.AllowSelfProtection;
        var toggleOff = XaiverJobCombatOptions.ToggleQuickOption(34, utilities, XaiverJobCombatOption.HoldBurst);
        Check(toggleOff == all &&
            XaiverJobCombatOptions.ToggleQuickOption(34, toggleOff, XaiverJobCombatOption.HoldBurst) == utilities &&
            XaiverJobCombatOptions.ToggleQuickOption(19, utilities, XaiverJobCombatOption.HoldBurst) == all &&
            XaiverJobCombatOptions.ToggleQuickOption(36, utilities, XaiverJobCombatOption.HoldBurst) == utilities,
            "One-button burst toggle changes only the supported current job's burst flag; toggling twice restores it.");
        Check(XaiverJobCombatOptions.SetBurstEnabled(34, utilities, false) == all &&
            XaiverJobCombatOptions.SetBurstEnabled(23, all, true) == utilities &&
            XaiverJobCombatOptions.SetBurstEnabled(34, all, false) == all &&
            XaiverJobCombatOptions.SetBurstEnabled(19, utilities, false) == all &&
            XaiverJobCombatOptions.SetBurstEnabled(36, utilities, false) == utilities,
            "Explicit 120s burst macros must be idempotent, preserve other options, and ignore unsupported jobs.");
        var expectedBurstRows = new Dictionary<uint, uint[]>
        {
            [19] = [], [21] = [], [32] = [16472], [37] = [],
            [24] = [136], [28] = [7436], [33] = [16552], [40] = [],
            [20] = [7396], [22] = [96, 3557], [30] = [2248, 36957, 7403, 16489],
            [34] = [16482], [39] = [24405], [41] = [34647],
            [23] = [101, 107, 118, 25785], [31] = [2878, 7414], [38] = [15998, 16011],
            [25] = [3573, 25796], [27] = [25801], [35] = [7520], [42] = [34675],
        };
        Check(XaiverRoleLab.Jobs.Count == expectedBurstRows.Count, "Fixture must cover every supported PvE job");
        foreach (var job in XaiverRoleLab.Jobs)
        {
            var supports = XaiverJobCombatOptions.Supported(job.Row);
            var actions = expectedBurstRows[job.Row];
            var expected = XaiverJobCombatOption.HoldBurst;
            Check(XaiverJobCombatOptions.BurstActionRows(job.Row).SequenceEqual(actions), $"Incorrect burst actions for {job.Code}");
            if (job.Role is "Tank" or "Physical ranged" or "Melee") expected |= XaiverJobCombatOption.AllowInterrupt;
            if (job.Role is "Melee" or "Physical ranged") expected |= XaiverJobCombatOption.AllowSelfProtection;
            Check(supports == expected, $"Unexpected coverage for {job.Code}");
            Check(XaiverJobCombatOptions.Selected(job.Row, null) == XaiverJobCombatOption.None, "Legacy settings must preserve behavior");
            Check(XaiverJobCombatOptions.Selected(job.Row, new Dictionary<uint, XaiverJobCombatOption>
                { [job.Row] = all | (XaiverJobCombatOption)128 }) == expected, "Unknown and unsupported settings must be masked");
            var tooltip = XaiverJobBurstTooltip.Describe(job.Row, 100, name => name);
            if (actions.Length == 0)
                Check(tooltip.Contains("60 秒", StringComparison.Ordinal) &&
                    tooltip.Contains("120 秒配對用藥", StringComparison.Ordinal), $"No independent 120 starter job {job.Code} must explain its paired medicine switch");
            else
            {
                Check(tooltip.Contains("暗：不自動開上述技能", StringComparison.Ordinal),
                    $"Missing active/inactive explanation for {job.Code}");
                foreach (var action in actions)
                    Check(tooltip.Contains(XaiverPveActionIdentity.Key(action)!, StringComparison.Ordinal),
                        $"Tooltip missing controlled row {action} for {job.Code}");
            }
            foreach (var row in XaiverJobCombatOptions.BurstActionRows(job.Row))
            {
                Check(XaiverPveActionIdentity.Key(row) is not null, $"Unverified action row {row}");
                Check(XaiverJobCombatOptions.HoldsBurst(job.Row, all, row), $"Unwired burst row {row}");
                Check(!XaiverJobCombatOptions.HoldsBurst(job.Row, default, row), $"Default held row {row}");
                Check(!XaiverJobCombatOptions.HoldsBurst(0, all, row), $"Invalid job held row {row}");
            }
        }

        var stored = new Dictionary<uint, XaiverJobCombatOption> { [31] = all };
        Check(XaiverJobCombatOptions.Selected(31, stored) == all && XaiverJobCombatOptions.Selected(23, stored) == 0,
            "One job must not inherit another job's choices");
        Check(XaiverJobCombatOptions.HoldsBurst(30, all, 2248, 36957), "Upgraded Dokumori must be held");
        foreach (var (job, row) in new (uint Job, uint Row)[]
        {
            (19, 20), (21, 7389), (37, 16138), (37, 16164), (40, 37033),
            (20, 7395), (22, 85), (30, 2258), (30, 36958), (35, 7521),
        })
            Check(!XaiverJobCombatOptions.HoldsBurst(job, all, row), $"Regular action {row} for {job} must not be held.");
        Check(XaiverJobCombatOptions.HoldsBurst(25, all, 158, level: 83) &&
              !XaiverJobCombatOptions.HoldsBurst(25, all, 158, level: 84) &&
              XaiverJobCombatOptions.HoldsBurst(34, all, 7496, level: 70) &&
              XaiverJobCombatOptions.HoldsBurst(34, all, 16481, level: 93) &&
              !XaiverJobCombatOptions.HoldsBurst(34, all, 16481, level: 94),
            "Cooldown traits must change what the burst switch holds when synced");
        Check(XaiverJobCombatOptions.HoldsBurst(42, all, 35349, 34675), "Starry Muse native button morph must be held");
        Check(!XaiverJobCombatOptions.HoldsBurst(30, all, 7403, 36961) &&
              !XaiverJobCombatOptions.HoldsBurst(31, all, 7414, 36982) &&
              !XaiverJobCombatOptions.HoldsBurst(21, all, 7389, 36924) &&
              !XaiverJobCombatOptions.HoldsBurst(38, all, 15998, 33218) &&
              !XaiverJobCombatOptions.HoldsBurst(23, all, 25785, 36977), "Existing burst follow-ups must still be allowed");
        Check(!XaiverJobCombatOptions.HoldsBurst(24, all, 120) &&
              !XaiverJobCombatOptions.HoldsBurst(19, all, 28), "Healing and stance must not be held");

        Check(XaiverJobBurstTooltip.Describe(34, 93, name => name).Contains("Hissatsu: Senei", StringComparison.Ordinal) &&
            !XaiverJobBurstTooltip.Describe(34, 94, name => name).Contains("Hissatsu: Senei", StringComparison.Ordinal),
            "Samurai tooltip must follow the actual level-synced cooldown mapping");
        Check(XaiverJobBurstTooltip.Describe(25, 83, name => name).Contains("Manafont", StringComparison.Ordinal) &&
            !XaiverJobBurstTooltip.Describe(25, 84, name => name).Contains("Manafont", StringComparison.Ordinal),
            "Black Mage tooltip must follow the actual level-synced cooldown mapping");

        Check(XaiverJobBurstTooltip.Describe(39, 20, name => name, _ => false)
                .Contains("目前等級尚無", StringComparison.Ordinal) &&
            XaiverJobBurstTooltip.Describe(31, 50, name => name, row => row == 2878)
                .Contains("Wildfire", StringComparison.Ordinal) &&
            !XaiverJobBurstTooltip.Describe(31, 50, name => name, row => row == 2878)
                .Contains("Barrel Stabilizer", StringComparison.Ordinal),
            "Tooltips must not list skills that the current level cannot learn.");

        var quickJob = 31u; // Machinist supports all three controls.
        var hold = XaiverJobCombatOption.HoldBurst;
        var interrupt = XaiverJobCombatOption.AllowInterrupt;
        var protect = XaiverJobCombatOption.AllowSelfProtection;
        var options = XaiverJobCombatOption.None;
        Check(XaiverJobCombatOptions.QuickToggleEnabled(quickJob, options, hold) &&
            !XaiverJobCombatOptions.QuickToggleEnabled(quickJob, options, interrupt) &&
            !XaiverJobCombatOptions.QuickToggleEnabled(quickJob, options, protect),
            "Quick options must show existing default behavior: burst on, utilities off.");
        options = XaiverJobCombatOptions.ToggleQuickOption(quickJob, options, interrupt);
        options = XaiverJobCombatOptions.ToggleQuickOption(quickJob, options, protect);
        options = XaiverJobCombatOptions.ToggleQuickOption(quickJob, options, hold);
        Check(options == all && !XaiverJobCombatOptions.QuickToggleEnabled(quickJob, options, hold) &&
            XaiverJobCombatOptions.QuickToggleEnabled(quickJob, options, interrupt) &&
            XaiverJobCombatOptions.QuickToggleEnabled(quickJob, options, protect),
            "Individual clicks must preserve the other saved controls and invert only the burst flag.");
        Check(XaiverJobCombatOptions.ToggleQuickOption(quickJob, options, hold) == (interrupt | protect) &&
            XaiverJobCombatOptions.ToggleQuickOption(24, hold, protect) == hold &&
            XaiverJobCombatOptions.ToggleQuickOption(quickJob, options, interrupt | protect) == options &&
            !XaiverJobCombatOptions.QuickToggleEnabled(0, default, hold),
            "Unsupported and compound controls must not mutate any setting.");

        Check(XaiverJobCombatOptions.InterruptFor(19).Row == 7538 && XaiverJobCombatOptions.InterruptFor(31).Row == 7551 &&
              XaiverJobCombatOptions.InterruptFor(24).Row == 0, "Incorrect job-specific interrupt");
        foreach (var job in new uint[] { 20, 22, 30, 34, 39, 41 })
            Check(XaiverJobCombatOptions.InterruptFor(job) == new XaiverJobUtilityAction(7863, "Leg Sweep", 10),
                $"Incorrect melee interrupt for {job}");
        Check(XaiverJobCombatOptions.MaySweepCast(true, true, true, false, .7f) &&
              !XaiverJobCombatOptions.MaySweepCast(true, true, false, false, 1.2f) &&
              !XaiverJobCombatOptions.MaySweepCast(true, true, true, true, 1.2f) &&
              !XaiverJobCombatOptions.MaySweepCast(true, false, true, false, 1.2f) &&
              !XaiverJobCombatOptions.MaySweepCast(true, true, true, false, .29f),
            "Leg Sweep must not be treated as a hard interrupt against bosses or immune targets.");
        Check(XaiverJobCombatOptions.ProtectionFor(20).Row == 7541 && XaiverJobCombatOptions.ProtectionFor(38).Row == 7541 &&
              XaiverJobCombatOptions.ProtectionFor(25).Row == 0, "Incorrect job-specific protection");
        Check(XaiverJobCombatOptions.CanInterrupt(true, true) && !XaiverJobCombatOptions.CanInterrupt(true, false) &&
              !XaiverJobCombatOptions.CanInterrupt(false, true), "Both native cast flags are required");
        Check(XaiverJobCombatOptions.HasInterruptSubmissionWindow(.5f, 1f) &&
              XaiverJobCombatOptions.HasInterruptSubmissionWindow(0f, .4f) &&
              !XaiverJobCombatOptions.HasInterruptSubmissionWindow(.61f, 1f) &&
              !XaiverJobCombatOptions.HasInterruptSubmissionWindow(float.NaN, 3f) &&
              !XaiverJobCombatOptions.HasInterruptSubmissionWindow(1f, float.PositiveInfinity) &&
              !XaiverJobCombatOptions.HasInterruptSubmissionWindow(-1f, 3f) &&
              !XaiverJobCombatOptions.HasInterruptSubmissionWindow(4f, 3f),
            "Automatic interrupts require a valid native cast and adequate submission margin.");
        Check(XaiverJobCombatOptions.NeedsSelfProtection(350, 1000) && !XaiverJobCombatOptions.NeedsSelfProtection(351, 1000) &&
              !XaiverJobCombatOptions.NeedsSelfProtection(0, 1000) && !XaiverJobCombatOptions.NeedsSelfProtection(1, 0), "HP threshold must be conservative");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
