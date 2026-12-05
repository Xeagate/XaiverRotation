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
    private readonly CombatAutoRotation rotation;
    private const uint Machinist = 31;
    private uint row;

    private static readonly uint[] RobotRows = [2864, 16501];

    internal JobCombatOptionsWindow(Configuration configuration, XaiverAppearance appearance, CombatAutoRotation rotation)
        : base("PVE戰鬥選項###XaiverJobCombatOptions")
    {
        this.configuration = configuration;
        this.appearance = appearance;
        this.rotation = rotation;
        Size = new Vector2(350, 195);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(270, 146), MaximumSize = new Vector2(740, 570),
        };
        Flags |= ImGuiWindowFlags.NoCollapse;
    }

    public override void PreDraw()
    {
        row = Plugin.ClientState.IsLoggedIn ? Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0 : 0;
        var job = XaiverRoleLab.Find(row);
        // The suffix keeps position and window identity stable across job changes.
        WindowName = job.Code is null ? "PVE戰鬥選項###XaiverJobCombatOptions"
            : $"PVE戰鬥選項  職業：{UiZhTw.Label(job.Code)} ({job.Code})###XaiverJobCombatOptions";
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, .75f);

        var supported = XaiverJobCombatOptions.Supported(row);
        var pvp = Plugin.ClientState.IsPvP;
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
                if (row == Machinist)
                {
                    DrawPreference(XaiverMachinistQuickOption.PreferSaw, "先打飛鋸", "在不打斷開場、爆發與即將到期技能時，優先使用迴轉飛鋸。");
                    DrawSkills("機器人", "允許自動部署車式浮空砲塔及自走人偶后。", RobotRows);
                    DrawPreference(XaiverMachinistQuickOption.QuickBurst, "快速爆發", "搭配技能已就緒時，允許在較早且仍可安全插技的窗口上野火。");
                    DrawSkills("槍管加熱", "切換槍管加熱技能家族；同一技能鍵變化的全金屬爆發仍需符合原有判定。", 7414);
                    DrawPreference(XaiverMachinistQuickOption.SpendResources, "傾瀉資源", "離下次爆發較遠時優先消耗電量及接近滿額的熱量。");
                    DrawSkills("野火", "允許循環使用野火；仍受自動爆發和技能條件限制。", 2878);
                    DrawSkills("超荷", "允許循環使用超荷；保留武器技冷卻與插技檢查。", 17209);
                    DrawSkills("整備", "允許循環使用整備。", 2876);
                    var area = rotation.AreaPreferenceFor(configuration, row);
                    if (DrawButton("mch-area", "AOE", area, !pvp && configuration.RotationEnabledFor(row),
                            "切換機工士的單體／群體循環，不會改變選敵模式或重新啟動循環。限安全時機套用。"))
                        rotation.TrySetAreaPreference(configuration, row, !area);
                }
            }
            finally { ImGui.EndTable(); }
        }
        if (options != original) configuration.SetCombatOptionsFor(row, options);
        if (pvp) ImGui.TextDisabled("PvP 區域不套用或更改 PvE 戰鬥選項。");
        else if (supported == XaiverJobCombatOption.None) ImGui.TextDisabled("登入並切換至支援的戰鬥職業。");

        if (row == Machinist && rotation.ActiveJob == row && rotation.PendingAreaMode is not null)
            ImGui.TextDisabled("群體模式將在目前技能序列結束後套用。");

        void DrawOption(XaiverJobCombatOption option, string label, string description)
        {
            var enabledForJob = (supported & option) != 0;
            if (DrawButton($"combat-{option}", label, XaiverJobCombatOptions.QuickToggleEnabled(row, options, option),
                    enabledForJob && !pvp, enabledForJob ? description : "目前職業不支援這個選項。"))
                options = XaiverJobCombatOptions.ToggleQuickOption(row, options, option);
        }

        void DrawSkills(string label, string description, params uint[] ids)
        {
            var enabled = Array.TrueForAll(ids, id => XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob, row, id));
            if (!DrawButton($"mch-skill-{ids[0]}", label, enabled, !pvp, description)) return;
            configuration.DisabledSkillsByJob ??= new();
            foreach (var id in ids)
                XaiverSkillSwitches.Set(configuration.DisabledSkillsByJob, row, id, !enabled);
            Plugin.ClearActionHints();
            configuration.Save();
        }

        void DrawPreference(XaiverMachinistQuickOption option, string label, string description)
        {
            var prior = configuration.MachinistQuickOptions;
            if (!DrawButton($"mch-style-{option}", label, (prior & option) != 0, !pvp, description)) return;
            configuration.MachinistQuickOptions = prior ^ option;
            Plugin.ClearActionHints();
            configuration.Save();
        }

        bool DrawButton(string id, string label, bool enabled, bool clickable, string description)
        {
            ImGui.TableNextColumn();
            var lit = clickable && enabled;
            var look = appearance.Look;
            var fill = XaiverColor.Lerp(look.SecondaryBackground, look.Accent, lit ? .66f : .05f).WithAlpha(1);
            var hover = XaiverColor.Lerp(look.SecondaryBackground, look.Accent, lit ? .75f : .18f).WithAlpha(1);
            var border = lit ? look.Accent.WithAlpha(.95f) : look.Separator.WithAlpha(.52f);
            var ink = MathF.Min(XaiverColor.ContrastRatio(XaiverColor.White, fill),
                XaiverColor.ContrastRatio(XaiverColor.White, hover)) >=
                MathF.Min(XaiverColor.ContrastRatio(XaiverColor.Black, fill),
                XaiverColor.ContrastRatio(XaiverColor.Black, hover)) ? XaiverColor.White : XaiverColor.Black;
            ImGui.PushStyleColor(ImGuiCol.Button, fill.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hover.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, hover.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.Border, border.ToAbgr());
            ImGui.BeginDisabled(!clickable);
            try
            {
                ImGui.PushStyleColor(ImGuiCol.Text, ink.ToAbgr());
                bool pressed;
                try { pressed = ImGui.Button($"{label}##JobCombat{id}", new Vector2(-1, 1.85f * ImGui.GetFontSize())); }
                finally { ImGui.PopStyleColor(); }
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                {
                    ImGui.BeginTooltip();
                    try { ImGui.TextWrapped(pvp ? "只適用於 PvE。" : description); }
                    finally { ImGui.EndTooltip(); }
                }
                return pressed && clickable;
            }
            finally
            {
                ImGui.EndDisabled();
                ImGui.PopStyleColor(4);
            }
        }
    }
}
