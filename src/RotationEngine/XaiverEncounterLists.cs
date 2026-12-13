using System.Text.Json;

namespace XaiverRotation.Engine;

/// <summary>Display tags, never a combat or movement policy.</summary>
public static class XaiverEncounterLists
{
    public enum Category { Invulnerable, Priority, Dispellable, NoCasting, Tankbuster, Area, Knockback, StopCast }
    public const int Limit = 4096;
    public static bool IsStatus(Category kind) =>
        kind is Category.Invulnerable or Category.Priority or Category.Dispellable or Category.NoCasting;

    // Small Xaiver starter sets. A list entry alone is not a mechanic instruction.
    public static uint[] Defaults(Category kind) => kind switch
    {
        Category.Invulnerable => [325, 394],
        Category.Priority => [1384, 5546],
        Category.Dispellable => [910],
        Category.NoCasting => [960],
        Category.Tankbuster => [9405, 9897, 9910, 9941],
        Category.Area => [9404, 9409, 9414],
        Category.Knockback => [9400],
        Category.StopCast => [9407],
        _ => [],
    };

    public static bool Matches(string filter, uint id, string name)
    {
        filter = filter.Trim();
        return filter == "" || name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || id.ToString(System.Globalization.CultureInfo.InvariantCulture).Contains(filter, StringComparison.Ordinal);
    }

    // Only a user-triggered, bounded ID-array import. No files, URLs, commands or expressions.
    public static uint[]? Merge(IEnumerable<uint> current, string? raw, Func<uint, bool> known)
    {
        if (raw is not { Length: > 0 and <= 65536 }) return null;
        try
        {
            using var document = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() is < 1 or > Limit) return null;
            var result = new SortedSet<uint>(current);
            foreach (var item in root.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Number || !item.TryGetUInt32(out var id) ||
                    id == 0 || !known(id)) return null;
                result.Add(id);
                if (result.Count > Limit) return null;
            }
            return [.. result];
        }
        catch (JsonException) { return null; }
    }
}
