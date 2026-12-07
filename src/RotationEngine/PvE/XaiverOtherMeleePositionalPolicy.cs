namespace XaiverRotation.Engine;

public static class XaiverOtherMeleePositionalPolicy
{
    public static (uint First, uint Alternate) Roots(uint job, string? action) => (job, action) switch
    {
        (30, "Aeolian Edge") => (2255u, 0u),
        (30, "Armor Crush") => (3563u, 0u),
        (30, "Trick Attack") => (2258u, 0u),
        (39, "Gibbet" or "Executioner's Gibbet") => (24382u, 0u),
        (39, "Gallows" or "Executioner's Gallows") => (24383u, 0u),
        (41, "Hunter's Coil") => (34621u, 0u),
        (41, "Swiftskin's Coil") => (34622u, 0u),
        (41, "Flanksting Strike" or "Flanksbane Fang" or "Hindsting Strike" or "Hindsbane Fang")
            => (34606u, 34607u),
        _ => (0u, 0u),
    };

    // Do not exempt Trick Attack's own cooldown from the native readiness check.
    public static bool RequiresOwnRecast(string? action) => action == "Trick Attack";
}
