using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Prove a whole mudra route's learned inputs before spending its first charge.
/// Future inputs are not yet natively ready: do not test their current recast or morph.</summary>
internal static class XaiverNinjaMudraQuestNative
{
    internal static unsafe bool BunshinLearned(byte level, IReadOnlyDictionary<string, uint> rows)
    {
        if (level < 80 || !rows.TryGetValue("Bunshin", out var row) || row != 16493 ||
            !Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(row, out var data) ||
            data.IsPvP || data.ClassJobLevel != 80 || XaiverLocalActionRows.Key(data) != "Bunshin")
            return false;
        var ui = UIState.Instance();
        return ui != null && (data.UnlockLink.RowId == 0 || ui->IsUnlockLinkUnlockedOrQuestCompleted(data.UnlockLink.RowId));
    }

    internal static unsafe bool RouteLearned(byte level, IReadOnlyDictionary<string, uint> rows, XaiverMudraRoute route)
    {
        var ui = UIState.Instance();
        if (ui == null) return false;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        bool Learned(string? name)
        {
            if (name is null) return true;
            if (!rows.TryGetValue(name, out var row) || !sheet.TryGetRow(row, out var data) ||
                data.IsPvP || data.ClassJobLevel > level || XaiverLocalActionRows.Key(data) != name) return false;
            // The three exact PvE input rows have independent job quests. Verified
            // RSR 7.5.8.35 NinjaRotation.cs (Ten/Chi/Jin) supplies the additional pins;
            // Action.UnlockLink may be absent so independently check both native facts.
            var quest = name switch
            {
                "Ten" when row == 2259 => 65748u,
                "Chi" when row == 2261 => 65750u,
                "Jin" when row == 2263 => 65768u,
                "Ten" or "Chi" or "Jin" => uint.MaxValue,
                _ => 0u,
            };
            if (quest == uint.MaxValue) return false;
            return (data.UnlockLink.RowId == 0 || ui->IsUnlockLinkUnlockedOrQuestCompleted(data.UnlockLink.RowId)) &&
                (quest == 0 || ui->IsUnlockLinkUnlockedOrQuestCompleted(quest));
        }
        return Learned("Ninjutsu") && Learned(XaiverMeleeLivePolicy.MudraStarter(route)) &&
            Learned(XaiverMeleeLivePolicy.MudraSecond(route)) && Learned(XaiverMeleeLivePolicy.MudraThird(route)) &&
            Learned(XaiverMeleeLivePolicy.MudraResult(route));
    }
}
