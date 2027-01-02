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
    // Preview-only entries are intentionally not added to the rotation registry.
    private static readonly (uint Row, string Code, string Name, string Role)[] LimitedJobs =
    [
        (43, "BST", "馴獸師", "Melee"),
        (36, "BLU", "青魔導士", "Caster"),
    ];
    private uint limitedPreviewJob;
    private bool limitedBeastSummon, limitedBeastRelease;
    private uint lastPickerLiveJob;
    private bool followPickerOnNextView = true;
    private readonly XaiverJobWorkspaceSelection selection = new();
    private uint selected => selection.Selected;
    private readonly XaiverJobCombatControls combatControls = new();

    internal uint SelectedJob => selected;
    internal bool IsLimitedJobPreview => limitedPreviewJob != 0;
    internal void FollowOnNextView()
    {
        selection.FollowOnNextView();
        followPickerOnNextView = true;
    }

    internal void FollowCurrentJob()
    {
        var liveJob = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        if (liveJob != 0 && (followPickerOnNextView || lastPickerLiveJob != liveJob))
        {
            limitedPreviewJob = Array.Exists(LimitedJobs, job => job.Row == liveJob) ? liveJob : 0;
            lastPickerLiveJob = liveJob;
            followPickerOnNextView = false;
        }
        selection.Observe(liveJob);
    }

    internal void DrawLimitedJobPreview(CombatAutoRotation rotation)
    {
        var job = Array.Find(LimitedJobs, job => job.Row == limitedPreviewJob);
        ImGui.TextUnformatted($"{job.Name}（{job.Code}）");
        if (job.Row == XaiverLimitedJobs.BeastmasterRow)
        {
            ImGui.TextWrapped("手選交戰目標後啟用，請保持控制窗開啟。換目標或離戰即停。");
            var board = XaiverLimitedJobPilot.AllowsBoard(job.Row, Plugin.ClientState.TerritoryType);
            if (board)
                ImGui.TextWrapped("棋盤僅支援單體循環。請自行召喚使魔，群體、召喚與放出設定不生效。");
            ImGui.BeginDisabled(board);
            if (Plugin.SavedJobOptionConfiguration is { } config)
            {
                var area = config.AutomaticAreaEnabled == true;
                ImGui.BeginDisabled(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId != job.Row || rotation.IsEnabled);
                if (ImGui.Checkbox("群體功能（全職業共用）##LimitedBeastArea", ref area)) rotation.TrySetLimitedAreaPreference(config, job.Row, area);
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("同一全職業群體開關；馴獸師50級只允許已驗證非位移終結技、實際3個已交戰目標且無其他可能受擊目標。");
            }
            ImGui.Checkbox("本場允許已配置使魔召喚##LimitedBeastSummon", ref limitedBeastSummon);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("同場最多一次，不捕獲、不更換使魔。");
            ImGui.Checkbox("本場允許使魔 Tempered Release##LimitedBeastRelease", ref limitedBeastRelease);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("預設關閉；只允許已核對的直接單體使魔技能。會消耗 One with Nature，與手動 Borrow 共用。");
            ImGui.EndDisabled();
            ImGui.BeginDisabled(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId != job.Row);
            if (board && ImGui.Button("啟用棋盤單體循環##LimitedBoardStart"))
                Plugin.CommandManager.ProcessCommand("/xaiver limited board");
            if (!board && ImGui.Button("啟用野外單體與已勾選功能##LimitedBeastStart"))
                Plugin.CommandManager.ProcessCommand("/xaiver limited pilot" + (limitedBeastSummon ? " pets" : "") + (limitedBeastRelease ? " release" : ""));
            if (ImGui.Button("停止本場試驗##LimitedBeastStop")) Plugin.CommandManager.ProcessCommand("/xaiver limited stop");
            ImGui.EndDisabled();
        }
        else if (job.Row == XaiverLimitedJobs.BlueMageRow)
        {
            ImGui.TextWrapped("僅限指定野外。手選交戰目標後啟用，請保持控制窗開啟。只使用已裝備的青魔法和可用的醒夢。月笛請手動施放。");
            ImGui.BeginDisabled(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId != job.Row ||
                !XaiverLimitedJobPilot.AllowsTerritory(Plugin.ClientState.TerritoryType));
            if (ImGui.Button("啟用青魔單體循環##LimitedBlueStart"))
                Plugin.CommandManager.ProcessCommand("/xaiver limited pilot");
            ImGui.EndDisabled();
            if (ImGui.Button("停止本場試驗##LimitedBlueStop"))
                Plugin.CommandManager.ProcessCommand("/xaiver limited stop");
        }
        ImGui.Separator();
    }

    internal void DrawPicker(Configuration config)
    {
        ImGui.TextWrapped("開啟本頁或換職時自動跟隨目前職業；也可以點圖示查看其他職業。");
        DrawJobIcons(config);
    }

    internal void DrawPreset(Configuration config, CombatAutoRotation rotation, Action? toggleJobCombatOptions, Action drawDirectCycleControls)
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
        ImGui.TextUnformatted("群體功能（全職業共用）");
        var area = rotation.AreaPreferenceFor(config, selected);
        ImGui.BeginDisabled(!enabled);
        try
        {
            if (ImGui.Checkbox("自動群體攻擊", ref area)) rotation.TrySetAreaPreference(config, selected, area);
        }
        finally { ImGui.EndDisabled(); }
        if (rotation.PendingAreaMode is not null)
            ImGui.TextDisabled("待目前技能序列結束後套用。");
        if (config.AreaLegacyAmbiguous) ImGui.TextDisabled("舊各職業設定不一致，原資料保留；共用開關暫時關閉。");
        ImGui.TextWrapped("全職業共用。3 個以上已交戰敵人位於技能實際範圍內才切群體；不足 3 個回單體。關閉後不啟用普通群體輸出。");
        ImGui.Spacing();
        ImGui.Separator();
        drawDirectCycleControls();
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
        ImGui.TextWrapped("懸浮窗跟隨目前職業；下方開關編輯你選取的職業，不會切換循環模式。");
        ImGui.Separator();
        ImGui.TextUnformatted("可啟用選項");
        combatControls.Prepare(selected);
        combatControls.Draw(config, rotation);
        if (entry.Code == "BRD")
        {
            ImGui.Separator();
            SettingsWindow.DrawBardSongSettings(config);
        }
        ImGui.Spacing();
        ImGui.TextDisabled("PvP：唯讀參考與離線練習，不會在遊戲內執行。");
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
                var chosen = !IsLimitedJobPreview && selected == job.Row;
                var enabled = config.RotationEnabledFor(job.Row);
                var icon = Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(62100 + job.Row), out var tex) &&
                    tex.TryGetWrap(out var wrap, out _) ? wrap : null;
                if (chosen) ImGui.PushStyleColor(ImGuiCol.Button, 0xff654787u);
                var label = icon is not null ? $"     {job.Code}##Job" : $"{(enabled ? job.Code : job.Code + " ×")}##Job";
                if (ImGui.Button(label, new Vector2(tile, height)))
                {
                    limitedPreviewJob = 0;
                    selection.Browse(job.Row);
                }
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
        foreach (var job in LimitedJobs)
        {
            if (job.Role != Roles[group]) continue;
            if (index++ % perRow != 0) ImGui.SameLine();
            ImGui.PushID((int)job.Row);
            var chosen = limitedPreviewJob == job.Row;
            if (chosen) ImGui.PushStyleColor(ImGuiCol.Button, 0xff654787u);
            try
            {
                var icon = Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(62100 + job.Row), out var tex) &&
                    tex.TryGetWrap(out var wrap, out _) ? wrap : null;
                var label = icon is null ? $"{job.Code}\n限定##Job" : "##Job";
                if (ImGui.Button(label, new Vector2(tile, height))) limitedPreviewJob = job.Row;
                if (icon is not null)
                {
                    // Render icon and labels without creating another hover/click target.
                    var from = ImGui.GetItemRectMin() + new Vector2(5, 8);
                    var draw = ImGui.GetWindowDrawList();
                    draw.AddImage(icon.Handle, from, from + new Vector2(22), Vector2.Zero, Vector2.One, 0xffffffffu);
                    var text = ImGui.GetColorU32(ImGuiCol.Text);
                    var textOrigin = ImGui.GetItemRectMin() + new Vector2(30, 3);
                    draw.AddText(textOrigin, text, job.Code);
                    draw.AddText(textOrigin + new Vector2(0, ImGui.GetTextLineHeight()), text, "限定");
                }
                if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{job.Name}（限定職業，僅供查看）");
            }
            finally
            {
                if (chosen) ImGui.PopStyleColor();
                ImGui.PopID();
            }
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
