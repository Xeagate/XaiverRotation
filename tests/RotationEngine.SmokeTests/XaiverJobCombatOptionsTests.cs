using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverJobCombatOptionsTests
{
    internal static void Run()
    {
        const XaiverJobCombatOption all = XaiverJobCombatOption.HoldBurst |
            XaiverJobCombatOption.AllowInterrupt | XaiverJobCombatOption.AllowSelfProtection;
        foreach (var job in XaiverRoleLab.Jobs)
        {
            var supports = XaiverJobCombatOptions.Supported(job.Row);
            var expected = XaiverJobCombatOption.HoldBurst;
            if (job.Role is "Tank" or "Physical ranged") expected |= XaiverJobCombatOption.AllowInterrupt;
            if (job.Role is "Melee" or "Physical ranged") expected |= XaiverJobCombatOption.AllowSelfProtection;
            Check(supports == expected, $"Unexpected coverage for {job.Code}");
            Check(XaiverJobCombatOptions.Selected(job.Row, null) == XaiverJobCombatOption.None, "Legacy settings must preserve behavior");
            Check(XaiverJobCombatOptions.Selected(job.Row, new Dictionary<uint, XaiverJobCombatOption>
                { [job.Row] = all | (XaiverJobCombatOption)128 }) == expected, "Unknown and unsupported settings must be masked");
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
        Check(XaiverJobCombatOptions.HoldsBurst(21, all, 38, 7389), "Upgraded Inner Release must be held");
        Check(XaiverJobCombatOptions.HoldsBurst(30, all, 2248, 36957) &&
              XaiverJobCombatOptions.HoldsBurst(30, all, 2258, 36958), "Ninja aliases must be held");
        Check(XaiverJobCombatOptions.HoldsBurst(42, all, 35349, 34675), "Starry Muse native button morph must be held");
        Check(!XaiverJobCombatOptions.HoldsBurst(21, all, 7389, 36924) &&
              !XaiverJobCombatOptions.HoldsBurst(38, all, 15998, 33218) &&
              !XaiverJobCombatOptions.HoldsBurst(23, all, 25785, 36977), "Existing burst follow-ups must still be allowed");
        Check(!XaiverJobCombatOptions.HoldsBurst(24, all, 120) &&
              !XaiverJobCombatOptions.HoldsBurst(19, all, 28), "Healing and stance must not be held");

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
        Check(XaiverJobCombatOptions.ProtectionFor(20).Row == 7541 && XaiverJobCombatOptions.ProtectionFor(38).Row == 7541 &&
              XaiverJobCombatOptions.ProtectionFor(25).Row == 0, "Incorrect job-specific protection");
        Check(XaiverJobCombatOptions.CanInterrupt(true, true) && !XaiverJobCombatOptions.CanInterrupt(true, false) &&
              !XaiverJobCombatOptions.CanInterrupt(false, true), "Both native cast flags are required");
        Check(XaiverJobCombatOptions.NeedsSelfProtection(350, 1000) && !XaiverJobCombatOptions.NeedsSelfProtection(351, 1000) &&
              !XaiverJobCombatOptions.NeedsSelfProtection(0, 1000) && !XaiverJobCombatOptions.NeedsSelfProtection(1, 0), "HP threshold must be conservative");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
