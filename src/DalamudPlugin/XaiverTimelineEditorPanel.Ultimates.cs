using System;
using System.Globalization;
using System.Numerics;
using System.Linq;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private int ultimateEncounter, ultimatePhase;

    private void DrawUltimateLibrary()
    {
        ImGui.TextWrapped("每個絕本一條完整時間軸。選絕本與 Phase 就能編輯；存檔保留該絕本的全部 Phase。");
        var encounters = XaiverUltimateTimelines.Encounters;
        var titles = encounters.Select(e => e.Name).ToArray();
        if (ImGui.Combo("絕本", ref ultimateEncounter, titles, titles.Length)) ultimatePhase = 0;
        var encounter = encounters[ultimateEncounter];
        var phases = XaiverUltimateTimelines.EditablePhases(encounter).Select(p => p.Name).ToArray();
        ImGui.Combo("Phase", ref ultimatePhase, phases, phases.Length);
        if (ImGui.Button("編輯所選 Phase"))
            Attempt(() =>
            {
                var selected = XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft, encounter, ultimatePhase);
                if (selected is null)
                {
                    // An older saved draft or manually edited anchor may have lost its Phase marker.
                    // Never regenerate over changes when the selected encounter is already open.
                    var sameEncounter = draft.IsFullUltimateReference &&
                        Text(draft.Root["xaiverUltimateSource"] as JsonObject, "path") == encounter.SourcePath + ".txt";
                    if (!sameEncounter && dirty && draft.ToJson() != openedDraftSnapshot)
                    {
                        status = "目前草稿有未儲存的修改。請先另存新檔，再切換絕本。";
                        return;
                    }
                    if (!sameEncounter)
                        Reset(XaiverUltimateTimelines.CreateFullDraft(encounter));
                    selected = XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft, encounter, ultimatePhase);
                }
                if (selected is { } index) anchorIndex = index;
                focusedBossCue = null;
                resetRegionScroll = true;
                selectedTab = EditorTab;
                status = selected is not null ? "正在編輯完整時間軸。可切換 Phase，修改會留在這份草稿。" :
                    "已回到目前草稿；所選 Phase 錨點已改動，請在左側清單確認。";
            });
        ImGui.SameLine();
        if(ImGui.Button("開啟內建原時間軸"))
            Attempt(()=>
            {
                if(dirty&&draft.ToJson()!=openedDraftSnapshot){status="目前有未儲存的修改。請先另存新檔；不覆蓋現有檔案。";return;}
                Reset(XaiverUltimateTimelines.CreateFullDraft(encounter));
                if(XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft,encounter,ultimatePhase) is { } index)anchorIndex=index;
                focusedBossCue=null;resetRegionScroll=true;selectedTab=EditorTab;
                status="已開啟本版內建原時間軸；已核對團減列預設關閉，原使用者檔未改。";
            });
        ImGui.TextDisabled("原參考秒數不作實戰觸發；已核對的依職業團減可在原事件行單獨開啟。");
    }
    private void DrawUltimateBossTrack(JsonObject phase)
    {
        var rows = XaiverUltimateTimelines.BossTrack(draft, phase);
        ImGui.TextUnformatted($"此 Phase 的副本技能／機制（{rows.Count}）");
        ImGui.TextDisabled("選事件只編輯到下一個事件開始的區間。全場與原始秒數僅供校準。");
        if (draft.Root["Entries"] is not JsonArray entries) return;
        if (focusedBossCue is null || entries.IndexOf(focusedBossCue) < 0 ||
            !InRegion(focusedBossCue, (JsonArray)draft.Root["Anchors"]!))
        {
            if (rows.Count != 0)
            {
                entryIndex = rows[0].EntryIndex;
                focusedBossCue = At(entries, entryIndex);
            }
            else focusedBossCue = null;
                resetRegionScroll = true;
        }
        if (rows.Count == 0)
        {
            ImGui.TextDisabled("此 Phase 沒有內建的副本事件。");
            return;
        }

        ImGui.PushID(Text(phase, "Guid"));
        try
        {
            var width = ImGui.GetContentRegionAvail().X;
            var em = ImGui.GetFontSize();
            var showOriginal = width >= 29 * em;
            var height = MathF.Min((rows.Count + 1) * (em + 7), 10 * em);
            if (!ImGui.BeginTable("##UltimateBossTrack", showOriginal ? 4 : 3,
                    ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY,
                    new Vector2(0, height))) return;
            try
            {
                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableSetupColumn("全場秒數", ImGuiTableColumnFlags.WidthFixed, 5.7f * em);
                ImGui.TableSetupColumn("Phase 內", ImGuiTableColumnFlags.WidthFixed, 5.4f * em);
                if (showOriginal) ImGui.TableSetupColumn("原始秒數", ImGuiTableColumnFlags.WidthFixed, 5.7f * em);
                ImGui.TableSetupColumn("副本技能／機制", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableHeadersRow();
                foreach (var row in rows)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(BossClock(row.TimelineSeconds));
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted($"+{BossClock(row.PhaseSeconds)}");
                    var original = row.SourceSeconds.ToString("0.##", CultureInfo.InvariantCulture);
                    if (showOriginal)
                    {
                        ImGui.TableNextColumn();
                        ImGui.TextDisabled(original);
                    }
                    ImGui.TableNextColumn();
                    var kind = row.Kind switch
                    {
                        XaiverUltimateBossCueKind.CastStart => "讀條",
                        XaiverUltimateBossCueKind.ActionEffect => "施放／命中",
                        XaiverUltimateBossCueKind.Dialogue => "台詞",
                        _ => "機制",
                    };
                    var prefix = row.Enabled ? "" : "（停用）";
                    var tags = BossTagLabel(row.Tags);
                    var typed=(At(entries,row.EntryIndex)?["EntryGroup"]?["Actions"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob");
                    var typedLabel=typed is null?"":XaiverTimelineDraft.Flag(typed,"Enabled")?"【依職團減：開】":"【依職團減：關】";
                    if (ImGui.Selectable($"{prefix}{tags}{typedLabel}[{kind}] {row.Name}###BossTrackRow{row.EntryIndex}", ReferenceEquals(focusedBossCue, At(entries, row.EntryIndex))))
                    {
                        entryIndex = row.EntryIndex;
                        focusedBossCue = At(entries, row.EntryIndex);
                        resetRegionScroll = true;
                    }
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.BeginTooltip();
                        ImGui.TextUnformatted(tags + row.Name);
                        ImGui.TextUnformatted($"英文原名：{row.OriginalName}");
                        ImGui.TextUnformatted($"原始 {original} 秒｜來源第 {row.SourceLine} 行");
                        if (row.SourceLabel.Length != 0) ImGui.TextUnformatted($"來源分支：{row.SourceLabel}");
                        ImGui.EndTooltip();
                    }
                }
            }
            finally { ImGui.EndTable(); }
        }
        finally { ImGui.PopID(); }
    }

    private static string BossTagLabel(XaiverUltimateMechanicTags tags) =>
        (tags.HasFlag(XaiverUltimateMechanicTags.Tankbuster) ? "【坦克死刑】" : "") +
        (tags.HasFlag(XaiverUltimateMechanicTags.Raidwide) ? "【全體傷害】" : "") +
        (tags.HasFlag(XaiverUltimateMechanicTags.Area) ? "【範圍 AOE】" : "") +
        (tags.HasFlag(XaiverUltimateMechanicTags.Enrage) ? "【狂暴】" : "");

    private static string BossClock(double seconds) =>
        double.IsFinite(seconds) ? seconds.ToString("0.##", CultureInfo.InvariantCulture) + "s" : "未設定";

}
