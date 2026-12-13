namespace XaiverRotation.Engine;

public enum XaiverAiMovementMode : byte { Off, PositionalOnly, Full }

/// <summary>One runtime selection. Persist only Preferred; Active always starts off.</summary>
public struct XaiverAiMovementControl
{
    private XaiverAiMovementMode preferred;
    public readonly XaiverAiMovementMode Preferred => NormalizePreferred(preferred);
    public XaiverAiMovementMode Active { get; private set; }

    public XaiverAiMovementControl(XaiverAiMovementMode savedPreference)
    {
        preferred = NormalizePreferred(savedPreference);
        Active = XaiverAiMovementMode.Off;
    }

    public readonly XaiverAiMovementMode Effective(bool allow, bool fullSupported) =>
        !allow || Active == XaiverAiMovementMode.Full && !fullSupported ? XaiverAiMovementMode.Off : Active;

    public bool Select(XaiverAiMovementMode mode, bool fullSupported)
    {
        if (mode is not (XaiverAiMovementMode.Off or XaiverAiMovementMode.PositionalOnly or XaiverAiMovementMode.Full) ||
            mode == XaiverAiMovementMode.Full && !fullSupported) return false;
        Active = mode;
        if (mode != XaiverAiMovementMode.Off) preferred = mode;
        return true;
    }

    public static XaiverAiMovementMode NormalizePreferred(XaiverAiMovementMode mode) =>
        mode == XaiverAiMovementMode.Full ? mode : XaiverAiMovementMode.PositionalOnly;

    // Restore only a value still under our lease; leave external changes alone.
    public static bool ShouldRestore(string? current, string? written, string? original) =>
        original is not null && written is not null && current == written && current != original;

    // Never infer session ownership from a destination or the mere presence of an active token.
    public static bool OwnsFullSession(long? startedToken, long? observedToken) =>
        startedToken is > 0 && observedToken == startedToken;
}
