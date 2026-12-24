namespace XaiverRotation.Engine;

/// <summary>Bound a real native submission rejection to that exact action and target.
/// Readiness, GCD, animation lock and committed sequence ownership remain separate gates.</summary>
public sealed class XaiverActionRejectionBackoff
{
    public const int RetryMilliseconds = 500;
    private const int Capacity = 64;
    private readonly Dictionary<(uint Row, ulong Target), long> rejectedAt = new();

    public bool IsBlocked(uint row, ulong target, long now)
    {
        var key = (row, target);
        if (!rejectedAt.TryGetValue(key, out var rejected)) return false;
        if (now >= rejected && now - rejected < RetryMilliseconds) return true;
        rejectedAt.Remove(key);
        return false;
    }

    public void Record(uint row, ulong target, long now)
    {
        if (row == 0 || target == 0 || now < 0) return;
        var key = (row, target);
        if (!rejectedAt.ContainsKey(key) && rejectedAt.Count >= Capacity)
        {
            // Native polling cannot normally produce this many distinct rejections in 500ms.
            // Cap memory and discard expired/oldest evidence if a target table churns.
            foreach (var entry in rejectedAt.ToArray())
                if (now < entry.Value || now - entry.Value >= RetryMilliseconds)
                    rejectedAt.Remove(entry.Key);
            if (rejectedAt.Count >= Capacity)
                rejectedAt.Remove(rejectedAt.MinBy(x => x.Value).Key);
        }
        rejectedAt[key] = now;
    }

    public void Reset() => rejectedAt.Clear();
}
