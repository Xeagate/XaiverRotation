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
    private readonly bool firstInstall;
    private bool automaticOpportunityHandled;

    public UpdateNotesWindow(Configuration configuration, bool firstInstall)
        : base("XaiverRotation｜版本更新###XaiverUpdateNotes", ImGuiWindowFlags.NoCollapse)
    {
        this.configuration = configuration;
        this.firstInstall = firstInstall;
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
        if (firstInstall)
        {
            MarkRead(); // Establish the baseline without displaying an update on a clean install.
            return;
        }
        if (Version.TryParse(version, out var current) &&
            (!Version.TryParse(configuration.LastReadUpdateVersion, out var read) || current > read))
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
        var entry = Array.Find(notes, item => item.Version == version);
        if (entry is null)
        {
            ImGui.TextWrapped("插件已更新。本版未附詳細更新說明。");
            return;
        }
        ImGui.TextWrapped($"{entry.Title}｜{entry.Date}");
        DrawSection("修正", entry.Fixes);
        DrawSection("變更", entry.Changes);
        DrawSection("驗證狀態", entry.Testing);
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
