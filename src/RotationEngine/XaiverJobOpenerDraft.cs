using System.Globalization;
using System.Text.Json.Nodes;

namespace XaiverRotation.Engine;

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

    private static void CheckJob(uint job)
    {
        if (job == 0 || XaiverRoleLab.Find(job).Row == 0)
            throw new FormatException("此職業不支援起手編輯。");
    }
}
