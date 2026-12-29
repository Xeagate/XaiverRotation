using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private int observedSelection;
    private XaiverTimelineDraft? observedFormDraft;
    private XaiverTimelineDraft? observedRowsDraft;
    private IReadOnlyList<XaiverObservedEventDraft.Row> observedRows = [];
    private int observedFormRow = -1;
    private int observedMechanic, observedOrdinal, observedAction;
    private bool observedHasReference;
    private double observedReference;

    private void SelectObservedForm(XaiverObservedEventDraft.Row row, int index)
    {
        observedFormDraft = draft;
        observedFormRow = index;
        var profileMechanics = XaiverObservedEventDraft.ForProfile(row.Assignment.TeamPlan);
        observedMechanic = profileMechanics.ToList().FindIndex(m =>
            m.Phase == row.Assignment.Phase && m.Cast == row.Assignment.Cast &&
            m.Recipient == row.Assignment.Recipient);
        var mechanic = profileMechanics[observedMechanic];
        var legal = XaiverObservedEventDraft.Ordinals(mechanic);
        observedOrdinal = Array.IndexOf(legal, row.Assignment.Ordinal);
        var choices = XaiverObservedEventDraft.Actions(mechanic, legal[observedOrdinal]);
        observedAction = Array.IndexOf(choices, row.Assignment.Action);
        observedHasReference = row.ReferenceSeconds.HasValue;
        observedReference = row.ReferenceSeconds ?? 0;
    }

    private void DrawObservedEventEditor(bool referenceOnly = false)
    {
        ImGui.TextWrapped("原生事件時間軸｜目前支援絕巴哈暗黑騎士 ST（等級同步 70）。");
        ImGui.TextWrapped("王及讀條、輪次、受擊類型是實戰同步條件；參考秒數只供查看，不會觸發任何技能。沒有可信事件時不補放。");
        if (validated is not { IsUcobDrkStMitigation: true })
        {
            ImGui.TextWrapped(validationPending ? "驗證中…" : validationStatus);
            return;
        }
        if (!ReferenceEquals(observedRowsDraft, draft))
        {
            observedRows = XaiverObservedEventDraft.Read(draft);
            observedRowsDraft = draft;
        }
        var rows = observedRows;
        observedSelection = Math.Clamp(observedSelection, 0, rows.Count - 1);
        var cell = ImGui.GetFontSize() + 7;
        if (ImGui.BeginTable("##ObservedEventRows", 6,
            ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.Resizable |
            ImGuiTableFlags.ScrollY, new Vector2(0, MathF.Min((rows.Count + 1) * cell, 13 * cell))))
        {
            try
            {
                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableSetupColumn("階段");
                ImGui.TableSetupColumn("王／讀條 ID");
                ImGui.TableSetupColumn("輪次／受擊");
                ImGui.TableSetupColumn("減傷技能");
                ImGui.TableSetupColumn("實際窗口");
                ImGui.TableSetupColumn("參考秒數");
                ImGui.TableHeadersRow();
                for (int i = 0; i < rows.Count; ++i)
                {
                    var row = rows[i];
                    var a = row.Assignment;
                    ImGui.TableNextRow();
                    ImGui.TableSetColumnIndex(0);
                    if (ImGui.Selectable($"P{a.Phase}##event{i}", observedSelection == i))
                    {
                        observedSelection = i;
                        SelectObservedForm(row, i);
                    }
                    ImGui.TableSetColumnIndex(1);
                    ImGui.TextWrapped($"{XaiverObservedEventDraft.BossName(XaiverUcobDrkMitigation.BossOid(a.Phase,a.Cast))}・{XaiverObservedEventDraft.CastName(a.Cast)} #{a.Cast}");
                    ImGui.TableSetColumnIndex(2);
                    ImGui.TextWrapped($"{a.Ordinal}／{XaiverObservedEventDraft.RecipientName(a.Recipient)}");
                    ImGui.TableSetColumnIndex(3);
                    ImGui.TextWrapped($"{XaiverObservedEventDraft.ActionName(a.Action)} #{a.Action}");
                    ImGui.TableSetColumnIndex(4);
                    ImGui.TextWrapped(XaiverObservedEventDraft.WindowLabel(a,XaiverUcobDrkMitigation.HasP4LayeredRound(rows.Select(r=>r.Assignment),a)).Replace("施放窗：", ""));
                    ImGui.TableSetColumnIndex(5);
                    ImGui.TextUnformatted(row.ReferenceLabel);
                }
            }
            finally { ImGui.EndTable(); }
        }

        if (!ReferenceEquals(observedFormDraft, draft) || observedFormRow != observedSelection)
            SelectObservedForm(rows[observedSelection], observedSelection);
        var blocked = UcobEditBlocked();
        if (blocked) ImGui.TextWrapped("請先脫戰、取消自動跟隨及停止／取消預備，再修改原生事件。");
        ImGui.BeginDisabled(blocked);
        try
        {
            var mechanics = XaiverObservedEventDraft.ForProfile(rows[0].Assignment.TeamPlan);
            var labels = mechanics.Select(m => $"P{m.Phase}｜{m.Boss}・{m.Name} #{m.Cast}｜{XaiverObservedEventDraft.RecipientName(m.Recipient)}").ToArray();
            if (!referenceOnly)
            {
                var previousOrdinals = XaiverObservedEventDraft.Ordinals(mechanics[observedMechanic]);
                var previousOrdinal = previousOrdinals[Math.Clamp(observedOrdinal,0,previousOrdinals.Length-1)];
                var oldChoices = XaiverObservedEventDraft.Actions(mechanics[observedMechanic], previousOrdinal);
                var old = oldChoices[Math.Clamp(observedAction, 0, oldChoices.Length - 1)];
                bool changed = ImGui.Combo("階段／王技能", ref observedMechanic, labels, labels.Length);
                var legal = XaiverObservedEventDraft.Ordinals(mechanics[observedMechanic]);
                if (changed) observedOrdinal = Math.Max(0, Array.IndexOf(legal, previousOrdinal));
                observedOrdinal = Math.Clamp(observedOrdinal,0,legal.Length-1);
                var ordinals = legal.Select(n => $"第 {n} 次").ToArray();
                changed |= ImGui.Combo("讀條輪次", ref observedOrdinal, ordinals, ordinals.Length);
                var options = XaiverObservedEventDraft.Actions(mechanics[observedMechanic], legal[observedOrdinal]);
                if (changed) observedAction = Math.Max(0, Array.IndexOf(options, old));
                observedAction = Math.Clamp(observedAction, 0, options.Length - 1);
                var actionLabels = options.Select(a => $"{XaiverObservedEventDraft.ActionName(a)} #{a}").ToArray();
                ImGui.Combo("減傷技能", ref observedAction, actionLabels, actionLabels.Length);
                ImGui.TextUnformatted($"受擊：{XaiverObservedEventDraft.RecipientName(mechanics[observedMechanic].Recipient)}（依王技能驗證，不手動改成其他類型）");
                var selectedMechanic = mechanics[observedMechanic];
                var selectedAssignment = new XaiverRaidMitigationAssignment(selectedMechanic.Phase, selectedMechanic.Cast, legal[observedOrdinal], options[observedAction], selectedMechanic.Recipient, selectedMechanic.TeamPlan);
                ImGui.TextUnformatted(XaiverObservedEventDraft.WindowLabel(selectedAssignment,XaiverUcobDrkMitigation.HasP4LayeredRound(rows.Select(r=>r.Assignment),selectedAssignment)));
            }
            else
                ImGui.TextWrapped("此頁只調整非執行的參考秒數；王技能與減傷安排請到區間編輯器。");
            ImGui.Checkbox("附加全場參考秒數（不參與執行）", ref observedHasReference);
            ImGui.BeginDisabled(!observedHasReference);
            ImGui.InputDouble("參考秒數", ref observedReference, 0, 0, "%.3f");
            ImGui.EndDisabled();
            double? reference = observedHasReference ? observedReference : null;
            var valid = XaiverObservedEventDraft.ValidReference(reference);
            if (!valid) ImGui.TextWrapped("參考時間必須是有限的 0～3600 秒。");
            ImGui.BeginDisabled(!valid);
            try
            {
                if (ImGui.Button(referenceOnly ? "更新參考時間" : "更新選取事件"))
                {
                    var m = mechanics[observedMechanic];
                    var ordinal = XaiverObservedEventDraft.Ordinals(m)[observedOrdinal];
                    var skills = XaiverObservedEventDraft.Actions(m, ordinal);
                    var a = referenceOnly ? rows[observedSelection].Assignment :
                        new XaiverRaidMitigationAssignment(m.Phase, m.Cast, ordinal,
                            skills[observedAction], m.Recipient, m.TeamPlan);
                    Attempt(() =>
                    {
                        var prior=rows[observedSelection].Assignment;
                        var actualReference=XaiverUcobDrkMitigation.IsGoldenSolo(prior)&&XaiverUcobDrkMitigation.IsGoldenSolo(a)&&
                            prior.Ordinal!=a.Ordinal ? null : reference;
                        draft = XaiverObservedEventDraft.Replace(draft, observedSelection, new(a, actualReference));
                        Changed(); Check(); observedFormDraft = null;
                        status = "已更新草稿。請另存新檔或驗證並套用；不會自動啟用。";
                    });
                }
                if (!referenceOnly)
                {
                    ImGui.SameLine();
                    if (ImGui.Button("捨棄此列修改")) SelectObservedForm(rows[observedSelection], observedSelection);
                }
            }
            finally { ImGui.EndDisabled(); }

            if (!referenceOnly)
            {
                var free = XaiverObservedEventDraft.NextFree(rows);
                ImGui.BeginDisabled(!free.HasValue);
                if (ImGui.Button("新增事件") && free is { } next)
                    Attempt(() =>
                    {
                        draft = XaiverObservedEventDraft.Add(draft, next);
                        observedSelection = rows.Count;
                        Changed(); Check(); observedFormDraft = null;
                        status = "已加入未重複的王技能輪次；請確認下方受擊類型與減傷。";
                    });
                ImGui.EndDisabled();
                ImGui.SameLine();
                ImGui.BeginDisabled(rows.Count <= 1);
                if (ImGui.Button("移除選取事件"))
                    Attempt(() =>
                    {
                        draft = XaiverObservedEventDraft.Remove(draft, observedSelection);
                        observedSelection = Math.Clamp(observedSelection, 0, rows.Count - 2);
                        Changed(); Check(); observedFormDraft = null;
                        status = "已從草稿移除，原檔和已載入的時間軸不變。";
                    });
                ImGui.EndDisabled();
            }
        }
        finally { ImGui.EndDisabled(); }
        ImGui.TextWrapped("行屍走肉冷卻 300 秒。P4 使用後，P5 常見的約 15～16 分鐘無敵不會轉好；若團隊安排 P5，請改 P4 為一般減傷。");
        ImGui.TextWrapped(rows[0].Assignment.TeamPlan ? (rows.Any(r=>XaiverUcobDrkMitigation.HasP4LayeredRound(rows.Select(x=>x.Assignment),r.Assignment)) ? "V4：P4 雙王第1輪鐵壁＋黑夜、第2輪暗影牆＋黑夜（僅實際打本人、同輪同技能不重複）；" : "V4：") + "P5 分攤1／3／5雪仇（王距離5y）、2／4布道；第2次依實際死亡輪迴2完成後提前，第4次壓秒。第1／3次共享站位，第四次本人單吃無敵。其他不明受擊不送技。" : "未送出原因可在實戰執行紀錄查看：目標不明、打其他坦、讀條中斷、窗口或資源不足等。盟友黑夜需原生讀條實際指向另一坦；共享死亡輪迴只限第一／四次且須八人雙坦站位確認。首爪前無敵沒有可靠讀條，仍手動。P5 指定第二或第三次單吃原生無敵需八人站位確認。");
    }
}
