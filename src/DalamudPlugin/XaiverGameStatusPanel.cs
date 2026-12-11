using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using StatusRow = Lumina.Excel.Sheets.Status;

namespace Xaiver.Dalamud;

internal sealed class XaiverGameStatusPanel
{
    private readonly XaiverAppearance appearance;
    private bool expand;
    internal XaiverGameStatusPanel(XaiverAppearance appearance) => this.appearance = appearance;

    internal void Draw()
    {
        ImGui.TextWrapped("即時遊戲狀態・唯讀");
        expand = ImGui.Button("展開所有卡片");
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.ObjectTable.LocalPlayer is not { } player)
        {
            ImGui.TextDisabled("登入並進入非 PvP 區域後才顯示即時資料。");
            return;
        }

        var width = ImGui.GetContentRegionAvail().X;
        // Larger UI text needs more column width, rather than narrower value cells.
        var minimumCardWidth = MathF.Max(230f, ImGui.GetFontSize() * 15f);
        var columns = width >= minimumCardWidth * 3 + 36f ? 3 :
            width >= minimumCardWidth * 2 + 20f ? 2 : 1;
        if (ImGui.BeginTable("##StatusCards", columns, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                ImGui.TableNextColumn();
                Card("角色基礎", 122, () =>
                {
                    Pair("職業", JobName(player));
                    Pair("等級", player.Level.ToString());
                    Pair("生命值", $"{player.CurrentHp:N0} / {player.MaxHp:N0}");
                    Pair("魔力", player.CurrentMp.ToString("N0"));
                });
                ImGui.TableNextColumn();
                Card("世界與目標", 122, () =>
                {
                    Pair("區域編號", Plugin.ClientState.TerritoryType.ToString());
                    var target = Plugin.TargetManager.Target;
                    Pair("目前目標", target?.Name.ToString() ?? "—");
                    var distance = target is null ? float.NaN : Vector3.Distance(player.Position, target.Position);
                    Pair("中心距離", float.IsFinite(distance) ? $"{distance:F1} y" : "—");
                    Pair("戰鬥中", UiZhTw.YesNo(Plugin.Condition[ConditionFlag.InCombat]));
                });
                ImGui.TableNextColumn();
                Card("技能狀態", 122, () =>
                {
                    ControlWidgets.GcdBar();
                    Pair("詠唱中", UiZhTw.YesNo((player.StatusFlags & StatusFlags.IsCasting) != 0));
                    ControlWidgets.DrawTrace(compact: true);
                });
                ImGui.TableNextColumn();
                var statuses = player.StatusList.Where(b => b.StatusId != 0).ToArray();
                Card("狀態列表", 150, () =>
                {
                    if (statuses.Length == 0) ImGui.TextDisabled("目前沒有狀態。");
                    var sheet = Plugin.DataManager.GetExcelSheet<StatusRow>();
                    foreach (var status in statuses)
                    {
                        var hasRow = sheet.TryGetRow(status.StatusId, out var row);
                        var title = hasRow && !row.Name.IsEmpty ? row.Name.ToString() : $"#{status.StatusId}";
                        var companyAction = hasRow && row.IsFcBuff;
                        Pair(title, XaiverStatusDuration.Format(status.RemainingTime, companyAction, hasRow && row.IsPermanent));
                        if (companyAction && ImGui.IsItemHovered())
                        {
                            ImGui.BeginTooltip();
                            ImGui.TextUnformatted("部隊效果的實際剩餘時間請查看遊戲內部隊的特效頁。");
                            ImGui.EndTooltip();
                        }
                    }
                });
            }
            finally { ImGui.EndTable(); }
        }
        ImGui.Spacing();
        Card("小隊狀態", 220, () => DrawParty(player));
    }

    private void Card(string title, float height, Action body)
    {
        ImGui.PushID(title);
        try
        {
            if (expand) ImGui.SetNextItemOpen(true);
            if (!ImGui.CollapsingHeader(title, ImGuiTreeNodeFlags.DefaultOpen)) return;
            var visible = XaiverWindowSurface.BeginRegion("Body", new Vector2(0, height), true,
                0.48f, appearance.Look.SecondaryBackground.ToAbgr());
            try { if (visible) body(); }
            finally { ImGui.EndChild(); }
        }
        finally { ImGui.PopID(); }
    }

    private static void Pair(string label, string value)
    {
        var left = ImGui.GetCursorPosX();
        var available = ImGui.GetContentRegionAvail().X;
        var labelWidth = ImGui.CalcTextSize(label).X;
        var valueWidth = ImGui.CalcTextSize(value).X;
        var gap = MathF.Max(8f, ImGui.GetStyle().ItemSpacing.X);
        var inline = labelWidth + valueWidth + gap * 2 <= available;
        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        try { ImGui.TextUnformatted(label); }
        finally { ImGui.PopStyleColor(); }
        if (inline)
        {
            ImGui.SameLine(left + available - valueWidth - gap);
            ImGui.TextUnformatted(value);
        }
        else if (valueWidth <= available || !value.Any(char.IsWhiteSpace))
            ImGui.TextUnformatted(value); // Never split atomic values such as MCH, 100, or 979.
        else
            ImGui.TextWrapped(value);
    }

    private static string JobName(IPlayerCharacter player)
    {
        var job = XaiverRoleLab.Find(player.ClassJob.RowId);
        return job.Code is null ? "—" : job.Code;
    }

    private static void DrawParty(IPlayerCharacter player)
    {
        if (!ImGui.BeginTable("##Party", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchSame)) return;
        try
        {
            ImGui.TableSetupColumn("職業");
            ImGui.TableSetupColumn("名稱");
            ImGui.TableSetupColumn("生命值");
            ImGui.TableSetupColumn("HP%");
            ImGui.TableHeadersRow();
            Add(player);
            for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
                if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter ally && ally.GameObjectId != player.GameObjectId)
                    Add(ally);
        }
        finally { ImGui.EndTable(); }

        static void Add(IPlayerCharacter member)
        {
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(JobName(member));
            ImGui.TableNextColumn();
            ImGui.TextWrapped(member.Name.ToString());
            ImGui.TableNextColumn();
            ImGui.TextWrapped($"{member.CurrentHp:N0} / {member.MaxHp:N0}");
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(member.MaxHp == 0 ? "—" : $"{(double)member.CurrentHp / member.MaxHp:P0}");
        }
    }
}
