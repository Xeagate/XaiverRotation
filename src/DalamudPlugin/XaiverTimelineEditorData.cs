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
