using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Edits existing job preferences. It is not a rotation controller or action sender.</summary>
internal sealed class JobCombatOptionsWindow : Window
{
    private readonly Configuration configuration;
    private readonly XaiverAppearance appearance;

    internal JobCombatOptionsWindow(Configuration configuration, XaiverAppearance appearance)
        : base("PvE 戰鬥選項###XaiverJobCombatOptions")
    {
        this.configuration = configuration;
        this.appearance = appearance;
        Size = new Vector2(350, 164);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(270, 146), MaximumSize = new Vector2(740, 570),
        };
        Flags |= ImGuiWindowFlags.NoCollapse;
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, .75f);

        var row = Plugin.ClientState.IsLoggedIn ? Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0 : 0;
        var supported = XaiverJobCombatOptions.Supported(row);
        var pvp = Plugin.ClientState.IsPvP;
        var job = XaiverRoleLab.Find(row);
        ImGui.TextUnformatted(job.Code is null ? "尚無對應職業" : $"目前職業：{UiZhTw.Label(job.Code)}（{job.Code}）");
        ImGui.Separator();
        var options = configuration.CombatOptionsFor(row);
        var original = options;
        var columns = ImGui.GetContentRegionAvail().X >= 16f * ImGui.GetFontSize() ? 3 : 1;
        if (ImGui.BeginTable("##XaiverJobCombatQuickOptions", columns, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                DrawOption(XaiverJobCombatOption.HoldBurst, "自動爆發", "只控制此職業列入「保留爆發技」的技能；不更改手動施放或時間軸。");
                DrawOption(XaiverJobCombatOption.AllowInterrupt, "打斷", "只在符合既有條件時，對目前正在讀條且可打斷的敵人使用技能。");
                DrawOption(XaiverJobCombatOption.AllowSelfProtection, "自保", $"只在自身生命值不高於 {XaiverJobCombatOptions.LowHpPercent}% 且可安全插技時使用內丹。");
            }
            finally { ImGui.EndTable(); }
        }
        if (options != original) configuration.SetCombatOptionsFor(row, options);
        if (pvp) ImGui.TextDisabled("PvP 區域不套用或更改 PvE 戰鬥選項。");
        else if (supported == XaiverJobCombatOption.None) ImGui.TextDisabled("登入並切換至支援的戰鬥職業。");

        void DrawOption(XaiverJobCombatOption option, string label, string description)
        {
            ImGui.TableNextColumn();
            var enabledForJob = (supported & option) != 0;
            var clickable = enabledForJob && !pvp;
            var lit = clickable && XaiverJobCombatOptions.QuickToggleEnabled(row, options, option);
            var look = appearance.Look;
            var fill = XaiverColor.Lerp(look.SecondaryBackground, look.Accent, lit ? .44f : .05f).WithAlpha(1);
            var hover = XaiverColor.Lerp(look.SecondaryBackground, look.Accent, lit ? .55f : .18f).WithAlpha(1);
            var border = lit ? look.Accent.WithAlpha(.95f) : look.Separator.WithAlpha(.52f);
            var state = !enabledForJob ? "不支援" : pvp ? "暫停" : lit ? "開啟" : "關閉";
            ImGui.PushStyleColor(ImGuiCol.Button, fill.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hover.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, hover.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.Border, border.ToAbgr());
            ImGui.BeginDisabled(!clickable);
            try
            {
                if (ImGui.Button($"{label}\n{state}##JobCombat{option}", new Vector2(-1, 2.7f * ImGui.GetFontSize())) && clickable)
                    options = XaiverJobCombatOptions.ToggleQuickOption(row, options, option);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                {
                    ImGui.BeginTooltip();
                    try { ImGui.TextWrapped(!enabledForJob ? "目前職業不支援這個選項。" : pvp ? "只適用於 PvE。" : description); }
                    finally { ImGui.EndTooltip(); }
                }
            }
            finally
            {
                ImGui.EndDisabled();
                ImGui.PopStyleColor(4);
            }
        }
    }
}
