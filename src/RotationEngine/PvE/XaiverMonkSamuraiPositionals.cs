namespace XaiverRotation.Engine;

/// <summary>Job-specific positional handoff from confirmed Monk/Samurai GCD state.</summary>
public static class XaiverMonkSamuraiPositionals
{
    // Matches the selector's single-target reach threshold, including the native edge tolerance.
    public static bool InReach(float distanceToHitbox) => float.IsFinite(distanceToHitbox) && distanceToHitbox <= 3.5f;

    public static bool WithinSamuraiGcdHandoff(bool sameTarget, long sinceAcceptedMilliseconds, int recastMilliseconds) =>
        sameTarget && recastMilliseconds is >= 1500 and <= 3000 &&
        sinceAcceptedMilliseconds >= 0 && sinceAcceptedMilliseconds <= recastMilliseconds + 100;

    public static bool Supersedes(uint job, int level, string? accepted) => job switch
    {
        20 => accepted is "True North" or "Perfect Balance" ||
              level >= 96 && accepted == "Riddle of Wind" || level >= 100 && accepted == "Riddle of Fire",
        34 => accepted is "True North" or "Meikyo Shisui" || level >= 90 && accepted == "Ikishoten",
        _ => false,
    };
}
