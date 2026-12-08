using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

public enum XaiverOpenerSkillSlot { Countdown, Gcd, Weave }

/// <summary>Validates the per-job, data-only opener store independently of live playback.</summary>
public static class XaiverJobOpenerDraft
{
    public static XaiverTimelineDraft Create(uint job, string displayName)
    {
        CheckJob(job);
        var draft = XaiverTimelineDraft.NewOpener();
        ((JsonObject)draft.Root["Meta"]!)["JobId"] = job;
        draft.Root["title"] = $"{displayName}起手";
        return draft;
    }

    public static XaiverTimelineDraft Open(uint job, string source)
    {
        var draft = XaiverTimelineDraft.Open(source);
        _ = Serialize(job, draft);
        return draft;
    }

    public static string Serialize(uint job, XaiverTimelineDraft draft)
    {
        CheckJob(job);
        if (draft.Format != XaiverTimelineDraftFormat.Opener ||
            !uint.TryParse(XaiverTimelineDraft.Text(draft.Root["Meta"] as JsonObject, "JobId"),
                NumberStyles.None, CultureInfo.InvariantCulture, out var scope) || scope != job)
            throw new FormatException("這份起手草稿不屬於目前職業。");
        if (draft.Root["executeOpener"] is not JsonValue value ||
            !value.TryGetValue<bool>(out var execute) || execute)
            throw new FormatException("職業起手草稿只能儲存規劃，不能啟用自動執行。");
        if (draft.Validate().Job != job)
            throw new FormatException("無法驗證起手草稿的職業範圍。");
        return draft.ToJson();
    }

    // The localized label is for cues only; the selected action row is the persisted identity.
    public static bool ApplySkillSelection(JsonObject row, XaiverOpenerSkillSlot slot, uint actionId, string label)
    {
        if (actionId >= 1_000_000 || actionId != 0 && string.IsNullOrWhiteSpace(label)) return false;
        var key = slot switch
        {
            XaiverOpenerSkillSlot.Gcd => "gcd",
            XaiverOpenerSkillSlot.Weave or XaiverOpenerSkillSlot.Countdown => "name",
            _ => throw new ArgumentOutOfRangeException(nameof(slot)),
        };
        if (actionId == 0)
        {
            if (!row.Remove("actionId")) return false;
            row[key] = slot switch
            {
                XaiverOpenerSkillSlot.Gcd => "未指定 GCD",
                XaiverOpenerSkillSlot.Weave => "未指定插技",
                _ => "未指定倒數技能",
            };
        }
        else
        {
            row["actionId"] = actionId;
            row[key] = label;
            if (slot == XaiverOpenerSkillSlot.Countdown)
            {
                row.Remove("itemId");
                row.Remove("hq");
            }
        }
        return true;
    }

    public static (bool Enabled, int PrecastLeadMs) Preferences(XaiverTimelineDraft draft)
    {
        var node = draft.Root["xaiverOpenerPreferences"] as JsonObject;
        var enabled = node?["enabled"] is JsonValue toggle && toggle.TryGetValue<bool>(out var on) && on;
        var lead = node?["precastLeadMs"] is JsonValue milliseconds && milliseconds.TryGetValue<int>(out var ms)
            ? Math.Clamp(ms, 51, 120_000) : 1500;
        return (enabled, lead);
    }

    public static void SetPreferences(XaiverTimelineDraft draft, bool enabled, int precastLeadMs)
    {
        draft.Root["xaiverOpenerPreferences"] = new JsonObject
        {
            ["enabled"] = enabled,
            ["precastLeadMs"] = Math.Clamp(precastLeadMs, 51, 120_000),
        };
    }

    public static JsonObject? QuickCountdown(XaiverTimelineDraft draft, bool potion)
    {
        if (draft.Root["countdown"] is not JsonArray countdown) return null;
        var key = potion ? "potion" : "skill";
        return countdown.OfType<JsonObject>().FirstOrDefault(row => XaiverTimelineDraft.Text(row, "xaiverQuickSlot") == key);
    }

    public static JsonObject AddQuickCountdown(XaiverTimelineDraft draft, bool potion)
    {
        if (QuickCountdown(draft, potion) is { } existing) return existing;
        if (draft.Root["countdown"] is not JsonArray countdown || countdown.Count >= 20)
            throw new FormatException("每份起手最多可新增 20 筆倒數項目。");
        var row = new JsonObject
        {
            ["xaiverQuickSlot"] = potion ? "potion" : "skill",
            ["name"] = potion ? "開場爆發藥" : "倒數技能",
            ["secondsRemaining"] = 4,
        };
        countdown.Add(row);
        return row;
    }

    public static void ApplyPrecastLead(XaiverTimelineDraft draft)
    {
        if (QuickCountdown(draft, potion: false) is not { } row)
            throw new FormatException("請先新增倒數技能。");
        row["secondsRemaining"] = Preferences(draft).PrecastLeadMs / 1000d;
        row["precast"] = true;
    }

    private static void CheckJob(uint job)
    {
        if (job == 0 || XaiverRoleLab.Find(job).Row == 0)
            throw new FormatException("此職業不支援起手編輯。");
    }
}
