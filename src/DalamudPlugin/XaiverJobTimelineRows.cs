using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Project only nodes consumed by the importer. Never treat reference metadata,
// countdown/openers or generic job options as ordinary castable skills.
internal static class XaiverJobTimelineRows
{
    internal sealed record Row(JsonObject? Skill, JsonObject? Clock, string Key, string Caption,
        uint Job, uint Action, bool Live, double Value);

    private static string Text(JsonObject node, string key) => XaiverTimelineDraft.Text(node, key);
    private static uint Id(JsonObject obj, string key) =>
        uint.TryParse(Text(obj, key), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;

    internal static List<Row> Read(XaiverTimelineDraft draft, XaiverTimelinePlan plan)
    {
        var result = new List<Row>();
        if (plan.IsUcobPldStMitigation || plan.ReferenceOnly || plan.ExecutesOpener) return result;
        static bool Enabled(JsonObject node) => XaiverTimelineDraft.Enabled(node);
        static IEnumerable<JsonObject> Items(JsonObject node, string many, string one) =>
            node[many] is JsonArray a ? a.OfType<JsonObject>() :
                node[one] is JsonObject item ? new[] { item } : Array.Empty<JsonObject>();

        void Skill(JsonObject action, JsonObject? clock, string key, string caption, bool grouped = false)
        {
            if (!Enabled(action)) return;
            string kind = grouped ? "skillhint" : Text(action, "Type").ToLowerInvariant();
            if (kind == "enqueueskillgroup" && action["Skills"] is JsonArray children)
            {
                foreach (var child in children.OfType<JsonObject>()) Skill(child, clock, key, caption, true);
                return;
            }
            bool live = kind is "queueaction" or "forceaction";
            if (!live && kind is not ("action" or "skillhint" or "enqueueskill" or "queueskill" or "forceskill")) return;
            uint job = Id(action, "JobId");
            if (job == 0 && !live && action["JobId"] == null) job = plan.Job;
            if (XaiverRoleLab.Find(job).Row == 0 || (plan.Job != 0 && job != plan.Job) || Id(action, "ActionId") == 0) return;
            result.Add(new(action, clock, key, caption, job, Id(action, "ActionId"), live,
                clock is null ? 0 : XaiverTimelineDraft.Seconds(clock, key)));
        }

        void Visit(JsonObject node, JsonObject? entry)
        {
            if (!Enabled(node)) return;
            string type = Text(node, "Type").ToLowerInvariant();
            if (type == "delay")
            {
                result.Add(new(null, node, "DelayMs", "序列延遲（毫秒）", plan.Job, 0, false, XaiverTimelineDraft.Seconds(node, "DelayMs")));
                return;
            }
            if (type == "condition")
            {
                var rules = Items(node, "Conditions", "Condition").Take(2).ToArray();
                if (rules.Length == 1 && Text(rules[0], "Type").Equals("CastStart", StringComparison.OrdinalIgnoreCase)
                    && Text(node, "Mode").ToLowerInvariant() is "" or "wait"
                    && rules[0]["Regex"] == null && rules[0]["Params"] == null && Id(rules[0], "ActionId") != 0
                    && !XaiverTimelineDraft.Flag(rules[0], "Immediate") && !XaiverTimelineDraft.Flag(rules[0], "Negate"))
                    result.Add(new(null, rules[0], "ActionId", "等待讀條 ID", plan.Job, 0, false, Id(rules[0], "ActionId")));
                return;
            }
            if (type is not ("serial" or "parallel" or "folder" or "action" or "")) return;
            if (type == "action")
                foreach (var item in Items(node, "Actions", "Action"))
                    Skill(item, entry, entry == null ? "" : "Offset", entry == null ? Text(node, "Name") : Text(entry, "Name"));
            if (node["Children"] is JsonArray children)
                foreach (var child in children.OfType<JsonObject>()) Visit(child, entry);
        }

        if (plan.IsObservedRaidPreview)
        {
            if (draft.Root["xaiverRaidBindings"] is JsonArray bindings)
                foreach (var binding in bindings.OfType<JsonObject>())
                    if (binding["Action"] is JsonObject action)
                        Skill(action, binding, "TriggerActionId", "副本讀條");
        }
        else if (draft.Format == XaiverTimelineDraftFormat.Ptl && draft.Root["Entries"] is JsonArray entries)
        {
            foreach (var entry in entries.OfType<JsonObject>())
                if (Enabled(entry) && (entry["EntryGroup"] ?? entry["EntryGroupDef"]) is JsonObject group)
                    Visit(group, entry);
        }
        else if (plan.Format == "相容觸發軸" && draft.Root["Root"] is JsonObject root) Visit(root, null);
        return result;
    }

    internal static XaiverTimelineDraft Edit(XaiverTimelineDraft draft, int index, uint job,
        uint territory, uint action, string label, double value, Func<uint, uint, bool, uint, bool> allowed)
    {
        var copy = XaiverTimelineDraft.Open(draft.ToJson());
        var before = copy.Validate();
        var rows = Read(copy, before);
        if (index < 0 || index >= rows.Count || before.Territory != territory || rows[index].Job != job)
            throw new FormatException("職業、副本或節點已變更，請重新選擇。");
        var row = rows[index];
        if (row.Skill is { } skill)
        {
            if (action is 0 or >= 1_000_000 || !allowed(job, action, row.Live, territory) ||
                string.IsNullOrWhiteSpace(label))
                throw new FormatException("此職業、副本等級或技能模式不支援該技能。");
            if (action != row.Action)
            {
                skill["ActionId"] = action;
                skill["Name"] = label.Trim();
            }
        }
        else if (action != 0) throw new FormatException("時間節點不能改成技能。");
        if (!double.IsFinite(value)) throw new FormatException("請輸入有效數字。");
        if (row.Clock is { } clock)
        {
            if (row.Key is "TriggerActionId" or "ActionId")
            {
                if (value < 1 || value > uint.MaxValue || value != Math.Truncate(value))
                    throw new FormatException("請輸入正整數讀條 ID。");
                clock[row.Key] = (uint)value;
            }
            else
            {
                if (value < 0 || value > (row.Key == "Offset" ? 3600 : 3600000) ||
                    (row.Key == "DelayMs" && value != Math.Truncate(value)))
                    throw new FormatException("時間超出範圍或延遲不是整數毫秒。");
                clock[row.Key] = value;
            }
        }
        var after = copy.Validate();
        if (after.Job != before.Job || after.Territory != before.Territory ||
            after.HasLiveSkillNodes != before.HasLiveSkillNodes || after.CanAutoFollowHints != before.CanAutoFollowHints ||
            after.RaidBindings.Count != before.RaidBindings.Count || after.CueCount != before.CueCount)
            throw new FormatException("套用會變更原始作用範圍、提示或執行權限。");
        return copy;
    }
}
