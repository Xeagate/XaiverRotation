using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class XaiverJobDefaultsPanel
{
    private static readonly string[] Roles = ["Tank", "Healer", "Melee", "Physical ranged", "Caster"];
    private static readonly string[] RoleLabels = ["坦克", "治療", "近戰", "遠敏", "法系"];
    private uint selected;

    internal uint SelectedJob => selected;

    internal void EnsureSelection()
    {
        if (selected != 0) return;
        var live = XaiverRoleLab.Find(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0).Row;
        selected = live == 0 ? XaiverRoleLab.Jobs[0].Row : live;
    }

    internal void DrawPicker(Configuration config)
    {
        ImGui.TextUnformatted("依職能選擇職業");
        var live = XaiverRoleLab.Find(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0).Row;
        if (live != 0 && live != selected)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("跳至目前職業")) selected = live;
        }
        DrawJobIcons(config);
    }

    internal void DrawPreset(Configuration config, CombatAutoRotation rotation, Action? toggleJobCombatOptions)
    {
        var entry = XaiverRoleLab.Find(selected);
        ImGui.TextDisabled("目前選取");
        if (Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(62100 + entry.Row), out var selectedTexture) &&
            selectedTexture.TryGetWrap(out var selectedIcon, out _))
        {
            ImGui.Image(selectedIcon.Handle, new Vector2(28));
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
        }
        ImGui.TextWrapped($"{UiZhTw.Label(entry.Code)}（{entry.Code}）");
        ImGui.Separator();

        var enabled = config.RotationEnabledFor(selected);
        ImGui.TextUnformatted("PvE 循環預設");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo("##PvEProvider", enabled ? "Xaiver 內建循環" : "未設定"))
        {
            try
            {
                if (ImGui.Selectable("未設定（停用自動循環）", !enabled) && enabled)
                    SetEnabled(config, rotation, false);
                if (ImGui.Selectable("Xaiver 內建循環", enabled) && !enabled)
                    SetEnabled(config, rotation, true);
            }
            finally { ImGui.EndCombo(); }
        }

        ImGui.Spacing();
        ImGui.TextUnformatted("預設目標模式");
        var area = rotation.AreaPreferenceFor(config, selected);
        ImGui.BeginDisabled(!enabled);
        try
        {
            if (ImGui.BeginTable("##TargetMode", 2, ImGuiTableFlags.SizingStretchSame))
            {
                try
                {
                    ImGui.TableNextColumn();
                    if (DrawModeButton("單體", !area) && area) rotation.TrySetAreaPreference(config, selected, false);
                    ImGui.TableNextColumn();
                    if (DrawModeButton("群體", area) && !area) rotation.TrySetAreaPreference(config, selected, true);
                }
                finally { ImGui.EndTable(); }
            }
        }
        finally { ImGui.EndDisabled(); }
        if (rotation.ActiveJob == selected && rotation.PendingAreaMode is not null)
            ImGui.TextDisabled("待目前技能序列結束後套用。");
        ImGui.TextWrapped("只套用於所選職業。群體技能仍須符合距離、技能開關與各職業條件。");
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted("自動選敵優先順序");
        XaiverTargetPriority? priority = config.TargetPriorityByJob is not null &&
            config.TargetPriorityByJob.TryGetValue(selected, out var stored) && XaiverAutoTargetPolicy.Allows(config.TargetOptionsFor(selected), stored)
            ? stored : null;
        if (XaiverSettingsChoices.TargetPriority("##JobTargetPriority", ref priority, allowInherit: true, options: config.TargetOptionsFor(selected)))
        {
            config.TargetPriorityByJob ??= new();
            if (priority is { } value) config.TargetPriorityByJob[selected] = value;
            else config.TargetPriorityByJob.Remove(selected);
            config.Save();
        }
        ImGui.TextWrapped("只影響此職業的自動選敵；手動選敵不受影響。");
        if (entry.Role == "Melee") DrawTrueNorth(config);
        ImGui.Separator();
        if (ImGui.Button("開啟戰技懸浮窗")) toggleJobCombatOptions?.Invoke();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("點擊切換顯示，再點一次可關閉。");
        ImGui.TextWrapped("另外開啟只對應目前職業的懸浮窗，可點選爆發、打斷與自保。不會切換循環模式。");
        DrawCombatOptions(config);
        if (entry.Code == "BRD")
        {
            ImGui.Separator();
            SettingsWindow.DrawBardSongSettings(config);
        }
        ImGui.Spacing();
        ImGui.TextDisabled("PvP：唯讀參考與離線練習，不會在遊戲內執行。");
    }

    private void DrawCombatOptions(Configuration config)
    {
        var supported = XaiverJobCombatOptions.Supported(selected);
        if (supported == XaiverJobCombatOption.None) return;
        ImGui.Separator();
        ImGui.TextUnformatted("爆發、打斷與自保");
        var options = config.CombatOptionsFor(selected);
        var previous = options;
        if (DrawOption(XaiverJobCombatOption.HoldBurst, "保留爆發技"))
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (var row in XaiverJobCombatOptions.BurstActionRows(selected))
                if (XaiverPveActionIdentity.Key(row) is { } key) names.Add(UiZhTw.Label(key));
            ImGui.TextWrapped($"不由自動循環施放：{string.Join("、", names)}。手動施放及明確設定的時間軸不受影響。");
        }
        if (DrawOption(XaiverJobCombatOption.AllowInterrupt, "允許打斷"))
            ImGui.TextWrapped($"只在插技窗口內對目前正在讀條、且可打斷的敵人使用{UiZhTw.Label(XaiverJobCombatOptions.InterruptFor(selected).Key)}。");
        if (DrawOption(XaiverJobCombatOption.AllowSelfProtection, "允許自保"))
            ImGui.TextWrapped($"只在自身生命值不高於 {XaiverJobCombatOptions.LowHpPercent}% 且能安全插技時使用內丹。");
        if (options != previous) config.SetCombatOptionsFor(selected, options);

        bool DrawOption(XaiverJobCombatOption option, string label)
        {
            if ((supported & option) == 0) return false;
            var enabled = (options & option) != 0;
            if (ImGui.Checkbox(label, ref enabled))
                options = enabled ? options | option : options & ~option;
            return true;
        }
    }

    private void DrawTrueNorth(Configuration config)
    {
        int option = config.TrueNorthByJob is not null && config.TrueNorthByJob.TryGetValue(selected, out var value)
            ? value ? 1 : 2 : 0;
        string[] labels = ["跟隨插件設定", "啟用", "停用"];
        ImGui.TextUnformatted("身位不符時使用真北");
        ImGui.SetNextItemWidth(-1);
        if (!ImGui.Combo("##JobTrueNorth", ref option, labels, labels.Length)) return;
        config.TrueNorthByJob ??= new();
        if (option == 0) config.TrueNorthByJob.Remove(selected);
        else config.TrueNorthByJob[selected] = option == 1;
        config.Save();
    }

    private static bool DrawModeButton(string label, bool selected)
    {
        if (selected) ImGui.PushStyleColor(ImGuiCol.Button, 0xff654787u);
        try { return ImGui.Button(label, new Vector2(-1, 32)); }
        finally { if (selected) ImGui.PopStyleColor(); }
    }

    private void DrawJobIcons(Configuration config)
    {
        if (!ImGui.BeginTable("##JobRoleGrid", 2, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.BordersInnerH))
            return;
        try
        {
            ImGui.TableSetupColumn("職能", ImGuiTableColumnFlags.WidthFixed, 45f);
            ImGui.TableSetupColumn("職業", ImGuiTableColumnFlags.WidthStretch);
            for (var group = 0; group < Roles.Length; group++)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(RoleLabels[group]);
                ImGui.TableNextColumn();
                DrawRole(group, config);
            }
        }
        finally { ImGui.EndTable(); }
    }

    private void DrawRole(int group, Configuration config)
    {
        const float tile = 62;
        const float height = 38;
        var perRow = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + ImGui.GetStyle().ItemSpacing.X) /
            (tile + ImGui.GetStyle().ItemSpacing.X)));
        var index = 0;
        foreach (var job in XaiverRoleLab.Jobs)
        {
            if (job.Role != Roles[group]) continue;
            if (index++ % perRow != 0) ImGui.SameLine();
            ImGui.PushID((int)job.Row);
            try
            {
                var chosen = selected == job.Row;
                var enabled = config.RotationEnabledFor(job.Row);
                var icon = Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(62100 + job.Row), out var tex) &&
                    tex.TryGetWrap(out var wrap, out _) ? wrap : null;
                if (chosen) ImGui.PushStyleColor(ImGuiCol.Button, 0xff654787u);
                var label = icon is not null ? $"     {job.Code}##Job" : $"{(enabled ? job.Code : job.Code + " ×")}##Job";
                if (ImGui.Button(label, new Vector2(tile, height))) selected = job.Row;
                if (chosen) ImGui.PopStyleColor();
                if (icon is not null)
                {
                    // Draw on top without adding a second ImGui item. SameLine then keeps one baseline.
                    var from = ImGui.GetItemRectMin() + new Vector2(5, 8);
                    var to = from + new Vector2(22);
                    ImGui.GetWindowDrawList().AddImage(icon.Handle, from, to, Vector2.Zero, Vector2.One,
                        enabled ? 0xffffffffu : 0x80ffffffu);
                }
                if (ImGui.IsItemHovered())
                {
                    ImGui.BeginTooltip();
                    ImGui.TextUnformatted($"{UiZhTw.Label(job.Code)}（{job.Code}）・{(enabled ? "已設定" : "未設定")}");
                    ImGui.EndTooltip();
                }
            }
            finally { ImGui.PopID(); }
        }
    }

    private void SetEnabled(Configuration config, CombatAutoRotation rotation, bool enabled)
    {
        config.SetRotationEnabled(selected, enabled);
        if (!enabled && (rotation.ActiveJob == selected ||
            (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == selected && Plugin.TimelineExecutor.RetryPending)))
            rotation.Stop("已停用此職業的 PvE 預設，自動循環已停止。");
    }
}
