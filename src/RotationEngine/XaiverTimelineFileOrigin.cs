using System.Security.Cryptography;

namespace XaiverRotation.Engine;

/// <summary>Provenance captured only when a real file is opened. Never infer a path from JSON.</summary>
public sealed class XaiverTimelineFileOrigin
{
    public string FullPath { get; }
    private readonly long length;
    private readonly byte[] digest;

    private XaiverTimelineFileOrigin(string fullPath, ReadOnlySpan<byte> imported)
    {
        FullPath = fullPath;
        length = imported.Length;
        digest = SHA256.HashData(imported);
    }

    public static XaiverTimelineFileOrigin Capture(string path, ReadOnlySpan<byte> imported) =>
        new(Path.GetFullPath(path), imported);

    /// <summary>Call only after user confirmation. A changed or redirected file is never deleted.</summary>
    public bool DeleteIfUnchanged()
    {
        try
        {
            var flags = File.GetAttributes(FullPath);
            if ((flags & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new IOException("原始檔目前是資料夾或捷徑，未刪除。");
            // Allow Windows to delete the verified file while the read handle is held;
            // competing writes to the content are not allowed during the check.
            using var input = new FileStream(FullPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (input.Length != length || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(input), digest))
                throw new IOException("原始檔在匯入後已變更，未刪除。請確認檔案內容後重新匯入再刪除。");
            File.Delete(FullPath);
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }
}
