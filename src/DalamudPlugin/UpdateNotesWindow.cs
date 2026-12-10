using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Xaiver.Dalamud;

internal sealed class UpdateNotesWindow : Window
{
    private const string NotesResource = "Xaiver.Dalamud.Assets.UpdateNotes.json";
    private readonly Configuration configuration;
    private readonly ReleaseNote[] notes;
    private readonly string version;
    private bool automaticOpportunityHandled;

    public UpdateNotesWindow(Configuration configuration)
        : base("XaiverRotation｜版本更新###XaiverUpdateNotes", ImGuiWindowFlags.NoCollapse)
    {
        this.configuration = configuration;
        var assembly = typeof(UpdateNotesWindow).Assembly;
        version = assembly.GetName().Version?.ToString() ?? "";
        Size = new Vector2(600, 480);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(390, 300), MaximumSize = new Vector2(1100, 850),
        };
        try
        {
            using var stream = assembly.GetManifestResourceStream(NotesResource);
            notes = stream is null ? [] : JsonSerializer.Deserialize<ReleaseNote[]>(stream) ?? [];
        }
        catch (Exception exception) when (exception is IOException or JsonException or NotSupportedException)
        {
            Plugin.Log.Warning($"無法讀取版本更新紀錄：{exception.Message}");
            notes = [];
        }
    }

    public void ShowUnread()
    {
        if (automaticOpportunityHandled) return;
        automaticOpportunityHandled = true;
        if (Version.TryParse(version, out var current) &&
            (!Version.TryParse(configuration.LastReadUpdateVersion, out var read) || current > read) &&
            Array.Exists(notes, entry => entry.Version == version))
            IsOpen = true;
    }

    public override void OnClose() => MarkRead();

    private void MarkRead()
    {
        automaticOpportunityHandled = true;
        if (!Version.TryParse(version, out var current) ||
            (Version.TryParse(configuration.LastReadUpdateVersion, out var read) && read >= current)) return;
        configuration.LastReadUpdateVersion = version;
        configuration.Save();
    }

    public override void Draw()
    {
        ImGui.TextUnformatted($"目前版本：v{version}");
        if (ImGui.Button("知道了"))
        {
            MarkRead();
            IsOpen = false;
            return;
        }
        ImGui.Separator();
        if (!ImGui.BeginTabBar("XaiverUpdateNotesTabs")) return;
        try
        {
            if (ImGui.BeginTabItem("更新紀錄"))
            {
                try { DrawHistory(); }
                finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("致謝"))
            {
                try
                {
                    ImGui.TextWrapped("感謝 Dalamud、開源社群與協助回報和驗收的玩家。第三方授權請參考插件套件附帶的授權與聲明檔案。");
                }
                finally { ImGui.EndTabItem(); }
            }
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawHistory()
    {
        if (!Array.Exists(notes, entry => entry.Version == version))
            ImGui.TextWrapped("此版本尚未附上更新說明；下列為歷史版本。");
        foreach (var entry in notes)
        {
            var installed = entry.Version == version;
            var title = $"v{entry.Version}｜{entry.Title}｜{entry.Date}{(installed ? "（目前版本）" : "")}###XaiverNotes-{entry.Version}";
            if (!ImGui.CollapsingHeader(title, installed ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None))
                continue;
            DrawSection("修正", entry.Fixes);
            DrawSection("變更", entry.Changes);
            DrawSection("驗證狀態", entry.Testing);
        }
    }

    private static void DrawSection(string heading, string[] items)
    {
        if (items.Length == 0) return;
        ImGui.TextUnformatted(heading);
        foreach (var item in items)
            ImGui.TextWrapped($"• {item}");
        ImGui.Spacing();
    }

    public sealed record ReleaseNote(string Version, string Date, string Title, string[] Fixes,
        string[] Changes, string[] Testing);
}
