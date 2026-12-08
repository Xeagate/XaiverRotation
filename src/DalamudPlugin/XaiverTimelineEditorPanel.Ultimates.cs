using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private int ultimateEncounter, ultimatePhase, ultimateSegment;
    private readonly Dictionary<(int, int), IReadOnlyList<XaiverUltimateSegment>> ultimateCache = new();

    private void DrawUltimateLibrary()
    {
        ImGui.TextWrapped("每個絕本各有一條完整時間軸。開啟後，到「區間編輯器」點 Phase，可修改名稱、時間、機制提示與行為組，再另存 JSON。");
        ImGui.TextWrapped("同一片段內保留原始間隔；跳時、分支與狂暴也保留，但合併刻度不是實戰秒數。完整參考軸不會預備、播放或代放技能。");
        var entries = XaiverUltimateTimelines.Encounters;
        if (UltimateChoice("絕本", entries.Select(e => e.Name).ToArray(), ref ultimateEncounter))
            ultimatePhase = ultimateSegment = 0;
        var encounter = entries[ultimateEncounter];
        ImGui.BeginDisabled(jsonEdited);
        if (ImGui.Button("開啟完整時間軸（可編輯各 Phase）"))
            Attempt(() =>
            {
                Reset(XaiverUltimateTimelines.CreateFullDraft(encounter));
                status = "已開啟完整草稿。從 Phase 清單選區間，再點機制調整；不會替換已載入的時間軸。";
            });
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("複製 cactbot 原始時間軸")) ImGui.SetClipboardText(XaiverUltimateTimelines.ReadSource(encounter));
        ImGui.TextDisabled("來源：OverlayPlugin/cactbot v0.37.5；機制名稱保留原文。");
        if (!ImGui.CollapsingHeader("單一 Phase／片段參考（選用）")) return;
        if (UltimateChoice("Phase", encounter.Phases.Select(p => p.Name).ToArray(), ref ultimatePhase))
            ultimateSegment = 0;
        if (!ultimateCache.TryGetValue((ultimateEncounter, ultimatePhase), out var segments))
            ultimateCache[(ultimateEncounter, ultimatePhase)] = segments = XaiverUltimateTimelines.ReadPhase(encounter, ultimatePhase);
        if (segments.Count == 0)
        {
            ImGui.TextWrapped("這一段只有同步或分支標記，沒有可轉成提示的事件。");
            return;
        }
        UltimateChoice("片段", segments.Select(s =>
            $"{s.Name}（原始 {s.SourceOrigin:F1} 秒起，{s.Cues.Count} 筆）").ToArray(), ref ultimateSegment);
        var selected = segments[ultimateSegment];
        ImGui.BeginDisabled(jsonEdited);
        if (ImGui.Button("開成可編輯的提示草稿"))
            Attempt(() =>
            {
                Reset(XaiverUltimateTimelines.CreateDraft(encounter, selected));
                status = "已開啟練習用草稿。在「自訂起手 → 時間提示」可調整秒數；尚未套用或預備。";
            });
        ImGui.EndDisabled();
        if (!ImGui.BeginTable("##UltimateSourceCues", 3,
                ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY,
                new Vector2(0, Math.Clamp(ImGui.GetContentRegionAvail().Y, 120, 420)))) return;
        try
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("片段秒數", ImGuiTableColumnFlags.WidthFixed, 85);
            ImGui.TableSetupColumn("原始秒數", ImGuiTableColumnFlags.WidthFixed, 85);
            ImGui.TableSetupColumn("機制／技能");
            ImGui.TableHeadersRow();
            foreach (var cue in selected.Cues)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted((cue.SourceSeconds - selected.SourceOrigin).ToString("F2", CultureInfo.InvariantCulture));
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(cue.SourceSeconds.ToString("F2", CultureInfo.InvariantCulture));
                ImGui.TableNextColumn();
                ImGui.TextWrapped(cue.Name);
            }
        }
        finally { ImGui.EndTable(); }
    }

    private static bool UltimateChoice(string label, string[] choices, ref int index)
    {
        if (choices.Length == 0) return false;
        index = Math.Clamp(index, 0, choices.Length - 1);
        return ImGui.Combo(label, ref index, choices, choices.Length);
    }
}
