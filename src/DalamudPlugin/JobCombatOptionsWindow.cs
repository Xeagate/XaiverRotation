using System;
using System.Numerics;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.ManagedFontAtlas;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Edits existing job preferences. It is not a rotation controller or action sender.</summary>
internal sealed class JobCombatOptionsWindow : Window
{
    private readonly XaiverAppearance appearance;
    private readonly XaiverJobCombatControls controls;
    private readonly Configuration configuration;
    private readonly CombatAutoRotation rotation;
    internal IFontHandle? LargerFont { private get; set; }
    private IFontHandle? pushedFont;

    internal JobCombatOptionsWindow(Configuration configuration, XaiverAppearance appearance, CombatAutoRotation rotation)
        : base("PVE戰技懸浮窗###XaiverJobCombatOptions")
    {
        this.appearance = appearance;
        this.configuration = configuration;
        this.rotation = rotation;
        controls = new XaiverJobCombatControls();
        Size = new Vector2(350, 195);
        SizeCondition = ImGuiCond.FirstUseEver;
        Flags |= ImGuiWindowFlags.NoCollapse;
    }

    public override void PreDraw()
    {
        if (LargerFont is { Available: true } font)
        {
            font.Push();
            pushedFont = font;
        }
        var row = Plugin.ClientState.IsLoggedIn ? Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0 : 0;
        var job = XaiverRoleLab.Find(row);
        controls.Prepare(row);
        // The suffix keeps position and window identity stable across job changes.
        WindowName = job.Code is null ? "PVE戰技懸浮窗###XaiverJobCombatOptions"
            : $"PVE戰技懸浮窗 {UiZhTw.Label(job.Code)}({job.Code})###XaiverJobCombatOptions";
        var em = ImGui.GetFontSize();
        var style = ImGui.GetStyle();
        var titleWidth = ImGui.CalcTextSize(WindowName.Split("###", 2)[0]).X;
        var rows = controls.Rows;
        var columns = XaiverJobCombatControls.Columns;
        // Keep the grid at the same row count throughout a drag. Reserve padding,
        // title buttons, and footer space before ImGui applies the resize.
        var minCellWidth = controls.WidestLabel() + em + 2 * (style.CellPadding.X + style.FramePadding.X);
        var minimumWidth = MathF.Max(titleWidth + 5f * em, columns * minCellWidth +
            2 * style.WindowPadding.X + style.ScrollbarSize);
        var footerLineCount = controls.FooterLines(rotation);
        var minimumHeight = rows * (XaiverJobCombatControls.ButtonHeightEm * em + 2 * style.CellPadding.Y)
            + em + 2 * style.FramePadding.Y + 2 * style.WindowPadding.Y + .5f * em
            + footerLineCount * (em + style.ItemSpacing.Y);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(MathF.Ceiling(minimumWidth), MathF.Ceiling(minimumHeight)),
            MaximumSize = new Vector2(MathF.Max(740, MathF.Ceiling(minimumWidth)), MathF.Max(570, MathF.Ceiling(minimumHeight))),
        };
    }

    public override void PostDraw()
    {
        pushedFont?.Pop();
        pushedFont = null;
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, .75f);

        controls.Draw(configuration, rotation, appearance);
    }
}

/// <summary>One catalog, one way to read and update the current job's preferences.</summary>
internal sealed class XaiverJobCombatControls
{
    private Configuration configuration = null!;
    private CombatAutoRotation rotation = null!;
    private XaiverAppearance? appearance;
    private const uint Machinist = 31, Samurai = 34;
    internal const int Columns = 3;
    internal const float ButtonHeightEm = 1.85f;
    private bool pvp, asCheckboxes;
    private XaiverJobCombatOption supported, options;
    private uint? builtForJob;
    private uint row;
    private readonly List<(string Label, Action Render)> buttons = new();
    private static readonly uint[] RobotRows = [2864, 16501];

    internal int Rows => (buttons.Count + Columns - 1) / Columns;

    internal void Prepare(uint job)
    {
        row = job;
        pvp = Plugin.ClientState.IsPvP;
        supported = XaiverJobCombatOptions.Supported(row);
        if (builtForJob != row) BuildButtons();
    }

    internal float WidestLabel()
    {
        var widest = 0f;
        foreach (var button in buttons) widest = MathF.Max(widest, ImGui.CalcTextSize(button.Label).X);
        return widest;
    }

    private bool PendingArea(CombatAutoRotation runtime) =>
        runtime.ActiveJob == row && runtime.PendingAreaMode is not null;

    internal int FooterLines(CombatAutoRotation runtime) =>
        (pvp || supported == XaiverJobCombatOption.None ? 1 : 0) + (PendingArea(runtime) ? 1 : 0);

    internal void Draw(Configuration config, CombatAutoRotation runtime, XaiverAppearance? look = null)
    {
        configuration = config;
        rotation = runtime;
        appearance = look;
        asCheckboxes = look is null;
        options = configuration.CombatOptionsFor(row);
        var original = options;
        var columns = asCheckboxes && ImGui.GetContentRegionAvail().X < 3 * (WidestLabel() + 3 * ImGui.GetFontSize())
            ? 1 : Columns;
        if (ImGui.BeginTable("##XaiverJobCombatQuickOptions", columns, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                foreach (var button in buttons) button.Render();
            }
            finally { ImGui.EndTable(); }
        }
        if (options != original) configuration.SetCombatOptionsFor(row, options);
        if (pvp) ImGui.TextDisabled("PvP 區域不套用或更改 PvE 戰鬥選項。");
        else if (supported == XaiverJobCombatOption.None) ImGui.TextDisabled("登入並切換至支援的戰鬥職業。");

        if (PendingArea(runtime))
            ImGui.TextDisabled("群體模式將在目前技能序列結束後套用。");

    }

    private void BuildButtons()
    {
        builtForJob = row;
        buttons.Clear();
        AddOption(XaiverJobCombatOption.HoldBurst, "自動爆發", "只控制此職業列入「保留爆發技」的技能；不更改手動施放或時間軸。");
        AddOption(XaiverJobCombatOption.AllowInterrupt, "打斷", "只在符合既有條件時，對目前正在讀條且可打斷的敵人使用技能。");
        AddOption(XaiverJobCombatOption.AllowSelfProtection, "內丹", $"只在自身生命值不高於 {XaiverJobCombatOptions.LowHpPercent}% 且可安全插技時使用內丹。");
        if (row == Machinist)
        {
            AddPreference(XaiverMachinistQuickOption.PreferSaw, "先打飛鋸", "開場第一個 GCD 優先施放迴轉飛鋸；未就緒時照原起手。戰鬥中仍保護即將到期的技能及爆發窗口。");
            AddSkills("機器人", "允許自動部署車式浮空砲塔及自走人偶后。", RobotRows);
            AddPreference(XaiverMachinistQuickOption.QuickBurst, "快速爆發", "搭配技能已就緒時，允許在較早且仍可安全插技的窗口上野火。");
            AddSkills("槍管加熱", "切換槍管加熱技能家族；同一技能鍵變化的全金屬爆發仍需符合原有判定。", 7414);
            AddPreference(XaiverMachinistQuickOption.SpendResources, "傾瀉資源", "離下次爆發較遠時優先消耗電量及接近滿額的熱量。");
            AddSkills("野火", "允許循環使用野火；仍受自動爆發和技能條件限制。", 2878);
            AddSkills("超荷", "允許循環使用超荷；保留武器技冷卻與插技檢查。", 17209);
            AddSkills("整備", "允許循環使用整備。", 2876);
            Add("AOE", DrawArea);
        }
        else if (row == Samurai)
        {
            AddSamurai(XaiverSamuraiQuickOption.No120, "不打120", "暫不主動開兩分鐘爆發，包括意氣衝天與閃影／紅蓮；仍可打完已觸發的後續技能。");
            AddSamurai(XaiverSamuraiQuickOption.ImmediateRepeat, "立即回返", "已觀測到可施放的回返形態時，先打波切回返，再打其他回返。");
            AddSkills("閃影紅蓮", "允許必殺劍・閃影及紅蓮；循環依單體／群體選擇。", 16481, 7496);
            AddSamurai(XaiverSamuraiQuickOption.DelayShoha, "延後照破", "兩分鐘爆發快好時略微保留；下一招可能增加冥想時不延後，避免溢出。");
            AddSamurai(XaiverSamuraiQuickOption.DelayRepeat, "延遲回返", "允許即將到期的彼岸花優先於回返，不額外停手等冷卻。");
            AddSkills("彼岸花", "允許循環維持彼岸花。", 7489);
            AddSkills("明鏡止水", "允許循環使用明鏡止水。", 7499);
            AddSamurai(XaiverSamuraiQuickOption.SpendResources, "傾瀉資源", "合法插技窗口內優先消耗接近上限的劍氣，仍預留殘心所需資源。");
            AddSkills("殘心", "允許使用已觸發的殘心。", 36964);
            Add("真北", DrawTrueNorth);
            AddSkills("奧義斬浪", "允許奧義斬浪及其對應回返形態。", 25781);
            AddSamurai(XaiverSamuraiQuickOption.BufferCombo, "強制墊刀", "連段即將到期且不會覆蓋已有的閃時，先完成該段；不打斷回返或瀕臨到期的奧義。");
            AddSkills("照破", "允許使用照破。", 16487);
            AddSkills("震天", "允許必殺劍・震天。", 7490);
            AddSkills("燕飛", "允許離開近戰距離時使用燕飛，仍保護待回返技能。", 7486);
            Add("AOE", DrawArea);
            AddSamurai(XaiverSamuraiQuickOption.AoeQuickIaijutsu, "AOE疾閃", "群體模式時，若奧義不會到期且已確認兩閃，優先使用對應的群體居合。");
        }

        void Add(string label, Action action) => buttons.Add((label, action));
        void AddOption(XaiverJobCombatOption option, string label, string description) =>
            Add(label, () => DrawOption(option, label, description));
        void AddPreference(XaiverMachinistQuickOption option, string label, string description) =>
            Add(label, () => DrawPreference(option, label, description));
        void AddSamurai(XaiverSamuraiQuickOption option, string label, string description) =>
            Add(label, () => DrawSamurai(option, label, description));
        void AddSkills(string label, string description, params uint[] ids) =>
            Add(label, () => DrawSkills(label, description, ids));
    }

    private void DrawTrueNorth()
    {
        if (!DrawButton("sam-true-north", "真北", configuration.TrueNorthFor(row), !pvp,
                "切換武士的自動真北，不會改變其他職業。")) return;
        configuration.TrueNorthByJob ??= new();
        configuration.TrueNorthByJob[row] = !configuration.TrueNorthFor(row);
        configuration.Save();
    }

    private void DrawOption(XaiverJobCombatOption option, string label, string description)
    {
        var enabledForJob = (supported & option) != 0;
        if (DrawButton($"combat-{option}", label, XaiverJobCombatOptions.QuickToggleEnabled(row, options, option),
                enabledForJob && !pvp, enabledForJob ? description : "目前職業不支援這個選項。"))
            options = XaiverJobCombatOptions.ToggleQuickOption(row, options, option);
    }

    private void DrawArea()
    {
        var area = rotation.AreaPreferenceFor(configuration, row);
        if (DrawButton("job-area", "AOE", area, !pvp && configuration.RotationEnabledFor(row),
                "切換目前職業的單體／群體循環，不會改變選敵模式或重新啟動循環。"))
            rotation.TrySetAreaPreference(configuration, row, !area);
    }

    private void DrawSamurai(XaiverSamuraiQuickOption option, string label, string description)
    {
        var prior = configuration.SamuraiQuickOptions;
        if (!DrawButton($"samurai-{option}", label, (prior & option) != 0, !pvp, description)) return;
        configuration.SamuraiQuickOptions = XaiverSamuraiQuickPolicy.Toggle(prior, option);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawSkills(string label, string description, params uint[] ids)
    {
        var enabled = Array.TrueForAll(ids, id => XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob, row, id));
        if (!DrawButton($"mch-skill-{ids[0]}", label, enabled, !pvp, description)) return;
        configuration.DisabledSkillsByJob ??= new();
        foreach (var id in ids)
            XaiverSkillSwitches.Set(configuration.DisabledSkillsByJob, row, id, !enabled);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawPreference(XaiverMachinistQuickOption option, string label, string description)
    {
        var prior = configuration.MachinistQuickOptions;
        if (!DrawButton($"mch-style-{option}", label, (prior & option) != 0, !pvp, description)) return;
        configuration.MachinistQuickOptions = prior ^ option;
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private bool DrawButton(string id, string label, bool enabled, bool clickable, string description)
    {
        ImGui.TableNextColumn();
        if (asCheckboxes)
        {
            ImGui.BeginDisabled(!clickable);
            try
            {
                var checkedValue = enabled;
                var changed = ImGui.Checkbox($"{label}##JobCombat{id}", ref checkedValue);
                ExplainOption(description);
                return changed && clickable;
            }
            finally { ImGui.EndDisabled(); }
        }
        var lit = clickable && enabled;
        var look = appearance!.Look;
        // An off button always stays achromatic, even when the selected theme is tinted.
        var offFill = XaiverColor.FromHex(look.IsLight ? 0xC8C8C8u : 0x353535u);
        var offHover = XaiverColor.FromHex(look.IsLight ? 0xBDBDBDu : 0x414141u);
        var offBorder = XaiverColor.FromHex(look.IsLight ? 0x848484u : 0x6B6B6Bu);
        var fill = lit ? XaiverColor.Lerp(look.SecondaryBackground, look.Accent, .66f).WithAlpha(1) : offFill;
        var hover = lit ? XaiverColor.Lerp(look.SecondaryBackground, look.Accent, .75f).WithAlpha(1) : offHover;
        var border = lit ? look.Accent.WithAlpha(.95f) : offBorder;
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
            try { pressed = ImGui.Button($"{label}##JobCombat{id}", new Vector2(-1, ButtonHeightEm * ImGui.GetFontSize())); }
            finally { ImGui.PopStyleColor(); }
            ExplainOption(description);
            return pressed && clickable;
        }
        finally
        {
            ImGui.EndDisabled();
            ImGui.PopStyleColor(4);
        }
    }

    private void ExplainOption(string description)
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        ImGui.BeginTooltip();
        try { ImGui.TextWrapped(pvp ? "只適用於 PvE。" : description); }
        finally { ImGui.EndTooltip(); }
    }

}
