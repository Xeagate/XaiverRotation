using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private const string ActReplayTab = "ACT 機制回播";
    private string actReplayText = "", actReplayStatus = "";
    private XaiverActO4sHints.ReplayResult? actReplayResult;

    private void DrawActReplay()
    {
        ImGui.TextWrapped("離線回播，尚未連線 ACT。貼上 Network Log 原始 01（區域切換）與 20（開始詠唱）列。只比對 O4S 艾克斯迪司雙重施法後的火、冰、雷提示；不使用技能、不移動角色。");
        if (ImGui.InputTextMultiline("##XaiverActReplay", ref actReplayText,
                XaiverActO4sHints.MaxReplayCharacters + 1, new Vector2(-1, 160)))
        {
            actReplayResult = null;
            actReplayStatus = "";
        }
        if (ImGui.Button("回播並顯示命中的 O4S 機制"))
        {
            actReplayResult = null;
            actReplayStatus = "";
            try { actReplayResult = XaiverActO4sHints.Replay(actReplayText); }
            catch (FormatException ex) { actReplayStatus = ex.Message; }
        }
        if (actReplayStatus.Length > 0) ActionTimelineWindow.DrawCueText(actReplayStatus);
        if (actReplayResult is not { } replay) return;
        ActionTimelineWindow.DrawCueText($"命中 {replay.Matched} 筆，未轉成提示的非空列 {replay.IgnoredOrInvalid} 筆。");
        if (replay.Matched > replay.Hints.Count)
            ActionTimelineWindow.DrawCueText($"僅顯示最早 {replay.Hints.Count} 筆。");
        foreach (var hint in replay.Hints)
            ActionTimelineWindow.DrawCueText($"{hint.At:HH:mm:ss.fff} [{hint.CastId:X}] {hint.Label}");
    }
}
