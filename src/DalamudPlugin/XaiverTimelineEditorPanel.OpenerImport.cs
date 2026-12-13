using System;
using System.Numerics;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private uint prExampleJob;
    private string prOpenerText = "";
    private string? prOpenerError;
    private float prAssumedGcdSeconds = 2.5f;
    private XaiverPrOpenerText.Result? prOpenerPreview;

    private void DrawPrOpenerImport()
    {
        if (!ImGui.CollapsingHeader("起手文字匯入（相容格式）", ImGuiTreeNodeFlags.DefaultOpen)) return;
        ImGui.TextWrapped("貼上固定格式的 IOpener 或 PAction 清單。只解析資料，不編譯、不執行程式碼，也不會預備起手。");
        ImGui.SetNextItemWidth(110);
        if (ImGui.InputFloat("匯入公冷估計（秒）", ref prAssumedGcdSeconds, 0.05f, 0.1f, "%.2f")) InvalidatePrOpener();
        ImGui.TextWrapped("插技偏移會先填入 0.70／1.40 秒；匯入後請按技能逐格調整公冷與時機。");
        var job = DrawTimelineSkillJob();
        // A custom, unsupported job must not silently become the logged-in job.
        var bound = Text(draft.Root["Meta"] as JsonObject, "JobId");
        if (bound.Length != 0 && (!uint.TryParse(bound, out var saved) || saved != 0 && saved != job))
            job = 0;
        var role = XaiverRoleLab.Find(job);
        var example = job switch { 31 => "工具起手範例", 34 => "已開明鏡起手範例", _ => "首招範例" };
        var hasText = !string.IsNullOrWhiteSpace(prOpenerText);
        ImGui.BeginDisabled(role.Row == 0 || hasText);
        var fill = ImGui.Button(role.Row == 0 ? "填入起手範例" : $"填入 {UiZhTw.Label(role.Code)}{example}");
        ImGui.EndDisabled();
        if (fill && !hasText && role.Row != 0)
        {
            InvalidatePrOpener();
            try
            {
                var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
                prOpenerText = JobOpenerExample(job, id =>
                    sheet.TryGetRow(id, out var row) ? XaiverLocalActionRows.Key(row) : null, key => UiZhTw.Label(key));
                prExampleJob = job;
            }
            catch (FormatException ex) { prOpenerError = ex.Message; }
        }
        if (role.Row == 0) ImGui.TextDisabled("請先在基本設定選職業，或登入並切換至戰鬥職業。");
        else if (hasText) ImGui.TextDisabled("請先清空文字，再填入其他範例。");
        if (prExampleJob != 0 && prExampleJob != job)
        {
            InvalidatePrOpener();
            ImGui.TextWrapped("職業已切換，範例仍保留原職業。請切回原職業或清空文字後重填。");
        }
        var height = Math.Clamp(ImGui.GetContentRegionAvail().Y * .48f, 110f, 275f);
        if (ImGui.InputTextMultiline("##XaiverPrOpenerText", ref prOpenerText, XaiverPrOpenerText.MaxChars + 1,
            new Vector2(-1, height)))
        {
            InvalidatePrOpener();
            if (string.IsNullOrWhiteSpace(prOpenerText)) prExampleJob = 0;
        }

        if (prExampleJob != 0 && prExampleJob != job) return;
        if (ImGui.Button("檢查起手文字"))
        {
            InvalidatePrOpener();
            try
            {
                var result = XaiverPrOpenerText.Parse(prOpenerText, prAssumedGcdSeconds);
                if (prExampleJob != 0) ScopeOpenerExample(result.Draft, prExampleJob);
                prOpenerPreview = result;
            }
            catch (FormatException ex) { prOpenerError = ex.Message; }
        }
        if (prOpenerError is not null) ActionTimelineWindow.DrawCueText(prOpenerError);
        if (prOpenerPreview is not { } preview) return;

        ActionTimelineWindow.DrawCueText($"格式檢查通過：{preview.GcdCount} 格 GCD、{preview.WeaveCount} 筆插技、{preview.CountdownCount} 筆倒數。");
        if (preview.VerificationCount > 0)
            ImGui.TextWrapped($"有 {preview.VerificationCount} 筆來源驗證標記，僅保留為資料；不會沿用來源驗證器。");
        DrawImportedSequence(preview.Draft);
        if (ImGui.Button("轉成 Xaiver 起手草稿…")) ImGui.OpenPopup("確認取代編輯器草稿##PrOpener");
        if (!ImGui.BeginPopupModal("確認取代編輯器草稿##PrOpener", ImGuiWindowFlags.AlwaysAutoResize)) return;
        try
        {
            ImGui.TextWrapped("這會取代編輯器目前的草稿，不會卸載或啟動已載入的時間軸。");
            if (ImGui.Button("確認取代"))
            {
                Reset(preview.Draft);
                InvalidatePrOpener();
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("取消")) ImGui.CloseCurrentPopup();
        }
        finally { ImGui.EndPopup(); }
    }

    private static void DrawImportedSequence(XaiverTimelineDraft preview)
    {
        if (!ImGui.TreeNode("匯入預覽：倒數、GCD 與插技")) return;
        try
        {
            ImGui.TextDisabled("時間是依匯入設定估算，並非遊戲內測量值。");
            if (!ImGui.BeginTable("XaiverPrOpenerPreview", 4,
                ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.ScrollY,
                new Vector2(0, 190))) return;
            try
            {
                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableSetupColumn("位置");
                ImGui.TableSetupColumn("估計時間");
                ImGui.TableSetupColumn("技能 ID");
                ImGui.TableSetupColumn("目標");
                ImGui.TableHeadersRow();

                if (preview.Root["countdown"] is JsonArray countdown)
                    foreach (var item in countdown)
                        if (item is JsonObject row)
                            AddRow(row, "倒數", -XaiverTimelineDraft.Seconds(row, "secondsRemaining"), True(row, "precast"));

                if (preview.Root["opener"] is not JsonArray steps) return;
                var elapsed = 0d;
                var index = 0;
                foreach (var item in steps)
                {
                    if (item is not JsonObject row) continue;
                    var label = $"GCD {++index}";
                    AddRow(row, label, elapsed, !True(row, "self"));
                    if (row["weaves"] is JsonArray weaves)
                        foreach (var candidate in weaves)
                            if (candidate is JsonObject weave)
                                AddRow(weave, $"{label} 插技", elapsed + XaiverTimelineDraft.Seconds(weave, "offsetSeconds"),
                                    !True(weave, "self"));
                    elapsed += XaiverTimelineDraft.Seconds(row, "gcdSeconds");
                }
            }
            finally { ImGui.EndTable(); }
        }
        finally { ImGui.TreePop(); }

        static bool True(JsonObject row, string key) => row[key] is JsonValue value &&
            value.TryGetValue<bool>(out var enabled) && enabled;

        static void AddRow(JsonObject row, string slot, double seconds, bool target)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn(); ImGui.TextUnformatted(slot);
            ImGui.TableNextColumn(); ImGui.TextUnformatted($"{seconds:+0.00;-0.00;0.00} 秒");
            ImGui.TableNextColumn(); ImGui.TextUnformatted(Text(row, "actionId"));
            if (uint.TryParse(Text(row, "actionId"), out var id)) ShowAction(id);
            ImGui.TableNextColumn(); ImGui.TextUnformatted(target ? "目前目標" : "自身");
        }
    }

    private void InvalidatePrOpener() { prOpenerPreview = null; prOpenerError = null; }
}
