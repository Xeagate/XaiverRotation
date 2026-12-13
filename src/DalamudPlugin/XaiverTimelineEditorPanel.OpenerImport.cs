using System;
using System.Numerics;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private const string PrOpenerSample = """
        // 可貼上完整固定格式的 IOpener，或直接貼上這種技能清單。
        new PAction(16500, ActionType.Gcd, ActionTargetType.Target),
        new PAction(36979, ActionType.OffGcd, ActionTargetType.Target),
        new PAction(16498, ActionType.Gcd, ActionTargetType.Target),

        // 如何修改（以下是備註，不會進到技能清單）：
        // 加一招：new PAction(技能ID, ActionType.Gcd, ActionTargetType.Target),
        // 插技用 ActionType.OffGcd；對自己用 ActionTargetType.Self。
        // 倒數爆發藥：轉成起手草稿 → 倒數（技能／物品）→ 填普通品質的物品 ID、剩餘秒數與 HQ。
        // 起手內減傷：以實際技能 ID 加一筆 OffGcd，自身減傷用 Self。
        // 副本減傷或其他時間軸技能：在「時間軸編輯器」選王的錨點及區間，再新增行為組，
        // 設定區間內的偏移，選「加入技能佇列」或「顯示提示」。PAction 文字不接受副本錨點或物品。
        """;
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
        if (ImGui.Button("填入起手範例") && string.IsNullOrWhiteSpace(prOpenerText))
        { prOpenerText = PrOpenerSample; InvalidatePrOpener(); }
        if (ImGui.IsItemHovered() && !string.IsNullOrWhiteSpace(prOpenerText))
            ImGui.SetTooltip("請先清空文字，再填入範例。");
        var height = Math.Clamp(ImGui.GetContentRegionAvail().Y * .48f, 110f, 275f);
        if (ImGui.InputTextMultiline("##XaiverPrOpenerText", ref prOpenerText, XaiverPrOpenerText.MaxChars + 1,
            new Vector2(-1, height)))
            InvalidatePrOpener();

        if (ImGui.Button("檢查起手文字"))
        {
            InvalidatePrOpener();
            try { prOpenerPreview = XaiverPrOpenerText.Parse(prOpenerText, prAssumedGcdSeconds); }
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
