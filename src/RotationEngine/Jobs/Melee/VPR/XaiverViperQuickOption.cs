namespace XaiverRotation.Engine;

[Flags]
public enum XaiverViperQuickOption
{
    None = 0,
    NoSnap = 1,
    NoFury = 2,
    Opener = 4,
    SpendResources = 8,
    NoReawaken = 16,
    NoIre = 32,
    NoVice = 64,
}

public static class XaiverViperQuickPolicy
{
    public static bool Has(this XaiverViperQuickOption options, XaiverViperQuickOption flag) =>
        (options & flag) != 0;

    public static bool PreferOpeningVice(bool enabled, long combatAge, bool used,
        float hunterSeconds, float swiftSeconds, float freeReawakenSeconds) =>
        enabled && !used && combatAge is >= 0 and <= 12_000 &&
        float.IsFinite(hunterSeconds) && hunterSeconds > 5 &&
        float.IsFinite(swiftSeconds) && swiftSeconds > 5 && freeReawakenSeconds == 0;

    public static bool MayDumpCoils(bool enabled, int coils, int cap,
        float hunterSeconds, float swiftSeconds, float freeReawakenSeconds, float? ireSeconds) =>
        enabled && cap is 2 or 3 && coils > 0 && coils <= cap &&
        float.IsFinite(hunterSeconds) && hunterSeconds > 5 &&
        float.IsFinite(swiftSeconds) && swiftSeconds > 5 && freeReawakenSeconds == 0 &&
        (ireSeconds is null || ireSeconds is > 8 and <= 120);
}
