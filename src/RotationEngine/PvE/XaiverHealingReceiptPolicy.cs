namespace XaiverRotation.Engine;

/// <summary>A short-lived observation of a direct single-target healing ability accepted by the client.</summary>
public sealed class XaiverHealingReceiptPolicy
{
    public const long EffectWindowMilliseconds = 1500;
    private readonly Dictionary<ulong, (long At, double HpPercent)> pending = new();

    public void Reset() => pending.Clear();

    public void Accepted(ulong recipient, double hpPercent, long now)
    {
        if (recipient == 0 || !ValidHp(hpPercent) || now < 0) return;
        // Party is bounded, but clear stale entries when switching targets.
        foreach (var id in pending.Where(x => now < x.Value.At ||
            now - x.Value.At >= EffectWindowMilliseconds).Select(x => x.Key).ToArray())
            pending.Remove(id);
        pending[recipient] = (now, hpPercent);
    }

    public bool Awaiting(ulong recipient, double hpPercent, long now, bool observe = true)
    {
        if (recipient == 0 || !ValidHp(hpPercent) || !pending.TryGetValue(recipient, out var receipt))
            return false;
        var elapsed = now - receipt.At;
        // A material HP change is new health evidence. A deteriorating target may
        // require a second emergency heal; an improving target might still need one.
        if (elapsed < 0 || elapsed >= EffectWindowMilliseconds ||
            Math.Abs(hpPercent - receipt.HpPercent) >= 1)
        {
            if (observe) pending.Remove(recipient);
            return false;
        }
        return true;
    }

    private static bool ValidHp(double value) => double.IsFinite(value) && value is > 0 and <= 100;

    public static bool IsGuardedDirectHeal(uint job, string? action) => (job, action) switch
    {
        (24, "Tetragrammaton") => true,
        (33, "Essential Dignity") => true,
        (28, "Lustrate") => true,
        (40, "Taurochole" or "Druochole") => true,
        _ => false,
    };
}
