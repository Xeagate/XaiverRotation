using System;
using System.Numerics;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility;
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
    private XaiverJobCombatWindowFit fit;

    internal JobCombatOptionsWindow(Configuration configuration, XaiverAppearance appearance, CombatAutoRotation rotation)
        : base("PVE戰技懸浮窗###XaiverJobCombatOptions")
    {
        this.appearance = appearance;
        this.configuration = configuration;
        this.rotation = rotation;
        controls = new XaiverJobCombatControls();
        Flags |= ImGuiWindowFlags.NoCollapse;
    }

    public override void OnOpen() => fit.Reopen();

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
        var minimum = XaiverJobCombatWindowFit.Measure(controls.ButtonCount, XaiverJobCombatControls.Columns,
            XaiverJobCombatControls.ButtonHeightEm, em, titleWidth, controls.WidestLabel(),
            controls.FooterWidth(rotation, configuration), controls.FooterLines(rotation, configuration),
            style.WindowPadding, style.CellPadding, style.FramePadding, style.ItemSpacing.Y, style.ScrollbarSize,
            style.WindowMinSize, ImGuiHelpers.GlobalScale);
        // Dalamud multiplies Size and SizeConstraints by GlobalScale when applying them.
        // Resize once on open/job change; clearing Size afterwards preserves manual resizing.
        Size = fit.ShouldFit(row) ? minimum : null;
        SizeCondition = ImGuiCond.Always;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = minimum,
            MaximumSize = Vector2.Max(new Vector2(740, 570), minimum),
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
    private const uint Monk = 20, Dragoon = 22, Ninja = 30, Machinist = 31, Samurai = 34, Reaper = 39;
    internal const int Columns = 3;
    internal const float ButtonHeightEm = 1.85f;
    private bool pvp, asCheckboxes;
    private XaiverJobCombatOption supported, options;
    private uint? builtForJob;
    private uint row;
    private readonly List<(string Label, Action Render)> buttons = new();
    private static readonly uint[] RobotRows = [2864, 16501];

    internal int ButtonCount => buttons.Count;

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

    private string? AvailabilityNotice => pvp ? "PvP 區域不套用或更改 PvE 戰鬥選項。" :
        supported == XaiverJobCombatOption.None ? "登入並切換至支援的戰鬥職業。" : null;
    private const string AreaNotice = "群體模式將在目前技能序列結束後套用。";

    internal int FooterLines(CombatAutoRotation runtime, Configuration config) =>
        (AvailabilityNotice is not null ? 1 : 0) + (PendingArea(runtime) ? 1 : 0) +
        (!pvp && config.MeleeQuickOptionsFor(row).Has(XaiverMeleeQuickOption.Position) ? 1 : 0);

    internal float FooterWidth(CombatAutoRotation runtime, Configuration config)
    {
        var width = AvailabilityNotice is { } notice ? ImGui.CalcTextSize(notice).X : 0;
        if (PendingArea(runtime)) width = MathF.Max(width, ImGui.CalcTextSize(AreaNotice).X);
        if (!pvp && config.MeleeQuickOptionsFor(row).Has(XaiverMeleeQuickOption.Position))
            width = MathF.Max(width, ImGui.CalcTextSize(PositionalHint(runtime)).X);
        return width;
    }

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
        if (AvailabilityNotice is { } notice) ImGui.TextDisabled(notice);
        if (PendingArea(runtime)) ImGui.TextDisabled(AreaNotice);
        if (!asCheckboxes && !pvp && configuration.MeleeQuickOptionsFor(row).Has(XaiverMeleeQuickOption.Position))
            DrawPositionalHint();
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
            AddSkills("槍管加熱", "允許使用槍管加熱。若停用此技能家族，其變招也無法自動使用。", 7414);
            AddSkills("全金屬爆發", "單獨允許或停用全金屬爆發變招，不會停用槍管加熱。", 36982);
            AddPreference(XaiverMachinistQuickOption.AutoMitigation, "自動減傷", "自身血量不高於 50% 且有安全插技時使用策動；不覆蓋策動、行吟或防守之桑巴。");
            AddPreference(XaiverMachinistQuickOption.WildfirePriority, "野火優先", "保留插技窗口給野火，不先送出可延後的機器人或充能傷害技；不略過防溢出與爆發搭配。");
            AddPreference(XaiverMachinistQuickOption.BurstMedicine, "爆發藥", "爆發前有足夠插技空間時，使用背包中已確認的靈巧爆發藥；會消耗道具。");
            AddPreference(XaiverMachinistQuickOption.SaveResources, "存資源", "已知爆發在 24 秒內時，無溢出風險才多保留熱量及電量；與傾瀉資源互斥。");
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

        else if (row == Ninja)
        {
            AddMelee(XaiverMeleeQuickOption.No120, "不打120", "暫不主動開兩分鐘的爆發技能，已開始的技能繼續完成。");
            AddMelee(XaiverMeleeQuickOption.No60, "不打60", "暫不主動開生殺予奪和攻其不備／百雷銃相關的 60 秒窗口。");
            AddMelee(XaiverMeleeQuickOption.Bunshin, "分身之術", "允許循環使用分身之術。");
            AddMelee(XaiverMeleeQuickOption.Suiton, "水遁", "允許循環以水遁或對應群體忍術準備爆發。");
            AddMelee(XaiverMeleeQuickOption.Opener, "起手準備", "開戰初始可優先為第一個爆發窗口準備水遁；不更改自訂時間軸。");
            AddMelee(XaiverMeleeQuickOption.NoOvercap, "忍術防溢出", "在已確認忍術充能將滿時提高消耗優先度。");
            AddMelee(XaiverMeleeQuickOption.Ranged, "離遠飛刀", "近戰距離外允許飛刀補空檔，保留忍術與目標安全檢查。");
            AddMelee(XaiverMeleeQuickOption.Spend, "傾瀉資源", "允許提早消耗忍術與忍氣，不等待爆發才消耗。");
            Add("真北", DrawTrueNorth);
            AddMelee(XaiverMeleeQuickOption.Align120, "鎌鼬對齊120", "短暫保留殘影鎌鼬以對齊已知冷卻，不讓即將到期的觸發逾時。");
            Add("AOE", DrawArea);
            AddPosition();
        }
        else if (row == Reaper)
        {
            AddMelee(XaiverMeleeQuickOption.No120, "120", "允許自動使用兩分鐘的神秘環；與自動爆發總開關共同生效。", invert: true);
            AddMelee(XaiverMeleeQuickOption.Hook, "勾刃", "允許近戰距離外使用已可瞬發的勾刃。");
            AddMelee(XaiverMeleeQuickOption.HarvestMoon, "收穫月", "允許使用已儲存的收穫月作為遠距填充。");
            AddMelee(XaiverMeleeQuickOption.SoulSlice, "靈魂切片", "允許使用靈魂切片／靈魂鐮刀來產生靈魂。");
            AddMelee(XaiverMeleeQuickOption.Ranged, "遠離施法", "遠離目標時，站定且可安全施法才允許讀條勾刃。");
            AddMelee(XaiverMeleeQuickOption.Enshroud, "附體", "允許進入夜遊魂衣；不取消已開始的附體技能。");
            AddMelee(XaiverMeleeQuickOption.Spend, "傾瀉資源", "允許提前傾瀉可用量譜；仍保留技能安全判定。");
            Add("真北", DrawTrueNorth);
            AddMelee(XaiverMeleeQuickOption.ReaperFiller, "隱匿揮割", "允許隱匿揮割及對應靈魂填充技能。");
            AddMelee(XaiverMeleeQuickOption.Gluttony, "暴食", "允許主動使用暴食，不取消已變化的附體技能。");
            Add("AOE", DrawArea);
            AddMelee(XaiverMeleeQuickOption.Dot, "死亡烙印", "維持死亡烙印易傷效果，不是持續傷害。");
        }
        else if (row == Dragoon)
        {
            AddMelee(XaiverMeleeQuickOption.No120, "不打120", "暫不主動開戰鬥連禱。");
            AddMelee(XaiverMeleeQuickOption.No60, "不打60", "暫不主動開猛槍與格外的 60 秒爆發窗口。");
            AddMelee(XaiverMeleeQuickOption.DualDot, "雙目標櫻花", "附近恰有兩個交戰目標時優先補目前目標的櫻花連段；不會自行換目標。");
            AddMelee(XaiverMeleeQuickOption.Drakesbane, "天龍點睛", "允許在已確認的連段末尾使用天龍點睛。");
            AddMelee(XaiverMeleeQuickOption.Straight, "只打直刺連", "優先採用直刺連；與只打櫻花連互斥。");
            AddMelee(XaiverMeleeQuickOption.Blossom, "只打櫻花連", "優先採用櫻花連；與只打直刺連互斥。");
            AddMelee(XaiverMeleeQuickOption.Dragonfire, "龍炎衝", "允許在接戰的近戰距離內使用龍炎衝，仍保留動畫鎖與位移開關。");
            AddMelee(XaiverMeleeQuickOption.Opener, "起手準備", "允許先準備連段增益再啟動開場爆發。");
            AddMelee(XaiverMeleeQuickOption.Stardiver, "墜星衝", "允許在近戰距離內使用已就緒的墜星衝。");
            AddMelee(XaiverMeleeQuickOption.Piercing, "貫穿尖", "允許在近戰距離外以貫穿尖填補空檔。");
            AddMelee(XaiverMeleeQuickOption.NoDash, "禁用位移", "禁止循環主動發出帶位移的跳躍動作。");
            Add("真北", DrawTrueNorth);
            AddMelee(XaiverMeleeQuickOption.HighJump, "高跳", "允許跳躍／高跳技能家族及相應後續。");
            AddMelee(XaiverMeleeQuickOption.Align120, "對齊爆發", "戰鬥連禱即將就緒時，短暫等待再開可對齊的爆發技能。");
            Add("AOE", DrawArea);
            AddPosition();
        }
        else if (row == Monk)
        {
            AddMelee(XaiverMeleeQuickOption.No120, "不打120", "暫不主動開義結金蘭。");
            AddMelee(XaiverMeleeQuickOption.No60, "不打60", "暫不主動開紅蓮極意。");
            AddMelee(XaiverMeleeQuickOption.FormShift, "自動演武", "循環已啟用時，在戰鬥外且未持有無形身形時對自己使用演武；不開怪。");
            AddMelee(XaiverMeleeQuickOption.NoBalance, "不打震腳", "不主動使用震腳，保留已觀測的狀態。");
            AddMelee(XaiverMeleeQuickOption.Blitz, "必殺技", "允許使用已就緒的必殺技。");
            AddMelee(XaiverMeleeQuickOption.DelayReply, "延後絕空拳", "近身時保留至接近到期；離遠時仍可維持出手。");
            AddMelee(XaiverMeleeQuickOption.Spend, "傾瀉資源", "只有已滿且可合法插技時，提高鬥氣技能優先度。");
            AddMelee(XaiverMeleeQuickOption.WindAlign, "疾風對齊120", "義結金蘭即將就緒時短暫保留疾風極意。");
            Add("真北", DrawTrueNorth);
            AddMelee(XaiverMeleeQuickOption.Align120, "對齊爆發", "義結金蘭即將就緒時短暫保留紅蓮極意。");
            AddMelee(XaiverMeleeQuickOption.Solar, "震腳打陽", "在可用的武技形態內偏好練出陽之鬥氣，與打陰互斥。");
            AddMelee(XaiverMeleeQuickOption.Lunar, "震腳打陰", "在可用的武技形態內偏好練出陰之鬥氣，與打陽互斥。");
            AddMelee(XaiverMeleeQuickOption.Pool, "存資源", "義結金蘭即將就緒且不會溢出時短暫保留鬥氣。");
            AddPosition();
        }

        void Add(string label, Action action) => buttons.Add((label, action));
        void AddOption(XaiverJobCombatOption option, string label, string description) =>
            Add(label, () => DrawOption(option, label, description));
        void AddPreference(XaiverMachinistQuickOption option, string label, string description) =>
            Add(label, () => DrawPreference(option, label, description));
        void AddSamurai(XaiverSamuraiQuickOption option, string label, string description) =>
            Add(label, () => DrawSamurai(option, label, description));
        void AddMelee(XaiverMeleeQuickOption flag, string label, string description, bool invert = false) =>
            Add(label, () => DrawMeleeOption(flag, label, description, invert));
        void AddPosition() => AddMelee(XaiverMeleeQuickOption.Position, "身位提示", "顯示預計施放的技能及該技能需要的側面或背面；不會移動角色。");
        void AddSkills(string label, string description, params uint[] ids) =>
            Add(label, () => DrawSkills(label, description, ids));
    }

    private void DrawMeleeOption(XaiverMeleeQuickOption flag, string label, string description, bool invert)
    {
        var prior = configuration.MeleeQuickOptionsFor(row);
        if (!DrawButton($"melee-{flag}", label, prior.Has(flag) != invert, !pvp, description)) return;
        configuration.MeleeQuickOptionsByJob ??= new();
        configuration.MeleeQuickOptionsByJob[row] = XaiverMeleeQuickPolicy.Toggle(prior, flag);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawPositionalHint() => ImGui.TextDisabled(PositionalHint(rotation));

    private string PositionalHint(CombatAutoRotation runtime)
    {
        var hint = runtime.ActiveJob == row && runtime.IsRunning && !runtime.WaitingForTarget &&
                   !Plugin.TimelineExecutor.Active
            ? Plugin.PositionalHint.Read(row, runtime.SelectedEncounterTarget, Environment.TickCount64)
            : null;
        if (hint is { } action)
        {
            var side = action.Required == XaiverPositionalNeed.Flank ? "側面" : "背面";
            return $"身位：{UiZhTw.Label(action.Skill)} → {side}";
        }
        return "身位：目前無需提示";
    }

    private void DrawTrueNorth()
    {
        if (!DrawButton("true-north", "真北", configuration.TrueNorthFor(row), !pvp,
                "切換目前職業的自動真北，不會改變其他職業。")) return;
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
        configuration.MachinistQuickOptions = XaiverMachinistLivePolicy.Toggle(prior, option);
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
