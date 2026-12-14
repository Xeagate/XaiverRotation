using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Kind = XaiverRotation.Engine.XaiverEncounterLists.Category;

namespace XaiverRotation.Engine;

// Exact, user-triggered cache reads. No network, external code, installation path scan,
// uploads, bundled lists, or persistence of original cache files.
public static class XaiverAeListSource
{
    private const int MaxBytes = 32768;

    public static uint[]? ReadLocal(Kind kind)
    {
        var pin = kind switch
        {
            Kind.Invulnerable => ("InvincibleStatus.json", 32, "6A8A830790C5DB24E7318AA170216037500665D97D11D3EAAA39520666C5172A"),
            Kind.NoCasting => ("NoCastingStatus.json", 25, "4A692939BF2400ACF5FA4EC1F28C3FCE1A3995BD3029B625E11FC8277DA8C2C2"),
            Kind.Tankbuster => ("TankDeathSentence.json", 599, "E4428DC5E4E69CF159F9816D2CDC0A6512DF129DBF4BC06B329EACCE2F1680F3"),
            Kind.Area => ("AoeActions.json", 2015, "5379CF79A8A6C65A1B21B017CE1D93C34463BDA50D8C1881F34B01277A30EBBB"),
            _ => default
        };
        if (pin.Item1 is null) return null;
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(roaming)) return null;
        try
        {
            var folder = roaming;
            foreach (var part in new[] { "XIVLauncher", "pluginConfigs", "AEAssist4.Loader", "OnlineData" })
            {
                folder = Path.Combine(folder, part);
                if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return null;
            }
            var path = Path.Combine(folder, pin.Item1);
            if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) return null;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length is <= 0 or > MaxBytes) return null;
            var bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1) return null;
            return ParseVerified(new UTF8Encoding(false, true).GetString(bytes), pin.Item2, pin.Item3);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException
            or System.Security.SecurityException or NotSupportedException) { return null; }
    }

    // The pin covers only sorted IDs, not cache timestamps or ETags.
    public static uint[]? ParseVerified(string? raw, int expectedCount, string expectedDigest)
    {
        if (raw is not { Length: > 0 and <= MaxBytes } ||
            expectedCount is < 1 or > XaiverEncounterLists.Limit || expectedDigest is not { Length: 64 }) return null;
        try
        {
            using var doc = JsonDocument.Parse(raw.TrimStart('\uFEFF'), new JsonDocumentOptions { MaxDepth = 4 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !Unique(root, "formatVersion", out var format) || format.ValueKind != JsonValueKind.Number ||
                !format.TryGetInt32(out var version) || version != 1 ||
                !Unique(root, "revision", out var rev) || rev.ValueKind != JsonValueKind.Number ||
                !rev.TryGetInt32(out var revision) || revision != 1 ||
                !Unique(root, "payload", out var payload) || payload.ValueKind != JsonValueKind.Object ||
                !Unique(payload, "data", out var data) || data.ValueKind != JsonValueKind.Array ||
                data.GetArrayLength() != expectedCount)
                return null;
            var ids = new SortedSet<uint>();
            foreach (var entry in data.EnumerateArray())
                if (entry.ValueKind != JsonValueKind.Number || !entry.TryGetUInt32(out var id) ||
                    id == 0 || !ids.Add(id)) return null;
            var canonical = string.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture)));
            return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(canonical))) == expectedDigest
                ? [.. ids] : null;
        }
        catch (JsonException) { return null; }
    }

    private static bool Unique(JsonElement value, string name, out JsonElement element)
    {
        element = default;
        var found = false;
        foreach (var prop in value.EnumerateObject())
        {
            if (!prop.NameEquals(name)) continue;
            if (found) return false;
            found = true;
            element = prop.Value;
        }
        return found;
    }
}
