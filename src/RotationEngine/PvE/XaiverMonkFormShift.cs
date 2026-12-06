namespace XaiverRotation.Engine;

public static class XaiverMonkFormShift
{
    public const uint JobRow = 20, ActionRow = 4262, FormlessFist = 2513, PerfectBalance = 110;
    public const int UnlockLevel = 52;

    public static bool MayPrepare(uint job, int level, bool inCombat, bool hasFormlessFist,
        bool hasPerfectBalance, long? countdownMilliseconds) =>
        job == JobRow && level >= UnlockLevel && !inCombat && !hasFormlessFist &&
        !hasPerfectBalance && (countdownMilliseconds is null or > 3000);
}
