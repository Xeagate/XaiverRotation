namespace XaiverRotation.Engine;

[Flags]
public enum XaiverMonkBeastForm : byte { None = 0, Opo = 1, Raptor = 2, Coeurl = 4 }

/// <summary>Routes based only on observed native Beast Chakra, never an inferred form.</summary>
public static class XaiverMonkLivePolicy
{
    private const XaiverMonkBeastForm AllForms = XaiverMonkBeastForm.Opo |
        XaiverMonkBeastForm.Raptor | XaiverMonkBeastForm.Coeurl;

    // At 50-59 Perfect Balance grants free-form attacks but the level 60
    // Enhanced Perfect Balance trait and Masterful Blitz are not yet available.
    // Do not make this earlier ability depend on that later weaponskill.
    public static bool IsStandaloneBalanceLevel(int level) => level is >= 50 and < 60;

    public static bool MayStartBalance(int level, bool afterOpo, bool balanceActive,
        bool balanceDisabled, bool balanceEnabled, bool useBlitz, bool blitzEnabled, bool beastChakraEmpty) =>
        level >= 50 && afterOpo && !balanceActive && !balanceDisabled && balanceEnabled &&
        beastChakraEmpty && (IsStandaloneBalanceLevel(level) || useBlitz && blitzEnabled);

    // Two observed distinct forms can still finish the stronger Solar Blitz. Do not
    // overwrite an explicit route choice or open Solar again when Lunar is missing.
    public static bool ChooseSolarBalance(bool forceSolar, bool forceLunar, bool solarOpen, bool lunarOpen,
        XaiverMonkBeastForm first, XaiverMonkBeastForm second) =>
        forceSolar != forceLunar ? forceSolar :
        !solarOpen && (lunarOpen || IsOneForm(first) && IsOneForm(second) && first != second);

    private static bool IsOneForm(XaiverMonkBeastForm form) =>
        form is XaiverMonkBeastForm.Opo or XaiverMonkBeastForm.Raptor or XaiverMonkBeastForm.Coeurl;

    public static XaiverMonkBeastForm BalanceCandidates(bool solar, XaiverMonkBeastForm first,
        XaiverMonkBeastForm seen)
    {
        if (solar) return AllForms & ~seen;
        return first switch
        {
            XaiverMonkBeastForm.Opo or XaiverMonkBeastForm.Raptor or XaiverMonkBeastForm.Coeurl => first,
            _ => AllForms,
        };
    }

    // Confirm the ordinary Coeurl form only after an accepted Raptor weaponskill
    // on this target. Never move based on a generic forecast or a special GCD.
    public static bool CanVerifyCoeurlHandoff(string? previous, bool area, bool sameTarget, bool inReach) =>
        !area && sameTarget && inReach && previous is ("True Strike" or "Rising Raptor" or "Twin Snakes");

    // An extra insert is never warranted by job identity alone. Require the
    // currently observed GCD and the shared no-clip/no-animation-lock budget.
    public static bool CanConsiderSecondWeave(bool sameTarget, float cycle, float remaining, float nativeLock) =>
        sameTarget && cycle is >= 1.85f and < XaiverWeaveBudget.ShortCycleSeconds && remaining <= cycle &&
        XaiverWeaveBudget.CanWeave(1, remaining, false, nativeLock);

    // After the observed GCD deadline do not hold a ready form attack for a movement goal.
    // The small handoff window is only for an accepted previous GCD on this same target.
    public static bool WithinGcdHandoff(bool sameTarget, long sinceAcceptedMilliseconds, int recastMilliseconds) =>
        sameTarget && recastMilliseconds is >= 1500 and <= 3000 &&
        sinceAcceptedMilliseconds >= 0 && sinceAcceptedMilliseconds <= recastMilliseconds + 100;
}
