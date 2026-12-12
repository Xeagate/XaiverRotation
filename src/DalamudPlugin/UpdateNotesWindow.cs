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
        : base("版本更新###XaiverUpdateNotes", ImGuiWindowFlags.NoCollapse)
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
        // This window is drawn inside Plugin.DrawWindowsCore's Traditional
        // Chinese font scope. Keep the same face for headings and body.
        var entry = Array.Find(notes, item => item.Version == version);
        DrawWrapped(entry?.Title ?? "版本更新");
        ImGui.TextDisabled(string.IsNullOrWhiteSpace(entry?.Date) ? $"版本 {version}" : $"版本 {version}   {entry.Date}");
        ImGui.Separator();

        var footerReserve = ImGui.GetFrameHeightWithSpacing() + 2 * ImGui.GetStyle().ItemSpacing.Y;
        try
        {
            if (XaiverWindowSurface.BeginRegion("XaiverUpdateNotesBody", new Vector2(0, -footerReserve), false, 0.34f))
            {
                DrawBanner();
                if (entry is null)
                    DrawWrapped("插件已更新，本版未附詳細說明。");
                else
                {
                    DrawSection("修正", entry.Fixes);
                    DrawSection("變更", entry.Changes);
                    DrawSection("驗證狀態", entry.Testing);
                }
            }
        }
        finally { ImGui.EndChild(); }

        ImGui.Separator();
        var remaining = ImGui.GetContentRegionAvail().X;
        var buttonWidth = MathF.Min(MathF.Max(1, remaining),
            MathF.Max(118, ImGui.CalcTextSize("知道了").X + 2 * ImGui.GetStyle().FramePadding.X));
        if (remaining > buttonWidth)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + remaining - buttonWidth);
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(.55f, .16f, .26f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(.67f, .20f, .31f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(.45f, .12f, .20f, 1f));
        bool accepted;
        try { accepted = ImGui.Button("知道了", new Vector2(buttonWidth, 0)); }
        finally { ImGui.PopStyleColor(3); }
        if (accepted)
        {
            MarkRead();
            IsOpen = false;
        }
    }

    private void DrawBanner()
    {
        if (bannerFailureReported) return;
        try
        {
            const float aspect = 964f / 292f;
            var width = MathF.Min(ImGui.GetContentRegionAvail().X, 118f * aspect);
            if (width > 0 && Plugin.Textures.GetFromManifestResource(typeof(UpdateNotesWindow).Assembly, BannerResource)
                .TryGetWrap(out var banner, out _))
            {
                ImGui.Image(banner.Handle, new Vector2(width, width / aspect));
                ImGui.Spacing();
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"更新公告橫幅無法顯示：{ex.Message}");
            bannerFailureReported = true;
        }
    }

    private static void DrawWrapped(string text)
    {
        ImGui.PushTextWrapPos(0f);
        try { ImGui.TextUnformatted(text); }
        finally { ImGui.PopTextWrapPos(); }
    }

    private static void DrawSection(string heading, string[]? items)
    {
        if (items is not { Length: > 0 }) return;
        ImGui.TextUnformatted(heading);
        ImGui.Separator();
        foreach (var item in items)
            if (!string.IsNullOrWhiteSpace(item))
                DrawWrapped($"- {item}");
        ImGui.Spacing();
    }

    public sealed record ReleaseNote(string Version, string Date, string Title, string[] Fixes,
        string[] Changes, string[] Testing);
}
