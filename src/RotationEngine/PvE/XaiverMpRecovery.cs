namespace XaiverRotation.Engine;

public static class XaiverMpRecovery
{
    public const uint LucidRow = 7562;
    public const uint LucidStatus = 1204;
    public const string LucidName = "Lucid Dreaming";

    public static bool SupportsLucid(uint job) => job is 24 or 25 or 27 or 28 or 33 or 35 or 40 or 42;

    public static bool MayUseLucid(uint job, uint level, uint mp, bool inCombat, bool active,
        bool astralFire, bool gcdReady, bool canWeave, bool protectPlannedAction) =>
        SupportsLucid(job) && level >= 14 && inCombat && !active && !protectPlannedAction &&
        (gcdReady || canWeave) &&
        // Black Mage cannot recover MP from Lucid in Astral Fire. Its Ice spells
        // already refill MP, so recover only at a lower threshold outside Fire.
        (job == 25 ? !astralFire && mp < 3500 : mp < 7500);
}
