using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverFloatingControlStateTests
{
    internal static void Run()
    {
        foreach (var mode in new[] { XaiverFloatingMode.Auto, XaiverFloatingMode.Manual })
        {
            var state = new XaiverFloatingControlState();
            var pull = new XaiverSelectedPull();
            void Click(XaiverFloatingMode request, uint job) =>
                XaiverJobAttackSelection.Apply(request, job, 31,
                    automatic => state.Select(automatic ? XaiverFloatingMode.Auto : XaiverFloatingMode.Manual),
                    () => state.Select(XaiverFloatingMode.Off));
            bool Ready(bool optedIn) => pull.CanAttempt(optedIn, state.IsEnabled, false, true, false);
            Click(mode, 19);
            if (state.IsEnabled || Ready(true)) throw new Exception("Preview of another job cannot start a pull.");
            Click(mode, 31);
            if (state.Selected != mode || Ready(false)) throw new Exception("Starting a mode must not permit a pull.");
            Click(mode, 31);
            if (Ready(false)) throw new Exception("Repeated mode selection must not grant consent.");
            if (!Ready(true) || Ready(false)) throw new Exception("The independent switch must take effect immediately.");
            pull.MarkSubmitted(42, 9);
            Click(mode == XaiverFloatingMode.Auto ? XaiverFloatingMode.Manual : XaiverFloatingMode.Auto, 31);
            if (Ready(true)) throw new Exception("Changing mode cannot repeat an accepted pull.");
            Click(XaiverFloatingMode.Off, 19);
            if (state.IsEnabled || Ready(true)) throw new Exception("Off must stop even from another job preview.");
            Click(mode, 31);
            if (Ready(true)) throw new Exception("Restarting before combat cannot resend the opener.");
            Click(XaiverFloatingMode.Off, 31);
            pull.ObserveContext(42, 9, true);
            if (Ready(true)) throw new Exception("An encounter must not restart a stopped rotation.");
            Click(mode, 31);
            if (!Ready(true) || Ready(false)) throw new Exception("The next encounter must respect the saved preference.");
        }

        var ui = new XaiverFloatingControlState();
        if (ui.IsEnabled || ui.Observe(true, true) != XaiverRotationPhase.Off)
            throw new Exception("Off cannot activate even with a valid combat target.");
        ui.Select(XaiverFloatingMode.Auto);
        if (ui.Selected != XaiverFloatingMode.Auto || !ui.IsEnabled ||
            ui.Observe(false, true) != XaiverRotationPhase.WaitingForCombat)
            throw new Exception("Auto should preselect outside combat and must not cast outside combat.");
        ui.Select(XaiverFloatingMode.Manual);
        if (ui.Selected != XaiverFloatingMode.Manual || !ui.IsEnabled ||
            ui.Observe(false, true) != XaiverRotationPhase.WaitingForCombat ||
            ui.Observe(true, false) != XaiverRotationPhase.WaitingForTarget ||
            ui.Observe(true, true) != XaiverRotationPhase.Active ||
            ui.Observe(false, true) != XaiverRotationPhase.WaitingForCombat)
            throw new Exception("Manual must arm, wait for the right target, and keep its selection between pulls.");
        ui.Select(XaiverFloatingMode.Off);
        if (ui.IsEnabled || ui.Observe(true, true) != XaiverRotationPhase.Off)
            throw new Exception("Off must disarm a queued or active rotation.");
    }
}
