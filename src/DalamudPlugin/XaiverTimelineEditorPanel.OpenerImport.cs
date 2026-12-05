using System;
using System.Numerics;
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
        """;
    private string prOpenerText = "";
    private string? prOpenerError;
    private float prAssumedGcdSeconds = 2.5f;
    private XaiverPrOpenerText.Result? prOpenerPreview;

    private void DrawPrOpenerImport()
    {
        if (!ImGui.CollapsingHeader("起手文字匯入（PR 格式）", ImGuiTreeNodeFlags.DefaultOpen)) return;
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

    private void InvalidatePrOpener() { prOpenerPreview = null; prOpenerError = null; }
}
