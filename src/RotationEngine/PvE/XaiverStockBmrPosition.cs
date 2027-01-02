namespace XaiverRotation.Engine;

/// <summary>Stock BMR has owner-scoped temporary settings, but no movement ownership or TTL.</summary>
public sealed class XaiverStockBmrPosition
{
    public string Owner { get; } = "XaiverRotation.Positional." + Guid.NewGuid().ToString("N");
    public string? Goal { get; private set; }
    public ulong Target { get; private set; }
    public long RequestedAt { get; private set; }
    public bool Pending { get; private set; }
    public static bool IsBool(string? value, bool expected) =>
        bool.TryParse(value, out var parsed) && parsed == expected;

    public static bool Configured(Func<string, string?> read, string? mode, bool? overridden,
        string? preset, int? recommendation, string? requested, bool rsrLoaded)
    {
        // Do not suppress another solver's settings, even temporarily.
        return read("MovementMode") == "PositionalOnly" && mode == "PositionalOnly" && overridden == false &&
            read("FollowSlot") == "0" && IsBool(read("FocusTargetMaster"), false) &&
            IsBool(read("AllowActions"), false) && IsBool(read("ForbidMovement"), false) && preset == "" &&
            (!rsrLoaded || IsBool(read("FollowRSRDesiredPositional"), false)) &&
            (recommendation == 0 || requested == "Flank" && recommendation == 1 || requested == "Rear" && recommendation == 2);
    }

    public static bool NativeFullPreferenceAllowed(bool known, bool external, string? effective, string? configured,
        string? followSlot, string? focusMaster, string? followTarget, string? forbidMovement, string? preset,
        bool conflictingRsr, int? recommendation, bool navigating, bool hasDestination, int? forbiddenZones,
        int? specialMode, bool manualInput, bool safe, string? requested, ulong target) =>
        known && !external && effective == "Full" && configured == "Full" && followSlot == "0" &&
        IsBool(focusMaster, false) && IsBool(followTarget, true) && IsBool(forbidMovement, false) &&
        preset == "" && !conflictingRsr && recommendation == 0 && !navigating && !hasDestination &&
        forbiddenZones == 0 && specialMode == 0 && !manualInput && safe &&
        requested is ("Rear" or "Flank") && target != 0;

    public bool Acquire(string goal, ulong target, long now, Func<string?> read,
        Func<string, string, bool> set, Func<string, int> clear)
    {
        if (Pending || target == 0 || goal is not ("Flank" or "Rear") || read() != "Any") return false;
        // Mark pending before IPC: an exception after applying still needs cleanup.
        Pending = true;
        Goal = goal; Target = target; RequestedAt = now;
        try
        {
            if (set(Owner, goal) && read() == goal) return true;
        }
        catch { }
        Release(clear);
        return false;
    }

    public bool Release(Func<string, int> clear)
    {
        if (!Pending) return true;
        try
        {
            if (clear(Owner) < 0) return false;
            ForgetProvider();
            return true;
        }
        catch { return false; }
    }

    public void ForgetProvider() { Pending = false; Goal = null; Target = 0; RequestedAt = 0; }
}
