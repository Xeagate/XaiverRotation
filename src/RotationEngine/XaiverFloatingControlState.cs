namespace XaiverRotation.Engine;

public enum XaiverFloatingMode { Auto, Manual, Off }
public enum XaiverRotationPhase { Off, WaitingForCombat, WaitingForTarget, Active }

/// <summary>Mode selection expresses intent; it does not send actions or pick a target by itself.</summary>
public sealed class XaiverFloatingControlState
{
    public XaiverFloatingMode Selected { get; private set; } = XaiverFloatingMode.Off;
    public bool IsEnabled => Selected is XaiverFloatingMode.Auto or XaiverFloatingMode.Manual;

    public static XaiverFloatingMode NextMode(XaiverFloatingMode current) => current switch
    {
        XaiverFloatingMode.Auto => XaiverFloatingMode.Manual,
        XaiverFloatingMode.Manual => XaiverFloatingMode.Off,
        _ => XaiverFloatingMode.Auto,
    };

    public void Select(XaiverFloatingMode mode) =>
        Selected = mode is XaiverFloatingMode.Auto or XaiverFloatingMode.Manual ? mode : XaiverFloatingMode.Off;

    public XaiverRotationPhase Observe(bool inCombat, bool hasTarget) =>
        !IsEnabled ? XaiverRotationPhase.Off :
        !inCombat ? XaiverRotationPhase.WaitingForCombat :
        !hasTarget ? XaiverRotationPhase.WaitingForTarget :
        XaiverRotationPhase.Active;
}
