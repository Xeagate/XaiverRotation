using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverTimelineOverview
{
    // Partial P5 cast evidence only. No projected B/D route, inferred downtime or hidden job overrides.
    internal static XaiverTimelineDraft MachinistReplay()
    {
        var draft = XaiverTimelineDraft.NewPtl();
        var meta = draft.Root["Meta"]!.AsObject();
        meta["Name"] = "機工｜P5 尾段節錄（僅提示）";
        meta["JobId"] = 31;
        var anchors = draft.Root["Anchors"]!.AsArray();
        var start = XaiverTimelineDraft.NewAnchor("末輪觀察起點", 1079.800, "None");
        anchors.Insert(1, start);
        anchors[2]!["Time"] = 1121;
        anchors[2]!["Name"] = "節錄結束（非擊殺）";
        draft.Root["Entries"]!.AsArray().Clear();

        void Lane(string name, params (int Ms, string Label)[] rows)
        {
            var serial = XaiverTimelineDraft.NewNode("serial");
            serial["Name"] = name;
            var steps = serial["Children"]!.AsArray();
            steps.Add(XaiverTimelineDraft.NewNode("condition")); // InCombat; no guessed boss ID
            var previous = 1079800;
            foreach (var (ms, label) in rows)
            {
                if (ms > previous)
                {
                    var delay = XaiverTimelineDraft.NewNode("delay");
                    delay["DelayMs"] = ms - previous;
                    steps.Add(delay);
                }
                var hint = XaiverTimelineDraft.NewNode("action");
                hint["Name"] = label;
                hint["Actions"]![0]!["Message"] = label;
                steps.Add(hint);
                previous = ms;
            }
            draft.AddEntry(start["Guid"]!.ToString(), name, serial);
        }

        Lane("女王｜熱量未知，電量為戰報推算",
            (1079800, "召喚女王｜推算 70 電"), (1086103, "女王首擊"),
            (1094553, "打樁槍"), (1097278, "王冠撞擊"), (1113011, "召喚女王｜推算 60 電"));
        Lane("120 秒爆發｜用藥與團輔",
            (1080381, "第四瓶爆發藥｜使用紀錄"), (1098439, "占卜開始"),
            (1101077, "野火施放"), (1111671, "野火狀態消失（非傷害判定）"), (1118419, "占卜結束"));
        Lane("工具技｜原軸，非換招試算",
            (1097412, "鑽頭"), (1099914, "空氣錨"), (1109928, "迴轉飛鋸"),
            (1112432, "掘地飛輪"));
        return draft;
    }

    internal static string State(XaiverTimelinePlayback playback, bool retry, bool rehearsal)
    {
        if (playback.Plan == null) return "尚未載入";
        if (rehearsal && playback.Plan.ReferenceOnly) return "離線演練";
        if (playback.IsDrkPendingLoad) return "原生減傷已允許，等待指定副本／脫戰";
        if (playback.IsDrkContinuousEnabled) return playback.InProgress
            ? "原生減傷本場執行中" : "原生減傷已允許，等待新戰鬥";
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

    internal static JsonObject NewBehavior(string kind, uint job, uint id = 0, string name = "")
    {
        if (XaiverRoleLab.Find(job).Row == 0) throw new System.ArgumentException("請先選擇戰鬥職業。");
        if (kind == "joboptions")
            return new JsonObject { ["Type"] = kind, ["JobId"] = job, ["Options"] = new JsonArray() };
        if (kind is not ("queueaction" or "forceaction" or "enqueueskillgroup" or "queueskill"))
            throw new System.ArgumentException("未支援的行為。");
        var skill = XaiverTimelineDraft.NewSkillHint(job, id, name);
        if (kind == "enqueueskillgroup")
        {
            skill["Type"] = "skillhint";
            return new JsonObject { ["Type"] = kind, ["JobId"] = job, ["Skills"] = new JsonArray(skill) };
        }
        skill["Type"] = kind;
        return skill;
    }
}
