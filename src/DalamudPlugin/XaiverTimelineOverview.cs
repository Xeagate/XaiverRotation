using System.Text.Json.Nodes;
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

    // Count only overrides present at this node, never the player's inherited defaults.
    internal static string OptionSummary(JsonObject action)
    {
        int on = 0, off = 0;
        if (action["Options"] is JsonArray rows)
        {
            foreach (var row in rows)
            {
                if (row is not JsonObject option || option["Enabled"] is not JsonValue value ||
                    !value.TryGetValue<bool>(out var enabled)) return "戰技選項｜請檢查格式";
                if (enabled) on++; else off++;
            }
        }
        var kind = on + off > 1 ? "批次" : "戰技選項";
        return $"{kind}｜開 {on}／關 {off}";
    }
}
