using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineFileOriginTests
{
    internal static void Run()
    {
        var dir = Directory.CreateTempSubdirectory("xaiver-timeline-origin-");
        try
        {
            var path = Path.Combine(dir.FullName, "original.json");
            var other = Path.Combine(dir.FullName, "copy.ptl");
            var imported = """{"title":"first"}"""u8.ToArray();
            File.WriteAllBytes(path, imported);
            File.WriteAllBytes(other, imported);
            var origin = XaiverTimelineFileOrigin.Capture(path, imported);
            // Same size, changed bytes: neither this modified file nor the copy may be removed.
            File.WriteAllBytes(path, """{"title":"other"}"""u8.ToArray());
            try
            {
                origin.DeleteIfUnchanged();
                throw new Exception("A modified timeline was accepted for deletion.");
            }
            catch (IOException) { }
            if (!File.Exists(path) || !File.Exists(other))
                throw new Exception("Deletion guard removed a modified file or unrelated copy.");
            File.WriteAllBytes(path, imported);
            if (!origin.DeleteIfUnchanged() || File.Exists(path) || !File.Exists(other) || origin.DeleteIfUnchanged())
                throw new Exception("Only the exact imported file should be deleted; missing must be reported separately.");
        }
        finally { dir.Delete(true); }
    }
}
