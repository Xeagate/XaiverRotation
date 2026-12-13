using System.Globalization;

namespace XaiverRotation.Engine;

/// <summary>One narrow, read-only ACT Network Log contract. No live transport, JS or game actions.</summary>
public sealed class XaiverActO4sHints
{
    public const uint TerritoryId = 698;
    public const int MaxReplayCharacters = 1_000_000;
    public const int MaxReplayHints = 100;
    private const int MaxLogLine = 2048;
    private static readonly string[] ActDates = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", "yyyy-MM-dd'T'HH:mm:sszzz"];
    private readonly Dictionary<(uint Source, uint Action), DateTimeOffset> lastHints = [];
    private uint currentZone;
    private DateTimeOffset? zoneChangedAt;

    public enum Mechanic { PyreticStop, FreezingMove, LightningGetOut }

    public readonly record struct Hint(DateTimeOffset At, uint CastId, Mechanic Mechanic)
    {
        public string Label => Mechanic switch
        {
            XaiverActO4sHints.Mechanic.PyreticStop => "火：停止移動",
            XaiverActO4sHints.Mechanic.FreezingMove => "冰：保持移動",
            XaiverActO4sHints.Mechanic.LightningGetOut => "雷：遠離",
            _ => string.Empty,
        };
    }

    public sealed record ReplayResult(IReadOnlyList<Hint> Hints, int Matched, int IgnoredOrInvalid);

    public static ReplayResult Replay(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxReplayCharacters)
            throw new FormatException("請貼上不超過 100 萬字元的 ACT Network Log。");

        var observer = new XaiverActO4sHints();
        var hints = new List<Hint>();
        var matched = 0;
        var ignored = 0;
        using var reader = new StringReader(text.TrimStart('\uFEFF'));
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (observer.Observe(line) is { } hint)
            {
                matched++;
                if (hints.Count < MaxReplayHints) hints.Add(hint);
            }
            else ignored++;
        }
        return new(hints.AsReadOnly(), matched, ignored);
    }

    public void ObserveZone(uint zone, DateTimeOffset at)
    {
        if (zone == 0 || zone == currentZone || (zoneChangedAt is { } previous && at < previous)) return;
        currentZone = zone;
        zoneChangedAt = at;
        lastHints.Clear();
    }

    /// <summary>A hint requires a preceding valid territory record from the same source session.</summary>
    public Hint? Observe(string line, DateTimeOffset? receivedAt = null)
    {
        if (line.Length > MaxLogLine || !(line.StartsWith("01|", StringComparison.Ordinal) ||
            line.StartsWith("20|", StringComparison.Ordinal))) return null;
        var f = line.Split('|');
        if (f.Length < 4 || !DateTimeOffset.TryParseExact(f[1], ActDates, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var at)) return null;

        if (receivedAt is { } now && (now - at > TimeSpan.FromSeconds(8) || at - now > TimeSpan.FromSeconds(2)))
            return null;

        // Date comparison uses the instant (logs may include an offset). A delayed zone record
        // cannot re-open a prior territory after a later known transition.
        if (zoneChangedAt is { } zoneTime && at < zoneTime) return null;
        if (f[0] == "01")
        {
            if (f.Length is not (4 or 5) || !TryHex(f[2], out var zone) || zone == 0) return null;
            ObserveZone(zone, at);
            return null;
        }

        if (f.Length is not (13 or 14) || currentZone != TerritoryId ||
            !TryHex(f[2], out var source) || source is < 0x40000000 or >= 0x50000000 ||
            !IsExdeath(f[3]) || !TryHex(f[4], out var action)) return null;

        var mechanic = action switch
        {
            0x23FB => (Mechanic?)Mechanic.PyreticStop,
            0x23FC => Mechanic.FreezingMove,
            0x23FD => Mechanic.LightningGetOut,
            _ => null,
        };
        if (mechanic is null) return null;
        var key = (source, action);
        if (lastHints.TryGetValue(key, out var last) && at <= last) return null;
        if (lastHints.Count >= 128 && !lastHints.ContainsKey(key)) return null;
        lastHints[key] = at;
        return new(at, action, mechanic.Value);
    }

    private static bool TryHex(string field, out uint value)
    {
        value = 0;
        return field.Length is >= 1 and <= 8 &&
            uint.TryParse(field, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }

    // Exact aliases from the pinned O4S trigger set's timeline replacements; never match Neo.
    private static bool IsExdeath(string name)
        => name is "Exdeath" or "エクスデス" or "艾克斯迪司" or "\uC5D1\uC2A4\uB370\uC2A4";
}
