using System.Security.Cryptography;
using System.Text;

namespace XaiverRotation.Engine;

// User-supplied reference files only. Never evaluate, download or persist source text.
public static class XaiverListSource
{
    public static string Url(bool statuses) => statuses ? XaiverStatusRegistry.Source :
        XaiverStatusRegistry.Source.Replace("/StatusLists.cs", "/ActionLists.cs", StringComparison.Ordinal);

    public static uint[][]? Parse(bool statuses, string? text)
    {
        if (statuses)
        {
            var s = XaiverStatusRegistry.TryReference(text);
            return s == null ? null : [s[32..65], s[29..32], s[..29], s[65..]];
        }
        if (text is not { Length: > 0 and <= 16384 }) return null;
        var raw = text.Trim().TrimStart('\uFEFF').Replace("\r\n", "\n");
        if (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))) !=
            "4E7A41A9ECF25910DAC056020FE8411A5441E7FE7024AE4AEB8D5411A22B2C65") return null;

        var ids = new List<uint>();
        uint value = 0;
        foreach (var c in raw)
        {
            if (char.IsAsciiDigit(c)) value = 10 * value + (uint)(c - '0');
            else if (value > 0) { ids.Add(value); value = 0; }
        }
        if (ids.Count != 928) return null;
        var a = ids.ToArray();
        return [a[850..881], a[..850], a[881..924], a[924..]];
    }
}
