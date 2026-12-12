using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal static class XaiverTimelineMachinistGaugePanel
{
    internal static unsafe void Draw(uint row)
    {
        if (Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            player.ClassJob.RowId != XaiverMachinistTimelineGaugePreview.Job || player.Level < 40)
        {
            ImGui.TextDisabled("目前量表：無法讀取機工士 PvE 量表。");
            return;
        }
        var gauge = Plugin.JobGauges.Get<MCHGauge>();
        ImGui.TextUnformatted($"目前量表　熱量 {gauge.Heat}／100　電量 {gauge.Battery}／100");
        if (row == 0)
        {
            ImGui.TextDisabled("使用後預估：同一節點須有唯一明確的機工士佇列／強制技能。");
            return;
        }
        if (row == XaiverMachinistTimelineGaugePreview.Hypercharge)
            ImGui.TextDisabled("免費超荷：熱量、電量不變。一般超荷：熱量 −50、電量不變。");

        var manager = ActionManager.Instance();
        if (manager == null || manager->ActionQueued ||
            Plugin.WaitingForActionConfirmation(manager, Environment.TickCount64) ||
            !Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(row, out var action) ||
            action.ClassJobLevel > player.Level ||
            !XaiverTimelineExecutor.CanBindLiveRaidAction(action, XaiverMachinistTimelineGaugePreview.Job))
        {
            ImGui.TextDisabled("使用後預估：技能資料或目前遊戲狀態尚未確認。");
            return;
        }
        var parent = XaiverOpenerValidation.RequiredActionParent(XaiverMachinistTimelineGaugePreview.Job, row);
        if (parent != 0 && !XaiverOpenerValidation.MatchesObservedForm(row, parent,
                manager->GetAdjustedActionId(parent),
                OwnStatus(player, XaiverMachinistTimelineGaugePreview.ExcavatorReady) == true,
                OwnStatus(player, XaiverMachinistTimelineGaugePreview.FullMetalReady) == true,
                OwnStatus(player, XaiverMachinistTimelineGaugePreview.Reassembled) == true))
        {
            ImGui.TextDisabled("使用後預估：所需的技能變招尚未確認。");
            return;
        }
        var timer = manager->Combo.Timer;
        int? combo = !float.IsFinite(timer) || timer < 0 || timer is > 0 and < 0.75f ||
            (timer > 0 && manager->Combo.Action == 0) ? null :
            timer == 0 ? 0 : manager->Combo.Action switch { 2866 or 7411 => 1, 2868 or 7412 => 2, _ => 0 };
        var forecast = XaiverMachinistTimelineGaugePreview.Project(row, new(
            gauge.Heat, gauge.Battery, gauge.IsOverheated, gauge.IsRobotActive,
            OwnStatus(player, XaiverMachinistTimelineGaugePreview.Hypercharged), combo));
        if (forecast is not { } after)
        {
            ImGui.TextDisabled("使用後預估：量表不足、狀態未確認，或此技能不支援試算。");
            return;
        }
        var label = XaiverLocalActionRows.DisplayName(action);
        ImGui.TextUnformatted($"若 {label} 成功施放　熱量 {after.Heat}／100　電量 {after.Battery}／100");
        if (after.HeatOverflow != 0 || after.BatteryOverflow != 0)
            ImGui.TextDisabled($"溢出預估　熱量 {after.HeatOverflow}　電量 {after.BatteryOverflow}");
        ImGui.TextDisabled("以目前狀態做單招試算，不代表節點到點時會維持同一量表。");
    }

    private static bool? OwnStatus(IPlayerCharacter player, uint id)
    {
        foreach (var status in player.StatusList)
        {
            if (status.StatusId != id || status.SourceId != player.EntityId) continue;
            if (!float.IsFinite(status.RemainingTime) || status.RemainingTime <= 0.75f) return null;
            return true;
        }
        return false;
    }
}
