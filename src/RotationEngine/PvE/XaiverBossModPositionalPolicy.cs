using System.Numerics;
using System.Globalization;

namespace XaiverRotation.Engine;

/// <summary>Only an explicit PvE positional goal may use the BossModReborn bridge.</summary>
public static class XaiverBossModPositionalPolicy
{
    public const string Neutral = "Any";
    public const int MaximumWaitMilliseconds = 650;
    public const int NavigationStartGraceMilliseconds = 350;

    public static string? Goal(bool enabled, bool inCombat, bool pvp, bool training, bool sameTarget, XaiverPositionalNeed need) =>
        !enabled || !inCombat || pvp || training || !sameTarget ? null : need switch
        {
            XaiverPositionalNeed.Flank => "Flank",
            XaiverPositionalNeed.Rear => "Rear",
            _ => null,
        };

    // An uncertain local angle is not evidence that the skill is on the wrong side.
    // The navigation provider independently checks the target, positionals and safe path.
    // This exception grants only a provider request, never an action or True North.
    public static bool MayRequest(bool sameTarget, XaiverEnemyArc observed, XaiverPositionalNeed needed,
        bool allowProviderGeometry = false) =>
        sameTarget && needed != XaiverPositionalNeed.None &&
        (XaiverPositional.NeedsTrueNorth(observed, needed) ||
         observed == XaiverEnemyArc.Unknown && allowProviderGeometry);

    public static bool HasUsableGeometry(Vector3 actor, Vector3 target, float targetRotation)
    {
        if (!float.IsFinite(actor.X) || !float.IsFinite(actor.Y) || !float.IsFinite(actor.Z) ||
            !float.IsFinite(target.X) || !float.IsFinite(target.Y) || !float.IsFinite(target.Z) ||
            !float.IsFinite(targetRotation)) return false;
        var offset = new Vector2(actor.X - target.X, actor.Z - target.Z);
        return offset.LengthSquared() is >= .01f and < float.PositiveInfinity;
    }

    public static string ExplainNoGoal(bool sameTarget, XaiverEnemyArc observed, XaiverPositionalNeed needed)
    {
        if (!sameTarget) return "等待遊戲目標與循環目標同步";
        if (needed == XaiverPositionalNeed.None) return "暫無已確認的身位需求";
        if (observed == XaiverEnemyArc.Any) return "已有真北，或目標不需身位";
        var side = needed == XaiverPositionalNeed.Rear ? "背面" : "側面";
        return observed == XaiverEnemyArc.Unknown
            ? $"需要{side}，但無法確認目前站位"
            : $"已在正確的{side}";
    }

    // Provider connection failures back off globally. Successful or unsafe checks
    // are target/side scoped so they cannot swallow the next distinct request.
    public static bool MayPollGoal(long now, long providerRetryAt, long nextPoll,
        ulong lastTarget, string? lastGoal, ulong target, string goal) =>
        now >= providerRetryAt && (now >= nextPoll || target != lastTarget || lastGoal != goal);

    public static bool WaitForMovement(bool exactGoal, bool movementUnresolved, bool navigating, long goalAge, long elapsed) =>
        exactGoal && movementUnresolved && elapsed is >= 0 and < MaximumWaitMilliseconds &&
        (navigating || goalAge is >= 0 and < NavigationStartGraceMilliseconds);

    public static bool UseTrueNorthFallback(bool optedIn, bool wrongSide, bool stillWaiting, bool available) =>
        optedIn && wrongSide && !stillWaiting && available;

    // BMR serializes numbers in its current culture and may omit trailing zeros.
    // Require an observed value; an IPC acknowledgment alone is not enough.
    public static bool SettingsMatch(string? expected, string? observed, CultureInfo culture)
    {
        if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(observed)) return false;
        if (bool.TryParse(expected, out var wanted) && bool.TryParse(observed, out var actual))
            return wanted == actual;
        if (double.TryParse(expected, NumberStyles.Float, culture, out var value) &&
            double.TryParse(observed, NumberStyles.Float, culture, out var read))
            return double.IsFinite(value) && double.IsFinite(read) && Math.Abs(value - read) < 0.00001;
        return string.Equals(expected.Trim(), observed.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    // Do not overwrite an existing preference. After acquiring neutral, only edit while the
    // externally observed value is still our last write.
    public static bool MayWrite(string? observed, string? owned) => observed == (owned ?? Neutral);
    public static bool MayRestore(string? observed, string? owned) => owned is not null && observed == owned;
}
