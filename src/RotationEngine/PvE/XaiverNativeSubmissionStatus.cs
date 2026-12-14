namespace XaiverRotation.Engine;

/// <summary>Game-enforced local restrictions, not encounter automation or imported policy.</summary>
public static class XaiverNativeSubmissionStatus
{
    // ActionCategory: Spell=2, Weaponskill=3, Ability=4.
    // Status: Amnesia=5, Pacification=6/620, Silence=7.
    public static bool IsKnown(uint status) => status is 5 or 6 or 7 or 620;

    public static bool Blocks(uint actionCategory, uint status, float remainingSeconds, bool localActor)
    {
        if (!localActor || !float.IsFinite(remainingSeconds) || remainingSeconds <= 0) return false;
        return (actionCategory, status) switch
        {
            (2, 7) => true,
            (3, 6 or 620) => true,
            (4, 5) => true,
            _ => false
        };
    }

    public static bool IsSpecialFallback(uint action) => action is 14414 or 14415;
}
