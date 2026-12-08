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
                    if (!sameEncounter)
                        Reset(XaiverUltimateTimelines.CreateFullDraft(encounter));
                    selected = XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft, encounter, ultimatePhase);
                }
                if (selected is { } index) anchorIndex = index;
                selectedTab = "區間編輯器";
                status = selected is not null ? "正在編輯完整時間軸。可切換 Phase，修改會留在這份草稿。" :
                    "已回到目前草稿；所選 Phase 錨點已改動，請在左側清單確認。";
            });
        ImGui.TextDisabled("完整時間軸供參考與編輯，不以實戰時鐘播放。");
    }
}
