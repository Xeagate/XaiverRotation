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
                    () => { state.Select(XaiverFloatingMode.Off); pull.Cancel(); });
            Click(mode, 19);
            if (state.IsEnabled || pull.Armed) throw new Exception("Preview of another job cannot start a pull.");
            Click(mode, 31);
            if (state.Selected != mode || pull.Armed) throw new Exception("Starting a mode must not permit a pull.");
            Click(mode, 31);
            if (pull.Armed) throw new Exception("Repeated mode selection must not grant consent.");
            pull.Arm();
            if (!pull.Armed || state.Selected != mode ||
                state.Observe(false, false) != XaiverRotationPhase.WaitingForCombat ||
                state.Observe(true, false) != XaiverRotationPhase.WaitingForTarget ||
                state.Observe(true, true) != XaiverRotationPhase.Active)
                throw new Exception("Only explicit consent can arm once outside combat.");
            pull.Observe(true, true, false);
            if (pull.Armed) throw new Exception("A separate pull permission must expire on combat entry.");
            Click(XaiverFloatingMode.Off, 19);
            if (state.IsEnabled || pull.Armed) throw new Exception("Off must stop even from another job preview.");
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
