namespace XaiverRotation.Engine;

[Flags]
public enum XaiverRedMageQuickOption : ushort
{
    None = 0,
    NoFleche = 1,
    NoMelee = 2,
    Swiftcast = 4,
    Opener = 8,
    NoAcceleration = 16,
    SpendResources = 32,
    Corps = 64,
    Engagement = 128,
}

public static class XaiverRedMageQuickPolicy
{
    public const uint CorpsRow = 7506;
    public const uint SwiftcastRow = 7561;

    public static bool Has(this XaiverRedMageQuickOption options, XaiverRedMageQuickOption flag) =>
        (options & flag) != 0;

    public static bool InOpener(long elapsedMs, bool alreadyUsed) =>
        !alreadyUsed && elapsedMs is >= 0 and <= 8000;

    public static bool CanSetupInstant(bool committedCombo, bool swordplay, bool hasInstant, bool grandImpact) =>
        !committedCombo && !swordplay && !hasInstant && !grandImpact;

    public static bool MayCloseGap(float distance, bool stationary, bool alreadyEngaged, bool meleeReady,
        bool area, bool committedCombo) =>
        !area && !committedCombo && stationary && alreadyEngaged && meleeReady &&
        float.IsFinite(distance) && distance is > 3 and <= 15;

    public static bool MaySpendManafication(bool hasPaidCombo, bool committedCombo,
        bool swordplay, bool pendingPrefulgence, bool withinRange) =>
        !hasPaidCombo && !committedCombo && !swordplay && !pendingPrefulgence && withinRange;
}
