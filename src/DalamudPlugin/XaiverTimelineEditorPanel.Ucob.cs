using System;
using System.Linq;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private int defenseSelection;

    private void DrawUcobDefenseEditor()
    {
        ImGui.TextWrapped("絕巴哈｜騎士 ST 自動減傷　選取一列，調整讀條輪次和技能。每次讀條限一招。");
        if (validated is not { UcobPldStMitigationVersion: 4 } plan)
        {
            ImGui.TextWrapped(validationPending ? "驗證中…" : validationStatus);
            return;
        }
        var rows = plan.UcobPldStDefenses;
        var morn = plan.UcobPldStMornOrdinals;
        defenseSelection = Math.Clamp(defenseSelection, 0, rows.Count + morn.Count - 1);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var title = row.Cast switch { 9897 => "雙塔尼亞", 9910 => "奈爾", _ => "巴哈姆特" };
            if (ImGui.Selectable($"P{row.Phase}　{title}（{row.Cast}）　第 {row.Ordinal} 次　{XaiverUcobDefenseEditor.Name(row.Action)}##st{i}", defenseSelection == i))
                defenseSelection = i;
        }
        for (int i = 0; i < morn.Count; i++)
            if (ImGui.Selectable($"P5　Morn Afah（9964）　第 {morn[i]} 次　神聖幕簾##morn{i}", defenseSelection == rows.Count + i))
                defenseSelection = rows.Count + i;
        ImGui.Separator();
        var p5 = defenseSelection >= rows.Count;
        var current = p5 ? default : rows[defenseSelection];
        var ordinal = p5 ? morn[defenseSelection - rows.Count] : current.Ordinal;
        var action = p5 ? 3540u : current.Action;
        var options = p5 ? new[] { 3540u } : XaiverUcobDefenseEditor.Choices(current);
        var labels = options.Select(XaiverUcobDefenseEditor.Name).ToArray();
        var skill = Array.IndexOf(options, action);
        var ordinals = Enumerable.Range(1, p5 ? 5 : 12).Select(n => $"第 {n} 次").ToArray();
        var slot = ordinal - 1;
        var blocked = UcobEditBlocked();
        if (blocked) ImGui.TextWrapped("請先脫戰並取消自動跟隨、停止執行或預備，再修改減傷。");
        ImGui.BeginDisabled(blocked);
        try
        {
            ImGui.SetNextItemWidth(165);
            bool changed = ImGui.Combo("讀條輪次", ref slot, ordinals, ordinals.Length);
            ImGui.SetNextItemWidth(165);
            changed |= ImGui.Combo("減傷技能", ref skill, labels, labels.Length);
            if (changed && !blocked)
                Attempt(() =>
                {
                    draft = XaiverUcobDefenseEditor.Replace(draft, defenseSelection, slot + 1, options[skill]);
                    if (p5) defenseSelection = rows.Count + Array.IndexOf(draft.Validate().UcobPldStMornOrdinals.ToArray(), slot + 1);
                    Changed();
                    Check();
                    status = "已更新草稿。按「驗證並套用」即可使用；要保留檔案請另存新檔。";
                });
        }
        finally { ImGui.EndDisabled(); }
        ImGui.TextWrapped(p5 ? "P5 只支援神聖幕簾，可調整分攤輪次。" :
            "只在原生讀條確認打你時才嘗試。未指定輪次沿用條件盾陣；雪仇只限 P3。技能未就緒不補放。");
    }

    private static bool UcobEditBlocked() =>
        Plugin.Condition[global::Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat] ||
        Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelinePlayback.IsArmed ||
        Plugin.TimelinePlayback.InProgress || Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending;
}
