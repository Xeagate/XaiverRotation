using System.Numerics;

namespace XaiverRotation.Engine;

/// <summary>Explicit MNK-only ranged Chakra route. Ordinary AoE and movement rules are unchanged.</summary>
public static class XaiverMonkRangedChakra
{
    public const uint Job = 20, HowlingFist = 25763, Enlightenment = 16474;
    public const uint HowlingQuest = 66599;
    public const float MaximumRange = 10f;
    public const int ConfirmationMilliseconds = 1200;
    // A native accepted action is not a hit. Wait briefly for Gauge
    // consumption; a stale snapshot cannot spend the same five Chakra again.
    public static bool WaitingForGauge(int chakraBefore, int currentChakra, long acceptedAt, long now) =>
        chakraBefore is >= 5 and <= 10 && currentChakra > chakraBefore - 5 &&
        acceptedAt >= 0 && now >= acceptedAt && now - acceptedAt < ConfirmationMilliseconds;
    public static bool IsRow(uint row) => row is HowlingFist or Enlightenment;
    public static uint ExpectedRow(int level) => level >= 74 ? Enlightenment : level >= 40 ? HowlingFist : 0;
    public static bool MaySpend(bool enabled, bool inCombat, bool engaged, bool gcdReady, bool legalWeave,
        bool readyReply, int level, int chakra, float distanceToHitbox) =>
        enabled && inCombat && engaged && (gcdReady || legalWeave) && !readyReply &&
        ExpectedRow(level) != 0 && chakra is >= 5 and <= 10 && float.IsFinite(distanceToHitbox) &&
        distanceToHitbox > XaiverMeleeUptime.MeleeReach && distanceToHitbox <= MaximumRange;

    public static bool ExactAction(uint row, uint adjustedRoot, int level, uint category, uint jobCategory,
        int nativeLevel, int castTime, int range, int radius, bool isPlayerAction, bool pvp,
        bool hostile, bool self, bool ground, bool movement, bool knownName, bool unlockConfirmed) =>
        row != 0 && row == ExpectedRow(level) && adjustedRoot == row &&
        category == 4 && jobCategory == 21 && nativeLevel == (row == HowlingFist ? 40 : 74) &&
        castTime == 0 && range == 10 && radius == 10 && isPlayerAction && !pvp &&
        hostile && !self && !ground && !movement && knownName && unlockConfirmed;

    // Expanded circle is deliberately more conservative than a line. It
    // declines the solo exception when an additional possible victim exists
    // anywhere close to the attack footprint, including unknown/unengaged NPCs.
    public static bool PotentialCollateral(Vector2 actor, float selectedRadius, Vector2 other, float otherRadius)
    {
        if (!float.IsFinite(selectedRadius) || selectedRadius < 0 ||
            !float.IsFinite(otherRadius) || otherRadius < 0 ||
            !float.IsFinite(actor.X) || !float.IsFinite(actor.Y) ||
            !float.IsFinite(other.X) || !float.IsFinite(other.Y)) return true;
        var radius = MaximumRange + selectedRadius + otherRadius + 1f;
        var separation = Vector2.Distance(actor, other);
        return !float.IsFinite(radius) || !float.IsFinite(separation) || separation <= radius;
    }
}
