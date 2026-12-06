namespace XaiverRotation.Engine;

/// <summary>Filters advice and visible hotbar slots independently of the action sender.</summary>
public static class XaiverHotbarTeachingPolicy
{
    public const uint DefaultColor = 0xff48f46a;
    public const long HintAgeMilliseconds = 250;

    public static bool CanDraw(bool enabled, bool running, bool inCombat, bool pvp, uint playerJob, uint runningJob) =>
        enabled && running && inCombat && !pvp && playerJob != 0 && playerJob == runningJob;

    public static bool MatchesAction(uint hint, bool isActionSlot, uint apparent, uint adjusted) =>
        isActionSlot && hint != 0 && hint == (adjusted != 0 ? adjusted : apparent);

    // The expanded cross hotbar shows one half of a 16-slot cross set.
    public static int ResolveSlotIndex(int visibleIndex, bool expanded, bool rightHalf, int slotCount)
    {
        if (visibleIndex < 0 || visibleIndex >= (expanded ? 8 : 16)) return -1;
        var slotIndex = visibleIndex + (expanded && rightHalf ? 8 : 0);
        return slotIndex < slotCount ? slotIndex : -1;
    }

    public static uint SafeColor(uint abgr) => (abgr & 0xff000000) < 0x40000000
        ? (abgr & 0x00ffffff) | 0x40000000 : abgr;
}
