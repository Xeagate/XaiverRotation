using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace XaiverRotation.Engine;

public sealed record XaiverPublicListSource(string Label, string Repository, string Revision, string FileName,
    bool UsesVfxPaths, int ExpectedCount, string GitBlob)
{
    public string Link => $"https://github.com/{Repository}/blob/{Revision}/{FileName}";
    internal Uri RawUri => new($"https://raw.githubusercontent.com/{Repository}/{Revision}/{FileName}");
}

public sealed record XaiverPublicListEntry(uint? Id, string Display);
public sealed record XaiverPublicListSnapshot(DateTimeOffset DownloadedAtUtc,
    IReadOnlyList<IReadOnlyList<XaiverPublicListEntry>> Lists);

// Reference-only. Not called by a rotation, a combat event, or a background timer.
public sealed class XaiverPublicListCenter(string cacheFile)
{
    private const int MaxListBytes = 64 * 1024;
    private const int MaxCacheBytes = 768 * 1024;
    private const string IdRepo = "aeassist-acr/Resource";
    private const string IdRevision = "d5313f30df88570497d564714abc733a37daf565";
    private const string VfxRepo = "AEAssistDev/Resources";
    private const string VfxRevision = "5b7d1e2f29d81a21dba3bb1f11cd7186e94cbced";
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseDefaultCredentials = false,
        AutomaticDecompression = DecompressionMethods.None,
    }) { Timeout = TimeSpan.FromSeconds(12) };

    public static IReadOnlyList<XaiverPublicListSource> Sources { get; } = Array.AsReadOnly<XaiverPublicListSource>(
    [
        new("範圍傷害（AID）", IdRepo, IdRevision, "AoeActions.json", false, 2015, "13577281b650fa1d2f5f19db30764828977d3fb4"),
        new("死刑（AID）", IdRepo, IdRevision, "TankDeathSentence.json", false, 599, "744fcf504deaa24eaf5efce60c4515e1fb588e29"),
        new("無敵（SID）", IdRepo, IdRevision, "InvincibleStatus.json", false, 32, "5dbc614a8cd1d60b2e4435eb5078fb2a226fc6ed"),
        new("停手（SID）", IdRepo, IdRevision, "NoCastingStatus.json", false, 25, "5b7481994ba7bdecb1ea557f0591d99483259e2a"),
        new("多段分攤（VFX）", VfxRepo, VfxRevision, "MultiHitSharedVfx.json", true, 7, "6bbf0b1dba7fe75c8e8b535c27ef20217f65bbe1"),
        new("分攤（VFX）", VfxRepo, VfxRevision, "SharedDamageVfx.json", true, 16, "aaae9d03812ff1237e56b643654a686a687ff9c3"),
        new("分散（VFX）", VfxRepo, VfxRevision, "SpreadDamageVfx.json", true, 4, "dd175d32129853f674d73c5d9f2a7b01c3f9802c"),
        new("死刑（VFX）", VfxRepo, VfxRevision, "TankBusterVfx.json", true, 11, "ab217cff794016cb87831cabd648b7dcdeecb250"),
    ]);

    public static string DefaultCachePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "XaiverRotation", "OnlineData", "ae-pinned-v1.json");

    private sealed record Cache(DateTimeOffset DownloadedAtUtc, byte[][] Blobs);

    public XaiverPublicListSnapshot? TryReadCache()
    {
        try
        {
            var fi = new FileInfo(cacheFile);
            if (!fi.Exists || fi.Length is <= 0 or > MaxCacheBytes) return null;
            using var stream = fi.OpenRead();
            if (stream.Length is <= 0 or > MaxCacheBytes) return null;
            var bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1) return null;
            var cache = JsonSerializer.Deserialize<Cache>(bytes);
            return cache is null || cache.DownloadedAtUtc == default ? null : Verify(cache);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return null;
        }
    }

    public Task<XaiverPublicListSnapshot> RefreshAsync(CancellationToken cancellationToken = default) =>
        RefreshFromAsync(DownloadAsync, cancellationToken);

    // Testable protocol boundary. Fixtures never contact the network.
    internal async Task<XaiverPublicListSnapshot> RefreshFromAsync(
        Func<XaiverPublicListSource, CancellationToken, Task<byte[]>> fetch, CancellationToken cancellationToken = default)
    {
        var blobs = await Task.WhenAll(Sources.Select(s => fetch(s, cancellationToken))).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var cache = new Cache(DateTimeOffset.UtcNow, blobs);
        var verified = Verify(cache);
        var data = JsonSerializer.SerializeToUtf8Bytes(cache);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(cacheFile))!);
        var tmp = cacheFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(tmp, data, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tmp, cacheFile, overwrite: true);
        }
        finally { File.Delete(tmp); }
        return verified;
    }

    private static XaiverPublicListSnapshot Verify(Cache cache)
    {
        if (cache.Blobs is null || cache.Blobs.Length != Sources.Count)
            throw new InvalidDataException("Invalid reference snapshot.");
        var lists = Sources.Select((source, index) => Parse(source, cache.Blobs[index])).ToArray();
        return new(cache.DownloadedAtUtc, Array.AsReadOnly(lists));
    }

    public static IReadOnlyList<XaiverPublicListEntry> Parse(XaiverPublicListSource source, byte[] bytes)
    {
        if (bytes is null || bytes.Length is <= 0 or > MaxListBytes)
            throw new InvalidDataException("Reference size is out of bounds.");
        // Git's blob identity ties these exact bytes to the fixed reviewed commit.
        var header = Encoding.ASCII.GetBytes($"blob {bytes.Length.ToString(CultureInfo.InvariantCulture)}\0");
        var gitObject = new byte[header.Length + bytes.Length];
        header.CopyTo(gitObject, 0);
        bytes.CopyTo(gitObject, header.Length);
        if (!Convert.ToHexString(SHA1.HashData(gitObject)).Equals(source.GitBlob, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Reference file does not match its approved Git blob.");
        using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 2 });
        if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() != source.ExpectedCount)
            throw new InvalidDataException("Unexpected reference count or format.");
        var items = new List<XaiverPublicListEntry>(source.ExpectedCount);
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            string label;
            uint? id = null;
            if (source.UsesVfxPaths)
            {
                label = item.ValueKind == JsonValueKind.String ? item.GetString()! : "";
                if (label.Length is < 5 or > 160 || !label.StartsWith("vfx/", StringComparison.Ordinal) ||
                    label.EndsWith('/') || label.Contains("//", StringComparison.Ordinal) ||
                    !label.All(c => char.IsAsciiLetterOrDigit(c) || c is '/' or '_' or '-'))
                    throw new InvalidDataException("Invalid VFX prefix.");
            }
            else
            {
                if (item.ValueKind != JsonValueKind.Number || !item.TryGetUInt32(out var number) || number == 0)
                    throw new InvalidDataException("Invalid game data ID.");
                id = number;
                label = number.ToString(CultureInfo.InvariantCulture);
            }
            if (!unique.Add(label)) throw new InvalidDataException("Duplicate reference entry.");
            items.Add(new(id, label));
        }
        return Array.AsReadOnly(items.ToArray());
    }

    private static async Task<byte[]> DownloadAsync(XaiverPublicListSource source, CancellationToken cancellationToken)
    {
        // Only an allowlisted public GET; no telemetry, cookies, account credentials, or user query.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        using var response = await Client.GetAsync(source.RawUri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is <= 0 or > MaxListBytes)
            throw new InvalidDataException("Reference size is out of bounds.");
        using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var output = new MemoryStream();
        var buffer = new byte[4096];
        while (true)
        {
            var read = await stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
            if (read == 0) break;
            if (output.Length + read > MaxListBytes) throw new InvalidDataException("Reference exceeded limit.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }
}
