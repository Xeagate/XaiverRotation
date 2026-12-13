using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Data handling for the native editor, independent of ImGui or a live game session.</summary>
internal static class XaiverTimelineEditorData
{
    // Keep the selected theme's hue; move towards white or black only as needed.
    // Opaque tab backgrounds keep the game scene from lowering label contrast.
    internal static Vector4 TabSurface(Vector4 surface, bool light)
    {
        static float Linear(float c) => c <= .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f);
        surface.W = 1;
        var limit = light ? Vector4.One : new Vector4(0, 0, 0, 1);
        for (var i = 0; i < 20; ++i)
        {
            var l = .2126f * Linear(surface.X) + .7152f * Linear(surface.Y) + .0722f * Linear(surface.Z);
            var contrast = light ? (l + .05f) / .05f : 1.05f / (l + .05f);
            if (contrast >= 4.6f) return surface;
            surface = Vector4.Lerp(surface, limit, .1f);
        }
        return limit;
    }

    internal static string JobOpenerExample(uint job, Func<uint, string?> clientKey, Func<string, string>? localize = null)
    {
        var rules = XaiverRotationEngine.FindPve(job) ?? throw new FormatException("請先指定戰鬥職業。");
        var lines = new StringBuilder();
        void Append(string key, bool weave = false, bool self = false, string? label = null)
        {
            var id = XaiverPveActionIdentity.OpenerRow(rules, key);
            if (id is not uint row || clientKey(row) != key)
                throw new FormatException($"無法核對 {rules.Code} 的 {key} 技能，未填入範例。");
            var kind = weave ? "OffGcd" : "Gcd";
            var name = label ?? localize?.Invoke(key) ?? key;
            if (name.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029')) name = key;
            lines.AppendLine($"new PAction({row}, ActionType.{kind}, ActionTargetType.{(self ? "Self" : "Target")}), // {name}");
        }

        if (job == 31)
        {
            lines.AppendLine($"// {rules.Code}｜{XaiverInCombatOpener.MachinistTitle}；零熱、零電。插技由實際狀態決定，未列入。");
            foreach (var step in XaiverInCombatOpener.MachinistSequence)
                Append(step switch
                {
                    XaiverMachinistOpener.AirAnchor => "Air Anchor",
                    XaiverMachinistOpener.Drill => "Drill",
                    XaiverMachinistOpener.ChainSaw => "Chain Saw",
                    XaiverMachinistOpener.Excavator => "Excavator",
                    _ => throw new FormatException("未支援的機工起手步驟。")
                }, label: XaiverInCombatOpener.Label(step));
        }
        else if (job == 34)
        {
            var steps = XaiverSamuraiOpeningSequence.Steps;
            if (steps[0] is not { Action: "Meikyo Shisui", Weave: true, Self: true })
                throw new FormatException("武士起手首步已變更，無法建立此範例。");
            lines.AppendLine("// SAM｜滿等單體，前提：已先開明鏡止水。清單不支援首個 GCD 之前的插技，首發明鏡需另行安排。");
            foreach (var step in steps.Skip(1))
                Append(step.Action, step.Weave, step.Self);
        }
        else
        {
            lines.AppendLine($"// {rules.Code}｜內建 PvE 開怪首招範例。後續依戰況決定，不是完整爆發軸。");
            Append(rules.StarterAction);
        }
        lines.AppendLine();
        lines.AppendLine("// 編輯：每行一招，先放 Gcd，再加 OffGcd。把技能 ID 換成該職業能用的招式。");
        lines.AppendLine(job == 31
            ? $"// 自身減傷語法（機工士策動範例）：new PAction({XaiverMachinistLivePolicy.TacticianRow}, ActionType.OffGcd, ActionTargetType.Self),"
            : "// 自身減傷語法（僅坦克鐵壁範例）：new PAction(7531, ActionType.OffGcd, ActionTargetType.Self),");
        lines.AppendLine("// 目標技能用 ActionTargetType.Target。檢查通過不代表等級、變身技能或時機可用。");
        lines.AppendLine("// 倒數爆發藥：轉成起手草稿 → 倒數（技能／物品）→ 新增倒數項目，物品 ID 填普通品質 ID、剩餘秒數填 2；高品質另勾 HQ。");
        lines.AppendLine("// 副本減傷：在副本草稿的時間軸編輯器選錨點 → 新增行為組 → 偏移 1 秒 → 加入技能佇列 → 選減傷。");
        lines.AppendLine("// 上面兩種操作由編輯器設定，PAction 不接受物品、時間錨點或戰鬥中用藥語法。");
        return lines.ToString();
    }

    internal static void ScopeOpenerExample(XaiverTimelineDraft opener, uint job)
    {
        var rules = XaiverRotationEngine.FindPve(job) ?? throw new FormatException("範例職業不受支援。");
        opener.Root["Meta"]!["JobId"] = job;
        opener.Root["title"] = $"{rules.Code} 自訂起手";
        opener.Validate();
    }

    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static byte[] EncodeDraft(string snapshot) => Utf8.GetBytes(snapshot);

    internal static (XaiverTimelineDraft Draft, XaiverTimelineFileOrigin Origin) ReadDraftFile(string path)
    {
        var (text, origin) = ReadTimelineFile(path);
        return (XaiverTimelineDraft.Open(text), origin);
    }

    internal static (string Text, XaiverTimelineFileOrigin Origin) ReadTimelineFile(string path)
    {
        using var stream = File.OpenRead(path);
        // Traditional Chinese can take three bytes per UTF-16 code unit.
        var maxBytes = Utf8.GetMaxByteCount(XaiverTimelinePlan.MaxJsonChars);
        if (stream.Length <= 0 || stream.Length > maxBytes)
            throw new FormatException("時間軸檔案須為 UTF-8 JSON，且不超過 100 萬字元。");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        var text = Utf8.GetString(bytes);
        if (text.Length > XaiverTimelinePlan.MaxJsonChars || stream.ReadByte() != -1)
            throw new FormatException("時間軸檔案超過 100 萬字元，或讀取時發生變更。");
        return (text, XaiverTimelineFileOrigin.Capture(path, bytes));
    }

    internal static void WriteNewDraftFile(string path, string snapshot)
    {
        if (File.Exists(path)) throw new FormatException("已有同名檔案，未覆蓋。請使用另一個檔名。");
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var temporary = Path.Combine(directory, $".Xaiver-{Guid.NewGuid():N}.tmp");
        var created = false;
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                using var writer = new StreamWriter(output, Utf8);
                writer.Write(snapshot);
            }
            File.Move(temporary, path, overwrite: false);
        }
        finally
        {
            // Never remove the destination, including when another process created it first.
            if (created && File.Exists(temporary)) File.Delete(temporary);
        }
    }

    internal static JsonObject ReadClipboardGroup(string source)
    {
        var paste = XaiverTimelineDraft.Open(source).Root;
        if (string.IsNullOrWhiteSpace(XaiverTimelineDraft.Text(paste, "Type")))
            throw new FormatException("剪貼簿不是節點群組。");
        // The document root, Entries array and entry object add three levels.
        if (ContainerDepth(paste) > 45)
            throw new FormatException("節點群組巢狀過深；貼入時間軸後會超出 JSON 上限。");
        return paste;
    }

    private static int ContainerDepth(JsonNode? node) => node switch
    {
        JsonObject obj => 1 + obj.Select(pair => ContainerDepth(pair.Value)).DefaultIfEmpty().Max(),
        JsonArray array => 1 + array.Select(ContainerDepth).DefaultIfEmpty().Max(),
        _ => 0
    };

    internal static bool CanBindEntry(JsonArray anchors, JsonObject anchor)
    {
        if (string.IsNullOrWhiteSpace(XaiverTimelineDraft.Text(anchor, "Guid")) ||
            XaiverTimelineDraft.Flag(anchor, "IsEndAnchor") ||
            XaiverTimelineDraft.Flag(anchor, "IsTechnicalAnchor") ||
            XaiverTimelineDraft.Flag(anchor, "IsCommentAnchor"))
            return false;
        var index = anchors.IndexOf(anchor);
        if (index < 0) return false;
        var next = anchors.Skip(index + 1).OfType<JsonObject>().FirstOrDefault(a =>
            !XaiverTimelineDraft.Flag(a, "IsTechnicalAnchor") && !XaiverTimelineDraft.Flag(a, "IsCommentAnchor"));
        return XaiverTimelineRuler.SpanMs(XaiverTimelineDraft.Seconds(anchor, "Time"),
            XaiverTimelineDraft.Seconds(next, "Time")) > 0;
    }

    internal static JsonObject? SingleAction(JsonObject node) =>
        node["Actions"] is JsonArray ? null : node["Action"] as JsonObject;

    internal static JsonObject? SingleCondition(JsonObject node) =>
        (node["Conditions"] is JsonArray conditions ? conditions.Count == 1 ? conditions[0] : null : node["Condition"]) as JsonObject;

    internal static (JsonObject Object, string Key) ResolveHintText(JsonObject action)
    {
        var parameters = action["Params"] as JsonObject;
        // Mirror the supported forms and precedence in XaiverTimelinePlan.
        static bool Displayable(JsonNode? value) => value?.GetValueKind() is JsonValueKind.String or JsonValueKind.Number;
        return Displayable(action["Message"]) ? (action, "Message")
            : Displayable(action["Text"]) ? (action, "Text")
            : parameters is not null && Displayable(parameters["message"]) ? (parameters, "message")
            : parameters is not null && Displayable(parameters["text"]) ? (parameters, "text")
            : (action, "Message");
    }

    internal static bool TryRowId(double input, out uint id)
    {
        if (double.IsFinite(input) && input >= 0 && input <= uint.MaxValue && input == Math.Truncate(input))
        { id = (uint)input; return true; }
        id = 0;
        return false;
    }
}
