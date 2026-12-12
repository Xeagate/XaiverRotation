using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverTimelineOverview
{
    internal static string State(XaiverTimelinePlayback playback, bool retry, bool rehearsal)
    {
        if (playback.Plan == null) return "尚未載入";
        if (rehearsal && playback.Plan.ReferenceOnly) return "離線演練";
        if (playback.InProgress) return "本場計時中";
        if (retry) return "等待重新預備";
        if (playback.IsArmed) return "已預備，等待進戰";
        if (playback.IsAutoFollowEnabled) return "自動跟隨，等待新戰鬥";
        return playback.Plan.ReferenceOnly ? "僅供參考" : "已載入，未啟用";
    }
}
