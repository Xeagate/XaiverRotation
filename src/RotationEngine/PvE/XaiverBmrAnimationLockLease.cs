using System.Globalization;

namespace XaiverRotation.Engine;

/// <summary>Session-only receipt for the single stock BMR animation-lock option.
/// No game timing fields, no action submission, no persistent provider settings.</summary>
public sealed class XaiverBmrAnimationLockLease
{
    public const string EnabledPath = "actions.tweaks.RemoveAnimationLockDelay";
    public const string DelayPath = "actions.tweaks.AnimationLockDelayMax";
    public const string ConflictProtectionPath = "actions.tweaks.ActivateAnticheat";

    public string Owner { get; } = "XaiverRotation.Queue.AnimationLock." + Guid.NewGuid().ToString("N");
    public bool Pending { get; private set; }
    public bool Active { get; private set; }

    public static bool IsCompetingName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        var normalized = string.Concat(name.Where(char.IsLetterOrDigit));
        return normalized.Contains("NoClippy", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("XivAlexander", StringComparison.OrdinalIgnoreCase);
    }

    public static bool ValidDelay(string? value, out int milliseconds) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out milliseconds) &&
        milliseconds is >= 20 and <= 50;

    public bool Acquire(Func<bool?> read, Func<string, bool> set, Func<string, int> clear)
    {
        if (Pending) return false;
        try
        {
            // An already enabled external setting is never claimed or changed by Xaiver.
            if (read() != false) return false;
            // An exception could happen after the provider changed the value.
            Pending = true;
            if (set(Owner) && read() == true)
            {
                Active = true;
                return true;
            }
        }
        catch { }
        Release(clear);
        return false;
    }

    public bool Release(Func<string, int> clear)
    {
        Active = false;
        if (!Pending) return true;
        try
        {
            if (clear(Owner) < 0) return false;
            ForgetProvider();
            return true;
        }
        catch { return false; }
    }

    public void ForgetProvider() { Active = false; Pending = false; }
}
