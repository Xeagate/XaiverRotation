using System.Globalization;

namespace XaiverRotation.Engine;

/// <summary>Two allow-listed encounter effects; no raw event or actor name is retained.</summary>
public static class XaiverActSelfStatus
{
    public const uint O4sTerritory = 698, DmuTerritory = 1363;
    public const uint O4sBomb = 0x568, DmuBomb = 0x15AA;
    private static readonly string[] ActDates = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", "yyyy-MM-dd'T'HH:mm:sszzz"];

    // Kept as a reference token so an actor returning to the same duty cannot see an old status.
    public sealed record Scope(uint EntityId, uint Territory, DateTimeOffset ValidSince);
    public enum ConfirmedKind { Gained, Removed }
    public sealed record Observation(uint EffectId, ConfirmedKind Kind, DateTimeOffset At, DateTimeOffset? EstimatedEnd);

    public static bool IsSupportedTerritory(uint zone) => zone is O4sTerritory or DmuTerritory;
    public static bool IsPlayerId(uint id) => id is > 0 and < 0x40000000;

    public static Observation? Read(string line, Scope scope, DateTimeOffset receivedAt, DateTimeOffset confirmedActContext)
    {
        if (line.Length > 2048 || !(line.StartsWith("26|", StringComparison.Ordinal) ||
            line.StartsWith("30|", StringComparison.Ordinal))) return null;
        var f = line.Split('|');
        if (f.Length < (f[0] == "26" ? 12 : 10) ||
            !DateTimeOffset.TryParseExact(f[1], ActDates, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
            || at < scope.ValidSince || at < confirmedActContext || receivedAt - at > TimeSpan.FromSeconds(8)
            || at - receivedAt > TimeSpan.FromSeconds(2)
            || !TryHex(f[2], out var effect) || !TryHex(f[7], out var target) || target != scope.EntityId
            || !IsPlayerId(target)) return null;
        var expected = scope.Territory switch { O4sTerritory => O4sBomb, DmuTerritory => DmuBomb, _ => 0u };
        if (expected == 0 || effect != expected) return null;
        if (f[0] == "30") return new(effect, ConfirmedKind.Removed, at, null);
        if (!double.TryParse(f[4], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var duration)
            || !double.IsFinite(duration) || duration <= 0 || duration > 180) return null;
        return new(effect, ConfirmedKind.Gained, at, at.AddSeconds(duration));
    }

    private static bool TryHex(string field, out uint value)
    {
        value = 0;
        return field.Length is >= 1 and <= 8 &&
            uint.TryParse(field, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }
}
