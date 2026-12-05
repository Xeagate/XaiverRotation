using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Displays only the client action sheet. Never reads targets or submits actions.</summary>
internal sealed class XaiverPvpPanel
{
    private readonly Dictionary<uint, PvpRow[]> cache = new();
    private readonly record struct PvpRow(uint Row, string Name);

    internal void Draw(uint jobRow)
    {
        ImGui.TextWrapped("21 個標準戰鬥職業的 PvP 技能參考。此頁不會選敵、啟動循環或施放技能；PvP 不會沿用 PvE 循環。");
        if (XaiverPvpCatalog.Find(jobRow) is not { } job)
        {
            ImGui.TextDisabled("目前選取的職業沒有 PvP 技能參考。");
            return;
        }
        ImGui.TextDisabled(Plugin.ClientState.IsPvP ? "目前為 PvP 區域；只顯示資料。" : "可在非 PvP 區域查看職業資料。");
        var role = job.Role switch
        {
            XaiverPvpRole.Tank => "坦克",
            XaiverPvpRole.Healer => "治療",
            XaiverPvpRole.Melee => "近戰",
            XaiverPvpRole.PhysicalRanged => "遠程物理",
            _ => "遠程魔法"
        };
        ImGui.TextUnformatted($"職能：{role}");
        var actions = Rows(job.JobRow);
        ImGui.TextWrapped("只列出客戶端明確標為 PvP 且屬於此職業的玩家技能。未列入未核對的共用技能；有列出不代表目前可用。");
        if (actions.Length == 0)
        {
            ImGui.TextDisabled("目前查不到已驗證的職業技能資料。");
            return;
        }

        foreach (var row in actions)
            ImGui.TextUnformatted($"{row.Name}（{row.Row}）");
    }

    private PvpRow[] Rows(uint job)
    {
        if (cache.TryGetValue(job, out var rows)) return rows;
        var clientSheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        rows = Plugin.DataManager.GetExcelSheet<GameAction>(ClientLanguage.English)
            .Where(a => a.Icon != 0 && !a.Name.IsEmpty && XaiverPvpCatalog.AllowsAction(job,
                new(a.RowId, a.IsPvP, a.IsPlayerAction, a.ClassJob.RowId)))
            .Select(a =>
            {
                var clientName = clientSheet.TryGetRow(a.RowId, out var local) && local.IsPvP && !local.Name.IsEmpty
                    ? local.Name.ToString() : null;
                return new PvpRow(a.RowId, UiZhTw.PvpLabel(a.Name.ToString(), clientName));
            })
            .OrderBy(a => a.Row).ToArray();
        cache[job] = rows;
        return rows;
    }
}
