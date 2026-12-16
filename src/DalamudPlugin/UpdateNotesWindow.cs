using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Xaiver.Dalamud;

internal sealed class UpdateNotesWindow : Window
{
    private const string BannerResource = "Xaiver.Dalamud.Assets.UpdateNotesBanner.jpg";
    private const string NotesResource = "Xaiver.Dalamud.Assets.UpdateNotes.json";
    private readonly Configuration configuration;
    private readonly ReleaseNote[] notes;
    private readonly string version;
    private readonly bool firstInstall;
    private bool automaticOpportunityHandled;
    private bool bannerFailureReported;

    public UpdateNotesWindow(Configuration configuration, bool firstInstall)
        // The banner scales in both dimensions from available width. Reserve the scrollbar
        // gutter even on short notes so overflow cannot toggle the layout on alternating frames.
        : base("XaiverRotation｜版本更新###XaiverUpdateNotes",
            ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysVerticalScrollbar)
    {
        this.configuration = configuration;
        this.firstInstall = firstInstall;
        var assembly = typeof(UpdateNotesWindow).Assembly;
        version = assembly.GetName().Version?.ToString() ?? "";
        Size = new Vector2(680, 540);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(430, 370), MaximumSize = new Vector2(1100, 850),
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
        var width = ImGui.GetContentRegionAvail().X;
        try
        {
            if (!bannerFailureReported && width > 0 && Plugin.Textures.GetFromManifestResource(typeof(UpdateNotesWindow).Assembly, BannerResource)
                .TryGetWrap(out var banner, out _))
                ImGui.Image(banner.Handle, new Vector2(width, width * 292f / 964f));
            else
                ImGui.TextUnformatted("XaiverRotation｜版本更新公告");
        }
        catch (Exception ex)
        {
            if (!bannerFailureReported)
            {
                Plugin.Log.Warning($"更新公告橫幅無法顯示：{ex.Message}");
                bannerFailureReported = true;
            }
            ImGui.TextUnformatted("XaiverRotation｜版本更新公告");
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted($"本次更新  ·  v{version}");
        var entry = Array.Find(notes, item => item.Version == version);
        if (entry is null)
        {
            ImGui.TextWrapped("插件已更新。本版未附詳細更新說明。");
        }
        else
        {
            ImGui.TextWrapped($"{entry.Title}｜{entry.Date}");
            DrawSection("修正", entry.Fixes);
            DrawSection("變更", entry.Changes);
            DrawSection("驗證狀態", entry.Testing);
        }

        ImGui.Spacing();
        ImGui.Separator();
        const float buttonWidth = 118;
        var remaining = ImGui.GetContentRegionAvail().X;
        if (remaining > buttonWidth)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + remaining - buttonWidth);
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(.55f, .16f, .26f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(.67f, .20f, .31f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(.45f, .12f, .20f, 1f));
        bool accepted;
        try { accepted = ImGui.Button("知道了", new Vector2(buttonWidth, 32)); }
        finally { ImGui.PopStyleColor(3); }
        if (accepted)
        {
            MarkRead();
            IsOpen = false;
        }
    }

    private static void DrawSection(string heading, string[] items)
    {
        if (items.Length == 0) return;
        ImGui.TextUnformatted(heading);
        foreach (var item in items)
        {
            // Keep the marker outside the CJK word wrapper so it never occupies a line alone.
            ImGui.TextUnformatted("•");
            ImGui.SameLine(0, ImGui.GetFontSize() * .3f);
            ImGui.TextWrapped(item);
        }
        ImGui.Spacing();
    }

    public sealed record ReleaseNote(string Version, string Date, string Title, string[] Fixes,
        string[] Changes, string[] Testing);
}
