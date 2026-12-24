using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverManualChannelTests
{
    public static void Run()
    {
        (uint Job, uint Status)[] channels = [(19,1175),(33,848),(34,1231),(31,1205),(38,1827)];
        for (uint job = 0; job <= 43; job++)
        foreach (var channel in channels)
        {
            bool expected = job == channel.Job;
            if (XaiverManualChannelPolicy.Active(job, channel.Status, 100, 100, 1) != expected ||
                XaiverManualChannelPolicy.Active(job, channel.Status, 101, 100, 1) ||
                XaiverManualChannelPolicy.Active(job, channel.Status, 0, 0, 1) ||
                XaiverManualChannelPolicy.Active(job, channel.Status, 100, 100, 0) ||
                XaiverManualChannelPolicy.Active(job, channel.Status, 100, 100, -1) ||
                XaiverManualChannelPolicy.Active(job, channel.Status, 100, 100, float.NaN) ||
                XaiverManualChannelPolicy.Active(job, channel.Status, 100, 100, float.PositiveInfinity))
                throw new Exception("manual channel must match the local job, status, source and active duration");
        }
        Console.WriteLine("PASS: all five manual channels; job/source/expired/nonfinite isolation.");
    }
}
