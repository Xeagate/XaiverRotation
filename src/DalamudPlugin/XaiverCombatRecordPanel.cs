using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Textures;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;
using Entry = XaiverRotation.Engine.XaiverCombatRecordFlow.Entry;

namespace Xaiver.Dalamud;

internal sealed class XaiverCombatRecordPanel(
    XaiverCombatTimeline timeline, Configuration configuration, CombatAutoRotation rotation)
{
    private readonly Dictionary<uint, (uint Category, uint Icon)> metadata = new();

    internal void Draw()
    {
        if (!XaiverPresentationOptions.ShowRecord(configuration.TimelineRecordCombatOnly,
            configuration.TimelineRecordActiveOnly, Plugin.Condition[ConditionFlag.InCombat], rotation.IsEnabled))
        {
            ImGui.TextWrapped("目前條件不顯示戰鬥紀錄。紀錄仍可累積；可在「設定 → 視窗與提示」調整。");
            return;
        }

        var snapshot = timeline.Snapshot();
        ImGui.TextUnformatted(snapshot.InCombat ? "目前戰鬥" : "最近一場戰鬥");
        ImGui.TextWrapped("只記錄 Xaiver 已送出且客戶端接受的技能。時間從進入戰鬥起算，不代表命中，也不包含手動施放、自動攻擊或被動效果。");
        if (snapshot.Entries.Count == 0)
        {
            ImGui.TextDisabled("目前沒有已送出的技能。");
            return;
        }

        var rows = snapshot.Entries.Select(entry =>
        {
            var (category, icon) = ReadMetadata(entry.Row);
            return new Entry(entry.ElapsedMilliseconds, entry.Row, entry.Name, category, icon);
        }).Where(entry => XaiverPresentationOptions.IncludeRecordRow(entry.Category,
            configuration.TimelineRecordShowAbilities)).ToArray();
        if (rows.Length == 0)
        {
            ImGui.TextDisabled("沒有符合顯示條件的紀錄。");
            return;
        }

        if (!ImGui.BeginTabBar("XaiverCombatRecordViews")) return;
        try
        {
            DrawTab("文字列表", () => DrawList(rows));
            DrawTab("圖示流程", () => DrawFlow(rows));
        }
        finally { ImGui.EndTabBar(); }
    }

    private static void DrawTab(string label, System.Action draw)
    {
        if (!ImGui.BeginTabItem(label)) return;
        try { draw(); } finally { ImGui.EndTabItem(); }
    }

    private void DrawList(IReadOnlyList<Entry> rows)
    {
        ImGui.TextDisabled("最新在上");
        var height = (ImGui.GetTextLineHeightWithSpacing() + 4) *
            XaiverPresentationOptions.Scale(configuration.TimelineRecordRowScale);
        if (!ImGui.BeginTable("XaiverCombatTimelineRows", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY |
            ImGuiTableFlags.SizingStretchProp, ImGui.GetContentRegionAvail())) return;
        try
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("經過時間");
            ImGui.TableSetupColumn("技能");
            ImGui.TableSetupColumn("類型");
            ImGui.TableHeadersRow();
            foreach (var entry in rows)
            {
                ImGui.TableNextRow(ImGuiTableRowFlags.None, height);
                ImGui.TableSetColumnIndex(0);
                ImGui.TextUnformatted(FormatTime(entry.ElapsedMilliseconds));
                ImGui.TableSetColumnIndex(1);
                ActionTimelineWindow.DrawCueText(UiZhTw.Label(entry.Name));
                ImGui.TableSetColumnIndex(2);
                ImGui.TextUnformatted(CategoryLabel(entry.Category));
            }
        }
        finally { ImGui.EndTable(); }
    }

    private static void DrawFlow(Entry[] latestFirst)
    {
        ImGui.TextDisabled("由左到右依時間排列。上方是插技，下方是武器技／法術；滑鼠移上圖示可查看技能與時間。");
        var available = ImGui.GetContentRegionAvail();
        var scale = Math.Clamp(ImGui.GetFontSize() / 16f, .75f, 2f);
        var minIcon = 34 * scale;
        var lead = 84 * scale;
        var tickSeconds = 3;
        var pxPerSec = Math.Max(49 * scale, (available.X - lead - 28 * scale) / 18f);
        var points = XaiverCombatRecordFlow.Build(latestFirst.Reverse(), pxPerSec, minIcon + 8 * scale);
        if (points.Length == 0) return;
        var upperTracks = points.Where(p => p.IsAbility).Select(p => p.Track + 1).DefaultIfEmpty(1).Max();
        var lowerTracks = points.Where(p => !p.IsAbility).Select(p => p.Track + 1).DefaultIfEmpty(1).Max();
        var gap = minIcon + ImGui.GetFontSize() + 8 * scale;
        var upperY = 19 * scale;
        var lowerY = upperY + upperTracks * gap + 16 * scale;
        var axisY = lowerY + lowerTracks * gap + 12 * scale;
        var extent = Math.Max(18d, Math.Ceiling(points[^1].Entry.ElapsedMilliseconds / 1000d / tickSeconds) * tickSeconds);
        var innerWidth = lead + (float)extent * pxPerSec + minIcon;
        var contentHeight = axisY + 34 * scale;
        var chartHeight = Math.Min(contentHeight + 28 * scale, Math.Max(120 * scale, available.Y));
        var flags = ImGuiWindowFlags.HorizontalScrollbar;
        var child = ImGui.BeginChild("##XaiverCombatRecordFlow", new Vector2(0, chartHeight), true, flags);
        try
        {
            if (!child) return;
            var origin = ImGui.GetCursorScreenPos();
            var left = ImGui.GetWindowPos().X;
            var right = left + ImGui.GetWindowWidth();
            var trackX = origin.X + lead;
            var draw = ImGui.GetWindowDrawList();
            var textColor = ImGui.GetColorU32(ImGuiCol.Text);
            var dimColor = ImGui.GetColorU32(ImGuiCol.TextDisabled);
            var ink = ImGui.GetColorU32(ImGuiCol.Border);
            const uint abilityColor = 0xFFD5A5AB;
            const uint gcdColor = 0xFF8BB4E5;
            var axis = origin.Y + axisY;
            draw.AddLine(new(trackX, axis), new(trackX + (float)extent * pxPerSec, axis), dimColor);
            draw.AddText(origin + new Vector2(4 * scale, upperY + 5 * scale), abilityColor, "插技");
            draw.AddText(origin + new Vector2(4 * scale, lowerY + 5 * scale), gcdColor, "GCD");
            draw.AddLine(new(trackX, origin.Y + lowerY - 9 * scale),
                new(trackX + (float)extent * pxPerSec, origin.Y + lowerY - 9 * scale), ink);

            var firstTick = Math.Max(0, Math.Floor((left - trackX) / pxPerSec / tickSeconds) * tickSeconds);
            for (var seconds = firstTick; seconds <= extent; seconds += tickSeconds)
            {
                var x = trackX + (float)seconds * pxPerSec;
                if (x > right) break;
                draw.AddLine(new(x, axis - 4 * scale), new(x, axis + 4 * scale), dimColor);
                var label = FormatTime((long)(seconds * 1000), milliseconds: false);
                draw.AddText(new(x - ImGui.CalcTextSize(label).X / 2, axis + 6 * scale), dimColor, label);
            }

            var mouse = ImGui.GetMousePos();
            string? tooltip = null;
            foreach (var p in points)
            {
                var entry = p.Entry;
                var x = trackX + (float)(entry.ElapsedMilliseconds / 1000d * pxPerSec);
                if (x + minIcon < left) continue;
                if (x - minIcon > right) break;
                var y = origin.Y + (p.IsAbility ? upperY : lowerY) + p.Track * gap;
                var start = new Vector2(x - minIcon / 2, y);
                var end = start + new Vector2(minIcon);
                var color = p.IsAbility ? abilityColor : gcdColor;
                draw.AddLine(new(x, end.Y), new(x, axis), ink);
                if (entry.Icon != 0 &&
                    Plugin.Textures.TryGetFromGameIcon(new GameIconLookup { IconId = entry.Icon }, out var texture) &&
                    texture is not null && texture.TryGetWrap(out var wrap, out _) && wrap is not null)
                    draw.AddImage(wrap.Handle, start, end);
                else
                {
                    draw.AddRectFilled(start, end, ImGui.GetColorU32(ImGuiCol.FrameBg), 4 * scale);
                    draw.AddText(start + new Vector2(10, 6) * scale, textColor, "?");
                }
                draw.AddRect(start, end, color, 4 * scale);
                var label = UiZhTw.Label(entry.Name);
                var compact = label;
                for (var take = label.Length - 1; take > 0 && ImGui.CalcTextSize(compact).X > minIcon + 6 * scale; take--)
                    compact = label[..take] + "…";
                draw.AddText(new(x - ImGui.CalcTextSize(compact).X / 2, end.Y + 2 * scale), textColor, compact);
                if (mouse.X >= start.X && mouse.X <= end.X && mouse.Y >= start.Y && mouse.Y <= end.Y && ImGui.IsWindowHovered())
                    tooltip = $"{label}\n{FormatTime(entry.ElapsedMilliseconds)}｜{CategoryLabel(entry.Category)}";
            }
            ImGui.Dummy(new Vector2(innerWidth, contentHeight));
            if (tooltip is not null) ImGui.SetTooltip(tooltip);
        }
        finally { ImGui.EndChild(); }
    }

    private (uint Category, uint Icon) ReadMetadata(uint row)
    {
        if (metadata.TryGetValue(row, out var cached)) return cached;
        if (!Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(row, out var action)) return default;
        return metadata[row] = (action.ActionCategory.RowId, action.Icon);
    }

    private static string CategoryLabel(uint category) => category switch
    {
        2 => "法術", 3 => "武器技", 4 => "能力", 0 => "未分類", _ => "其他",
    };

    private static string FormatTime(long ms, bool milliseconds = true)
    {
        var basic = $"{ms / 60_000:00}:{ms / 1000 % 60:00}";
        return milliseconds ? $"{basic}.{ms % 1000:000}" : basic;
    }
}
