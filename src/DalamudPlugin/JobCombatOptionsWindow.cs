using System;
using System.Numerics;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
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
    internal IFontHandle? OverlayFont { private get; set; }
    private IFontHandle? pushedFont;
    private XaiverJobCombatWindowFit fit;

    internal JobCombatOptionsWindow(Configuration configuration, XaiverAppearance appearance, CombatAutoRotation rotation)
        : base("PVE戰技懸浮窗###XaiverJobCombatOptions")
    {
        this.appearance = appearance;
        this.configuration = configuration;
        this.rotation = rotation;
        controls = new XaiverJobCombatControls(floatingOverlay: true);
        Flags |= ImGuiWindowFlags.NoCollapse;
    }

    internal void SetOpenBurstMedicineSettings(Action open) => controls.OpenBurstMedicineSettings = open;

    public override void OnOpen() => fit.Reopen();

    public override void PreDraw()
    {
        if (OverlayFont is { Available: true } font)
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
        // Scope tighter padding to this overlay, not the settings panel sharing these controls.
        var style = ImGui.GetStyle();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, style.WindowPadding * .74f);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, style.CellPadding * .7f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, style.FramePadding * .85f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, style.ItemSpacing * .8f);
        var titleWidth = ImGui.CalcTextSize(WindowName.Split("###", 2)[0]).X;
        var minimum = XaiverJobCombatWindowFit.Measure(controls.ButtonCount, XaiverJobCombatControls.Columns,
            XaiverJobCombatControls.ButtonHeightEm, em, titleWidth, controls.WidestLabel(),
            controls.FooterWidth(rotation, configuration), controls.FooterLines(rotation, configuration),
            style.WindowPadding, style.CellPadding, style.FramePadding, style.ItemSpacing.Y, style.ScrollbarSize,
            style.WindowMinSize, ImGuiHelpers.GlobalScale, controls.FooterHeight(rotation, configuration));
        // Dalamud multiplies Size and SizeConstraints by GlobalScale when applying them.
        // Resize once on open/job change; clearing Size afterwards preserves manual resizing.
        Size = fit.ShouldFit(row, minimum) ? minimum : null;
        SizeCondition = ImGuiCond.Always;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = minimum,
            MaximumSize = Vector2.Max(new Vector2(740, 570), minimum),
        };
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(4);
        pushedFont?.Pop();
        pushedFont = null;
    }

    public override bool DrawConditions() => XaiverOverlayVisibilityCondition.Allows(configuration.JobCombatVisibility, IsOpen);

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, .75f, fullChrome: true);

        controls.Draw(configuration, rotation, appearance);
        fit.ObserveDrawnSize(ImGui.GetWindowSize() / MathF.Max(.01f, ImGuiHelpers.GlobalScale));
    }
}

/// <summary>One catalog, one way to read and update the current job's preferences.</summary>
internal sealed class XaiverJobCombatControls(bool floatingOverlay = false)
{
    private Configuration configuration = null!;
    private CombatAutoRotation rotation = null!;
    private XaiverAppearance? appearance;
    private const uint Monk = 20, Dragoon = 22, Ninja = 30, Machinist = 31, Samurai = 34, Reaper = 39;
    private const uint Paladin = 19, Warrior = 21, DarkKnight = 32, Gunbreaker = 37;
    private const uint Bard = 23, Summoner = 27, RedMage = 35, Dancer = 38, Viper = 41, Pictomancer = 42;
    internal const int Columns = 3;
    internal const float ButtonHeightEm = XaiverJobCombatWindowFit.ButtonHeightEm;
    private bool pvp, asCheckboxes;
    private XaiverJobCombatOption supported, options;
    private uint? builtForJob;
    private uint builtForBurstLevel;
    private uint row;
    private readonly List<(string Label, Action Render)> buttons = new();
    private readonly List<(string Label, uint Color, Vector2 Min, Vector2 Max, Vector2 Measured, bool Visible)> frameLabels = new();
    private static readonly Lazy<string[]> commonCaptions = new(BuildCommonCaptions);
    private int commonCaptionFont;
    private float commonCaptionEm, commonCaptionWidth;

    private static string[] BuildCommonCaptions()
    {
        // Read only the existing display registry, without invoking renderers
        // or modifying preferences. Dynamic captions are included explicitly.
        var captions = new HashSet<string>(StringComparer.Ordinal)
        {
            "自動坦克減傷", "群體", "AI：關閉", "AI：只走身位", "AI：完整移動", "AI：無法使用",
            "劍舞：自動", "劍舞：90", "遠離投盾", "遠離聖靈", "遠離空鳴拳",
            "安魂祈禱", "絕對統治", "爆發藥", "未習得團減",
        };
        foreach (var job in XaiverRoleLab.Jobs)
        {
            var registry = new XaiverJobCombatControls(floatingOverlay: true) { row = job.Row };
            uint[] previousBurst = [];
            string? previousMitigation = null;
            for (uint level = 1; level <= 100; level++)
            {
                var burst = XaiverSixtySecondBurst.DisplayRows(job.Row, level);
                var mitigation = XaiverPartyMitigationDisplay.Label(job.Row, level, UiZhTw.Label);
                captions.Add(mitigation);
                if (level is 1 or 40 or 70 or 74 or 94 or 100 ||
                    !burst.SequenceEqual(previousBurst) || mitigation != previousMitigation)
                {
                    registry.builtForBurstLevel = level;
                    registry.BuildButtons(describeOnly: true);
                    foreach (var button in registry.buttons)
                        if (button.Label.Length > 0) captions.Add(button.Label);
                }
                previousBurst = burst;
                previousMitigation = mitigation;
            }
            // Only split jobs display each mitigation by its individual name.
            // Non-rendered members must not shrink every job's button captions.
            if (XaiverPartyMitigationPolicy.SplitSupported(job.Row))
                foreach (var action in XaiverPartyMitigationPolicy.Actions(job.Row))
                    captions.Add(UiZhTw.Label(action.Name));
        }
        return captions.Select(XaiverJobCombatWindowFit.OverlayCaption).Distinct(StringComparer.Ordinal).ToArray();
    }

    private float CommonCaptionWidth(float em)
    {
        var font = ImGui.GetFont().GetHashCode();
        if (font != commonCaptionFont || em != commonCaptionEm || commonCaptionWidth <= 0)
        {
            commonCaptionFont = font;
            commonCaptionEm = em;
            commonCaptionWidth = commonCaptions.Value.Max(caption => ImGui.CalcTextSize(caption).X);
        }
        return commonCaptionWidth;
    }
    private readonly List<XaiverTimelineJobControls.Descriptor> timelineOptions = new();

    internal static IReadOnlyList<XaiverTimelineJobControls.Descriptor> DescribeForTimeline(uint job)
    {
        var registry = new XaiverJobCombatControls(floatingOverlay: true) { row = job };
        registry.BuildButtons(describeOnly: true);
        return registry.timelineOptions.AsReadOnly();
    }
    private int positionalGroupStart = -1;
    private static readonly uint[] RobotRows = [2864, 16501];

    internal int ButtonCount => buttons.Count +
        (positionalGroupStart < 0 ? 0 : (Columns - positionalGroupStart % Columns) % Columns);

    internal void Prepare(uint job)
    {
        row = job;
        pvp = Plugin.ClientState.IsPvP;
        supported = XaiverJobCombatOptions.Supported(row);
        var level = BurstLevel(row);
        if (builtForJob != row || builtForBurstLevel != level)
        {
            builtForBurstLevel = level;
            BuildButtons();
        }
    }

    internal float WidestLabel()
    {
        var widest = 0f;
        foreach (var button in buttons)
            widest = MathF.Max(widest, ImGui.CalcTextSize(button.Label == "AI" ? "AI：只走身位" : button.Label == "AI身位" ? "AI身位：只走身位" : button.Label).X);
        return widest;
    }

    private bool PendingArea(CombatAutoRotation runtime) =>
        runtime.ActiveJob == row && runtime.PendingAreaMode is not null;

    private string? AvailabilityNotice => pvp ? "PvP 區域不套用或更改 PvE 戰鬥選項。" :
        row == 0 || XaiverRoleLab.Find(row).Row != row ? "登入並切換至支援的戰鬥職業。" : null;
    private const string AreaNotice = "群體模式將在目前技能序列結束後套用。";

    private IEnumerable<(string Text, bool Dim, bool SingleLine, XaiverPositionalNeed Side)> FooterText(CombatAutoRotation runtime, Configuration config, bool overlay)
    {
        if (overlay && !pvp)
        {
            var flags = config.MeleeQuickOptionsFor(row);
            if (Plugin.WantsPositionalForecast(row))
            {
                var (hint, side) = PositionalHint(runtime);
                yield return (hint ?? "技能身位：暫無提示", hint is null, true, side);
            }
            if (row == Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId && flags.Has(XaiverMeleeQuickOption.BossModPosition))
            {
                var status = Plugin.BossModPositionStatus;
                var direction = Plugin.BossModPositionDirection;
                var badge = direction switch
                {
                    XaiverPositionalNeed.Flank => "【側面】",
                    XaiverPositionalNeed.Rear => "【背面】",
                    _ => "",
                };
                yield return ($"AI：{badge}{status}", false, true, direction);
            }
        }
        if (AvailabilityNotice is { } notice) yield return (notice, true, false, XaiverPositionalNeed.None);
        if (PendingArea(runtime)) yield return (AreaNotice, true, false, XaiverPositionalNeed.None);
    }

    private static float FooterWrapWidth()
    {
        var style = ImGui.GetStyle();
        return MathF.Max(110, XaiverJobCombatWindowFit.CompactWidth * ImGuiHelpers.GlobalScale -
            2 * style.WindowPadding.X - style.ScrollbarSize);
    }

    internal int FooterLines(CombatAutoRotation runtime, Configuration config)
    {
        var count = 0;
        foreach (var _ in FooterText(runtime, config, overlay: true)) count++;
        return count;
    }

    internal float FooterWidth(CombatAutoRotation runtime, Configuration config)
    {
        var width = 0f;
        var wrap = FooterWrapWidth();
        foreach (var footer in FooterText(runtime, config, overlay: true))
            width = MathF.Max(width, ImGui.CalcTextSize(footer.Text, false, footer.SingleLine ? -1f : wrap).X);
        return width;
    }

    internal float FooterHeight(CombatAutoRotation runtime, Configuration config)
    {
        var height = 0f;
        var wrap = FooterWrapWidth();
        var gap = ImGui.GetStyle().ItemSpacing.Y;
        foreach (var footer in FooterText(runtime, config, overlay: true))
            height += ImGui.CalcTextSize(footer.Text, false, footer.SingleLine ? -1f : wrap).Y + gap;
        return height;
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
        frameLabels.Clear();
        if (ImGui.BeginTable("##XaiverJobCombatQuickOptions", columns, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                for (var i = 0; i < buttons.Count; i++)
                {
                    if (columns == Columns && i == positionalGroupStart && i % Columns != 0)
                        ImGui.TableNextRow();
                    buttons[i].Render();
                }
            }
            finally { ImGui.EndTable(); }
            if (!asCheckboxes) DrawUniformButtonLabels();
        }
        if (options != original) configuration.SetCombatOptionsFor(row, options);
        if (!asCheckboxes) ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + FooterWrapWidth());
        try
        {
            foreach (var footer in FooterText(runtime, configuration, overlay: !asCheckboxes))
            {
                if (footer.SingleLine)
                {
                    ImGui.PushTextWrapPos(-1f);
                    try
                    {
                        if (footer.Dim) ImGui.TextDisabled(footer.Text);
                        else if (footer.Side != XaiverPositionalNeed.None)
                        {
                            var ink = footer.Side == XaiverPositionalNeed.Flank
                                ? new Vector4(.20f, .90f, 1f, 1f) : new Vector4(1f, .74f, .31f, 1f);
                            var origin = ImGui.GetCursorScreenPos();
                            var size = ImGui.CalcTextSize(footer.Text);
                            ImGui.GetWindowDrawList().AddRectFilled(origin - new Vector2(2, 0),
                                origin + size + new Vector2(2, 0), ImGui.GetColorU32(new Vector4(.055f, .075f, .11f, .96f)), 3f);
                            ImGui.PushStyleColor(ImGuiCol.Text, ink);
                            try { ImGui.TextUnformatted(footer.Text); } finally { ImGui.PopStyleColor(); }
                        }
                        else ImGui.TextUnformatted(footer.Text);
                    }
                    finally { ImGui.PopTextWrapPos(); }
                }
                else if (footer.Dim) ImGui.TextDisabled(footer.Text);
                else ImGui.TextUnformatted(footer.Text);
            }
        }
        finally { if (!asCheckboxes) ImGui.PopTextWrapPos(); }
    }

    private void BuildButtons(bool describeOnly = false)
    {
        builtForJob = row;
        buttons.Clear();
        timelineOptions.Clear();
        positionalGroupStart = -1;
        // Use the existing synced-level refresh; timeline/settings descriptions remain stable.
        var monkRangedLabel = floatingOverlay && !describeOnly && builtForBurstLevel is >= 40 and < 74
            ? "遠離空鳴拳" : "遠離萬象鬥氣圈";
        AddOption(XaiverJobCombatOption.HoldBurst, "120爆發", describeOnly ? "" : BurstTooltip(row));
        AddOption(XaiverJobCombatOption.AllowInterrupt, "打斷", XaiverJobCombatOptions.UsesLegSweep(row)
            ? "近戰使用掃腿。只在可安全插技時，嘗試暈眩可打斷讀條的非首領敵人；已有暈眩免疫時不使用。"
            : "對目前正在讀條且可打斷的敵人使用職業打斷技能。");
        // Tanks do not learn Second Wind. Keep the option catalog for other jobs and general settings.
        if (!XaiverTankDefensePolicy.Supported(row) || !floatingOverlay)
            AddOption(XaiverJobCombatOption.AllowSelfProtection, "內丹", $"只在自身生命值不高於 {XaiverJobCombatOptions.LowHpPercent}% 且可安全插技時使用內丹。");
        // The existing No60 strategy is displayed positively in the first cell of row two.
        // Retain the historical negative timeline descriptor so already-authored timeline
        // nodes keep their meaning, and retain the per-job stored No60 bit unchanged.
        if (row is Monk or Dragoon or Ninja)
        {
            // Read individual preference status at render time, not only when switching jobs.
            Describe(XaiverMeleeQuickOption.No60, "不打60", cfg => cfg.MeleeQuickOptionsFor(row));
            if (!floatingOverlay || XaiverSixtySecondBurst.DisplayRows(row, builtForBurstLevel).Length>0)
                Add("60爆發", () => DrawMeleeOption(XaiverMeleeQuickOption.No60, "60爆發", SixtyTooltip(row), invert: true));
        }
        // Every supported PvE job gets the same persisted automatic-area permission switch.
        if (XaiverRoleLab.Find(row).Row != 0)
            Add("單體／群體", DrawArea);
        if (XaiverSixtySecondBurst.Supports(row) && !XaiverSixtySecondBurst.UsesLegacyMeleeFlag(row))
        {
            if (!floatingOverlay || XaiverTankBurstPreparation.SupportsSixtySecondAlignment(row) ||
                XaiverSixtySecondBurst.DisplayRows(row, builtForBurstLevel).Length>0)
                Add("60爆發", DrawTankAlignment60);
            timelineOptions.Add(new("tank-align-60", "60爆發", ReadSaved: cfg => cfg.TankAlign60For(row)));
        }
        // Three-column tank overlay: row 2 = 60 / stance / ranged;
        // row 3 = personal mitigation / Reprisal / party mitigation.
        // Medicine and invulnerability remain first on row 4.
        if (floatingOverlay)
        {
            AddTankDefenseControls();
            if (XaiverTankDefensePolicy.Supported(row)) { AddTankThirdRow(); AddEmergencyInvulnerabilityControl(); }
        }
        if (row == Paladin)
        {
            AddSkills("戰逃反應", "允許循環使用戰逃反應，保留既有爆發與插技限制。", 20);
            AddSkills("絕對統治", "允許安魂祈禱／絕對統治；停用時也不會自動送出由這一技能家族接續的榮耀之劍。", 7383, 36921);
            if (floatingOverlay && !describeOnly)
            {
                // User-requested linked row 5: leave row 4 column 3 empty.
                // Existing descriptors above are the sole saved-setting/timeline registrations.
                var magicLabel = UiZhTw.Label(XaiverPaladinBurstOverlay.Label(true, builtForBurstLevel));
                XaiverPaladinBurstOverlay.Place(buttons, () => ("", () => ImGui.TableNextColumn()),
                    ("戰逃反應", () => DrawPaladinBurstSubcontrol(false)),
                    (magicLabel, () => DrawPaladinBurstSubcontrol(true)));
            }
            if (!floatingOverlay) AddPaladin(XaiverPaladinRangedOptions.ShieldLob, "遠離投盾", "投盾作為遠距離備援，啟用時關閉「遠離聖靈」。仍須是已交戰且在範圍內的目標。");
            if (!floatingOverlay) AddPaladin(XaiverPaladinRangedOptions.HolySpirit, "遠離聖靈", "優先以聖靈遠距離備援；移動需詠唱或聖靈不可用時，若投盾合法則備援投盾。不影響正常循環。");
        }
        else if (row == Warrior)
        {
            if (!floatingOverlay) AddSkills("遠離飛斧", "允許離開近戰範圍時以飛斧填補空檔，不會自動開怪。", 46);
            AddSkills("動亂", "允許循環使用單體插技動亂，不影響群體技群山隆起。", 7387);
            AddSkills("盡毀", "允許使用已由手動蠻荒崩裂取得的盡毀；不會代用位移技。", 36925);
            AddSkills("裂石飛環", "允許循環使用裂石飛環，不停用低等級的原初之魂或獨立的狂魂。", 3549);
            AddSkills("解放", "允許狂暴／原初的解放；停用時也不自動送出由此技能家族接續的原初的怒震。", 38, 7389);
            AddSkills("戰嚎", "允許在既有資源、充能與插技條件下使用戰嚎。", 52);
        }
        else if (row == DarkKnight)
        {
            Add("預留3000MP", DrawDarkKnightReserve);
            Add("傾瀉資源", DrawDarkKnightDump);
            if (!floatingOverlay) AddSkills("遠離傷殘", "允許傷殘作為遠距離備援。", 3624);
            AddSkills("血濺", "允許血濺及其已就緒的單體變招。", 7392);
            AddSkills("吸血深淵", "允許在既有群體及插技條件下使用吸血深淵。", 3641);
            AddSkills("寂滅", "允許寂滅及其已就緒的群體變招；不會略過目標數限制。", 7391);
            AddSkills("掠影示現", "允許在既有爆發與插技條件下使用掠影示現。", 16472);
            AddSkills("掠影的蔑視", "允許使用已取得觸發的掠影的蔑視。", 36932);
            AddSkills("嗜血／血亂", "允許嗜血及其高等級替代技能血亂，不影響已經存在的增益。", 3625, 7390);
            AddSkills("暗黑波動", "允許使用暗黑波動／暗影波動，保留魔力與既有目標檢查。", 16466, 16469);
            AddSkills("暗黑鋒", "允許使用暗黑鋒／暗影鋒，保留魔力與既有目標檢查。", 16467, 16470);
            AddSkills("暗影使者", "允許在既有暗黑狀態、充能和插技條件下使用暗影使者。", 25757);
            AddSkills("精雕怒斬", "允許循環在近身時使用精雕怒斬。", 3643);
            AddSkills("腐穢大地", "允許循環鋪設腐穢大地，不影響已存在的地面效果。", 3639);
            AddSkills("腐穢黑暗", "允許在既有腐穢大地與插技條件下使用腐穢黑暗。", 25755);
        }
        else if (row == Gunbreaker)
        {
            // Main control and general job settings still expose manual stop.
            // No Mercy and Bloodfest are grouped into 60 burst on the floating grid.
            if (!floatingOverlay) Add("停手", DrawGunbreakerStop);
            AddSkills("無情", "允許循環使用無情，仍保留彈藥及插技條件。", 16138);
            AddSkills("血壤", "允許循環使用血壤。停用不會取消已取得的崛起之心。", 16164);
            AddGunbreaker(XaiverGunbreakerQuickOption.PreferReign, "先打血壤連",
                "崛起之心已就緒時，在爆發窗優先開啟血壤連段；不打斷已開始的連段，也不蓋掉快過期的技能。");
            AddGunbreaker(XaiverGunbreakerQuickOption.DelayBloodfest, "延後血壤",
                "無情即將可用時，短暫保留血壤等進爆發；無情開啟後即解除等待。");
            AddGunbreaker(XaiverGunbreakerQuickOption.SpendCartridges, "傾瀉資源",
                "離下次無情超過五秒時，可以提早使用彈藥；不影響倍攻留彈。");
            if (!floatingOverlay) AddSkills("遠離閃雷彈", "近戰打不到時允許以閃雷彈填補空檔；只攻擊已交戰且在範圍內的目標。", 16143);

        }
        else if (XaiverDispelPolicy.Healer(row))
        {
            Add("自動驅散", DrawEsuna);
            if (row == 28)
                Add("自動融光解除", DrawScholarUnionRelease);
            if (row == 28)
                Add("自動召喚仙女", DrawScholarAutoSummon);
        }
        else if (row == Machinist)
        {
            AddPreference(XaiverMachinistQuickOption.PreferSaw, "先打飛鋸", "開場第一個 GCD 優先施放迴轉飛鋸；未就緒時照原起手。戰鬥中仍保護即將到期的技能及爆發窗口。");
            AddSkills("機器人", "允許自動部署車式浮空砲塔及自走人偶后。", RobotRows);
            AddPreference(XaiverMachinistQuickOption.QuickBurst, "快速爆發", "搭配技能已就緒時，允許在較早且仍可安全插技的窗口上野火。");
            AddSkills("槍管加熱", "允許使用槍管加熱。若停用此技能家族，其變招也無法自動使用。", 7414);
            AddSkills("全金屬爆發", "單獨允許或停用全金屬爆發變招，不會停用槍管加熱。", 36982);
            AddPreference(XaiverMachinistQuickOption.AutoMitigation, "自動減傷", "自身血量不高於 50% 且有安全插技時使用策動；不覆蓋策動、行吟或防守之桑巴。");
            AddPreference(XaiverMachinistQuickOption.WildfirePriority, "野火優先", "保留插技窗口給野火，不先送出可延後的機器人或充能傷害技；不略過防溢出與爆發搭配。");
            AddPreference(XaiverMachinistQuickOption.BurstMedicine, "爆發藥", "120爆發同時啟用、野火與超荷實際配對且前插技足夠時用藥；右鍵可選首次或第二次爆發。");
            AddPreference(XaiverMachinistQuickOption.SaveResources, "存資源", "已知爆發在 24 秒內時，無溢出風險才多保留熱量及電量；與傾瀉資源互斥。");
            AddPreference(XaiverMachinistQuickOption.SpendResources, "傾瀉資源", "離下次爆發較遠時優先消耗電量及接近滿額的熱量。");
            AddSkills("野火", "允許循環使用野火；仍受 120 爆發和技能條件限制。", 2878);
            AddSkills("超荷", "允許循環使用超荷；保留武器技冷卻與插技檢查。", 17209);
            AddSkills("整備", "允許循環使用整備。", 2876);
        }
        else if (row == Bard)
        {
            AddSkills("九天連箭", "允許循環使用九天連箭。", 3558);
            AddBard(XaiverBardQuickOption.AutoMinne, "大地神", "隊伍中附近有存活成員血量不高於 50% 時，允許使用大地神的抒情戀歌。");
            AddBard(XaiverBardQuickOption.AlignMinuet, "對齊旅神", "旅神將轉好時短暫等待以維持既有歌軸。");
            AddBard(XaiverBardQuickOption.AutoPaean, "自動驅散", "只針對遊戲已標示可驅散的自身或隊友狀態。");
            AddSkills("側風誘導箭", "允許使用側風誘導箭。", 3562);
            AddSkills("絕峰箭", "允許使用絕峰箭及爆破箭。", 16496, 25784);
            AddSkills("唱歌", "允許三首歌曲；關閉不會中斷已在播放的歌曲。", 3559, 114, 116);
            AddBard(XaiverBardQuickOption.ClearHawksEye, "清空鷹眼", "提高已就緒鷹眼變招的優先度，不犧牲即將到期的效果。");
            AddBard(XaiverBardQuickOption.PoolHeartbreak, "存碎心箭", "安全時保留碎心箭充能；接近上限仍先消耗。");
            AddBard(XaiverBardQuickOption.HoldPersonalBurst, "爆發", "允許猛者強擊、紛亂箭等個人爆發。", invert: true);
            AddBard(XaiverBardQuickOption.BurstMedicine, "爆發藥", "120爆發開啟且原生戰鬥之聲已被選中、完整合法前插技足夠才用藥；右鍵可選首次或第二次爆發。");
            AddSkills("DOT", "允許詩人的持續傷害技能及伶牙利齒。", 100, 113, 7406, 7407, 3560);
        }
        else if (row == Dancer)
        {
            AddDancer(XaiverDancerQuickOption.NoStandard, "不打小舞", "不開始小舞或使用完成動作替代招；已開始的舞步會完成。");
            AddDancer(XaiverDancerQuickOption.NoFlourish, "不打百花", "不主動使用百花爭艷。");
            AddDancer(XaiverDancerQuickOption.NoFanDance, "不打扇子", "不主動使用四種扇舞。");
            AddDancer(XaiverDancerQuickOption.PreferTechnical, "先打大舞", "大舞就緒時優先，不先刷新小舞。");
            // Preserve the old flag/descriptor for imported timelines, but the ordinary
            // offensive area lane now follows the common switch without a dancer-only bypass.
            Describe(XaiverDancerQuickOption.MultiTarget, "舊多目標（改用共用群體功能）", cfg => cfg.DancerQuickOptions);
            AddDancer(XaiverDancerQuickOption.Opener, "啟用起手", "只在開戰初段優先準備舞步，復活不重打起手。");
            Add("劍舞門檻", DrawDancerSaberThreshold);
            AddDancer(XaiverDancerQuickOption.SpendResources, "傾瀉資源", "更積極使用羽毛和幻扇量譜，仍保護舞步與插技。");
            AddDancer(XaiverDancerQuickOption.ForceTechnical, "強制大舞", "條件符合時優先大舞，不跳過冷卻、距離或 120 爆發總開關。");
            AddDancer(XaiverDancerQuickOption.ForceStandard, "強制小舞", "條件符合時提高小舞優先度。");
            AddDancer(XaiverDancerQuickOption.ForceStandardFinish, "強制小舞和打出", "優先已就緒的完成動作，否則依原生步序完成小舞。");
        }
        else if (row == Summoner)
        {
            AddSummoner(XaiverSummonerQuickOption.NoPrimals, "不打三神", "不主動開始三神，保留已開始的可用後續。");
            AddSummoner(XaiverSummonerQuickOption.PreferIfritCast, "火神優先讀條", "適合讀條時優先使用火神的讀條技能。");
            AddSummoner(XaiverSummonerQuickOption.NoDemi, "龍神召喚", "允許循環使用當前的大召喚形態。", invert: true);
            AddSummoner(XaiverSummonerQuickOption.PreferTitan, "優先土神", "土神可用時優先召喚；三神優先選項互斥。");
            AddSummoner(XaiverSummonerQuickOption.PreferIfrit, "優先火神", "火神可用時優先召喚；三神優先選項互斥。");
            AddSummoner(XaiverSummonerQuickOption.PreferGaruda, "優先風神", "風神可用時優先召喚；三神優先選項互斥。");
            AddSummoner(XaiverSummonerQuickOption.SwiftIfrit, "即刻火神", "有可用讀條時，允許以即刻詠唱處理火神。");
            AddSummoner(XaiverSummonerQuickOption.SwiftSlipstream, "即刻風圈", "允許以即刻詠唱處理風神的風圈。");
            AddSummoner(XaiverSummonerQuickOption.FastPrimals, "快打三神", "可安全進入下一個三神階段時縮短等待。");
            AddSummoner(XaiverSummonerQuickOption.NoAetherflow, "豆子", "允許獲得及消耗以太超流；不限制已觸發的毀蕩。", invert: true);
            AddSummoner(XaiverSummonerQuickOption.NoCrimsonGapCloser, "禁用突進", "不要主動使用深紅旋風突進，不會修改遊戲原生位移。");
            AddSummoner(XaiverSummonerQuickOption.SpendResources, "傾瀉資源", "提高可用資源的消耗優先度。");
            AddSummoner(XaiverSummonerQuickOption.CrimsonCyclone, "深紅旋風", "允許原生深紅旋風突進，仍受合法目標、距離及禁止位移設定限制。");
            AddSummoner(XaiverSummonerQuickOption.NoCarbuncle, "自動召喚寶石獸", "戰鬥循環中確認自己的寶石獸缺失、且不在召喚替換階段才補召；不打斷詠唱，停用不影響手動召喚。", invert: true);
        }
        else if (row == RedMage)
        {
            AddRedMage(XaiverRedMageQuickOption.NoFleche, "飛刺反擊", "允許飛刺及六分反擊。", invert: true);
            AddRedMage(XaiverRedMageQuickOption.NoMelee, "不打魔連擊", "不開始魔法劍連段，已開始的連段仍會完成。");
            AddRedMage(XaiverRedMageQuickOption.Swiftcast, "即刻詠唱", "沒有其他瞬發來源時，允許使用即刻詠唱。");
            AddRedMage(XaiverRedMageQuickOption.Opener, "啟用起手", "只在開戰初段優先使用可行的瞬發準備，不改動時間軸。");
            AddRedMage(XaiverRedMageQuickOption.NoAcceleration, "促進", "允許使用促進。", invert: true);
            AddRedMage(XaiverRedMageQuickOption.SpendResources, "傾瀉資源", "資源足夠時提高魔法劍連段的優先度。");
            AddRedMage(XaiverRedMageQuickOption.Engagement, "交劍（保留一次移轉）", "預設關閉。兩技共用充能皆確認有兩次、三米內合法插技才使用交劍；保留一次移轉，不自動位移。");
            AddRedMage(XaiverRedMageQuickOption.Corps, "短兵相接", "允許原生突進；仍受冷卻、距離及安全插技限制。");
        }
        else if (row == Pictomancer)
        {
            AddPct(XaiverPictomancerQuickOption.PaintDuringDowntime, "上天畫畫", "戰鬥中，已交戰的原目標短暫不可選取時，補畫未完成的畫布；不移動或選敵。");
            AddPct(XaiverPictomancerQuickOption.NoSubtractive, "不打減色", "不開始減色，已開始的色彩循環保留。");
            AddSkills("風景畫", "允許風景彩繪。", 34691, 34669);
            AddPct(XaiverPictomancerQuickOption.ImmediateLandscape, "立即風景畫", "可安全讀條時提高風景彩繪優先度。");
            AddPct(XaiverPictomancerQuickOption.ImmediateCreature, "立即動物畫", "可安全讀條時提高動物彩繪優先度。");
            AddPct(XaiverPictomancerQuickOption.ImmediateWeapon, "立即武器畫", "可安全讀條時提高武器彩繪優先度。");
            AddSkills("動物構想", "允許動物構想及其變招。", 35347, 34670, 34671, 34672, 34673);
            AddSkills("動物畫", "允許動物彩繪及其變招。", 34689, 34664, 34665, 34666, 34667);
            AddSkills("動物砲", "允許兩種生物肖像技能。", 34676, 34677);
            AddPct(XaiverPictomancerQuickOption.SwiftLandscape, "即刻風景畫", "用已確認可使用的即刻詠唱處理風景彩繪。");
            AddPct(XaiverPictomancerQuickOption.Opener, "啟用起手", "開戰初段優先準備爆發，不影響時間軸。");
            AddPct(XaiverPictomancerQuickOption.QuickHammer, "快打錘子", "已觸發重錘連段時提高優先度。");
            AddSkills("武器畫", "允許武器彩繪。", 34690, 34668);
            AddSkills("星空構想", "允許已就緒的星空構想，仍受 120 爆發限制。", 34675);
            AddSkills("重錘構想", "允許重錘構想。", 34674);
            AddPct(XaiverPictomancerQuickOption.SpendResources, "傾瀉資源", "偏好消耗可用資源。");
            AddPct(XaiverPictomancerQuickOption.SpendPalette, "傾瀉減色", "提高使用減色的優先度。");
            AddPct(XaiverPictomancerQuickOption.SpendPaint, "傾瀉彩繪", "提高消耗可用顏料的優先度。");
        }
        else if (row == Viper)
        {
            AddViper(XaiverViperQuickOption.NoSnap, "遠離飛蛇之牙", "允許離開近戰範圍時使用飛蛇之牙。", invert: true);
            AddViper(XaiverViperQuickOption.NoFury, "飛蛇之尾", "允許消耗蛇尾資源使用飛蛇之尾。", invert: true);
            if (!floatingOverlay)
                AddViper(XaiverViperQuickOption.Opener, "啟用起手", "只在本場戰鬥開場短時間提高起手優先度。");
            else
            {
                Describe(XaiverViperQuickOption.Opener, "啟用起手", cfg => cfg.ViperQuickOptions);
                // Keep every other Viper cell, including the party-mitigation row, in place.
                if (!describeOnly) Add("", () => ImGui.TableNextColumn());
            }
            AddViper(XaiverViperQuickOption.SpendResources, "傾瀉資源", "提高就緒資源的消耗優先度，保留已開始的技能序列。");
            AddViper(XaiverViperQuickOption.NoReawaken, "祖靈降臨", "允許開始祖靈降臨。", invert: true);
            AddViper(XaiverViperQuickOption.NoIre, "蛇靈氣", "允許使用蛇靈氣，仍避免資源溢出。", invert: true);
            AddViper(XaiverViperQuickOption.NoVice, "強碎靈蛇", "允許開始強碎靈蛇的單體或群體路線。", invert: true);
        }
        else if (row == Samurai)
        {
            AddSamurai(XaiverSamuraiQuickOption.ImmediateRepeat, "立即回返", "已觀測到可施放的回返形態時，先打波切回返，再打其他回返。");
            AddSkills("閃影紅蓮", "允許必殺劍・閃影及紅蓮；循環依單體／群體選擇。", 16481, 7496);
            AddSamurai(XaiverSamuraiQuickOption.DelayShoha, "延後照破", "意氣衝天快好時預設保留照破 4 秒；開啟後延長至 6 秒。停用意氣衝天或關閉 120 爆發時不保留。");
            AddSamurai(XaiverSamuraiQuickOption.DelayRepeat, "延遲回返", "回返剩餘時間充足時，可先打即將到期、且不會重複拿閃的連段尾刀。彼岸花不會插在回返前。");
            AddSkills("彼岸花", "允許循環維持彼岸花。", 7489);
            AddSkills("明鏡止水", "允許循環使用明鏡止水。", 7499);
            AddSamurai(XaiverSamuraiQuickOption.SpendResources, "傾瀉資源", "合法插技窗口內優先消耗接近上限的劍氣，仍預留殘心所需資源。");
            AddSkills("殘心", "允許使用已觸發的殘心。", 36964);
            AddSkills("奧義斬浪", "允許奧義斬浪及其對應回返形態。", 25781);
            AddSamurai(XaiverSamuraiQuickOption.BufferCombo, "強制墊刀", "連段即將到期且不會覆蓋已有的閃時，先完成該段；不打斷回返或瀕臨到期的奧義。");
            AddSkills("照破", "允許使用照破。", 16487);
            AddSkills("震天", "允許必殺劍・震天。自動施放前至少 35 劍氣，扣除 25 點後保留至少 10 點；仍優先預留殘心。", 7490);
            AddSkills("遠離燕飛", "允許離開近戰距離時使用燕飛，仍保護待回返技能。", 7486);
        }

        else if (row == Ninja)
        {
            AddMelee(XaiverMeleeQuickOption.Bunshin, "分身之術", "允許循環使用分身之術。");
            AddMelee(XaiverMeleeQuickOption.Suiton, "水遁", "允許循環以水遁或對應群體忍術準備爆發。");
            if (!floatingOverlay)
                AddMelee(XaiverMeleeQuickOption.Opener, "起手準備", "開戰初始可優先為第一個爆發窗口準備水遁；不更改自訂時間軸。");
            AddMelee(XaiverMeleeQuickOption.NoOvercap, "忍術防溢出", "在已確認忍術充能將滿時提高消耗優先度。");
            AddMelee(XaiverMeleeQuickOption.Ranged, "遠離飛刀", "近戰距離外允許飛刀補空檔，保留忍術與目標安全檢查。");
            AddMelee(XaiverMeleeQuickOption.Spend, "傾瀉資源", "允許提早消耗忍術與忍氣，不等待爆發才消耗。");
            AddMelee(XaiverMeleeQuickOption.Align120, "鎌鼬對齊120", "短暫保留殘影鎌鼬以對齊已知冷卻，不讓即將到期的觸發逾時。");
        }
        else if (row == Reaper)
        {
            AddMelee(XaiverMeleeQuickOption.Hook, "遠離勾刃", "允許近戰距離外使用已可瞬發的勾刃。");
            AddMelee(XaiverMeleeQuickOption.SoulsowReset, "自動播魂種", "在戰鬥外，自己身上沒有「播魂種」效果時補上。不開怪、不使用收穫月、不重新啟動循環。");
            AddMelee(XaiverMeleeQuickOption.HarvestMoon, "遠離收穫月", "允許使用已儲存的收穫月作為遠距填充。");
            AddMelee(XaiverMeleeQuickOption.SoulSlice, UiZhTw.Label("Soul Slice"), "允許使用靈魂切片／靈魂鐮刀來產生靈魂。");
            AddMelee(XaiverMeleeQuickOption.Ranged, "遠離勾刃・讀條", "遠離目標時，站定且可安全施法才允許讀條勾刃（Harpe）。");
            AddMelee(XaiverMeleeQuickOption.Enshroud, UiZhTw.Label("Enshroud"), "允許使用夜遊魂衣；不取消已開始的夜遊魂衣後續技能。");
            AddMelee(XaiverMeleeQuickOption.Spend, "傾瀉資源", "允許提前傾瀉可用量譜；仍保留技能安全判定。");
            AddMelee(XaiverMeleeQuickOption.ReaperFiller, UiZhTw.Label("Blood Stalk"), "允許隱匿揮割／束縛揮割及已變化的絞決爪、縊殺爪。");
            AddMelee(XaiverMeleeQuickOption.Gluttony, "暴食", "允許主動使用暴食，不取消已變化的附體技能。");
            AddMelee(XaiverMeleeQuickOption.Dot, $"{UiZhTw.Label("Shadow of Death")}／{UiZhTw.Label("Whorl of Death")}", "使用死亡之影／死亡之渦維持目標易傷效果，不是持續傷害。");
        }
        else if (row == Dragoon)
        {
            AddMelee(XaiverMeleeQuickOption.DualDot, "雙目標櫻花", "附近恰有兩個交戰目標時優先補目前目標的櫻花連段；不會自行換目標。");
            AddMelee(XaiverMeleeQuickOption.Drakesbane, "天龍點睛", "允許在已確認的連段末尾使用天龍點睛。");
            AddMelee(XaiverMeleeQuickOption.Straight, "只打直刺連", "優先採用直刺連；與只打櫻花連互斥。");
            AddMelee(XaiverMeleeQuickOption.Blossom, "只打櫻花連", "優先採用櫻花連；與只打直刺連互斥。");
            AddMelee(XaiverMeleeQuickOption.Dragonfire, "龍炎衝", "允許在接戰的近戰距離內使用龍炎衝，仍保留動畫鎖與位移開關。");
            if (!floatingOverlay)
                AddMelee(XaiverMeleeQuickOption.Opener, "起手準備", "允許先準備連段增益再啟動開場爆發。");
            AddMelee(XaiverMeleeQuickOption.Stardiver, "墜星衝", "允許在近戰距離內使用已就緒的墜星衝。");
            AddMelee(XaiverMeleeQuickOption.Piercing, "遠離貫穿尖", "允許在近戰距離外以貫穿尖填補空檔。");
            AddMelee(XaiverMeleeQuickOption.NoDash, "禁用位移", "禁止循環主動發出帶位移的跳躍動作。");
            AddMelee(XaiverMeleeQuickOption.HighJump, "高跳", "允許跳躍／高跳技能家族及相應後續。");
            AddMelee(XaiverMeleeQuickOption.Align120, "對齊爆發", "戰鬥連禱即將就緒時，短暫等待再開可對齊的爆發技能。");
        }
        else if (row == Monk)
        {
            AddMelee(XaiverMeleeQuickOption.FormShift, "自動演武", "脫戰選到有效敵方目標且未持有無形身形時，可對自己使用演武；主循環關閉也可備戰，不開怪。");
            AddMelee(XaiverMeleeQuickOption.MonkRangedChakra, monkRangedLabel, "離開近戰且10米內，40–73級空鳴拳／74級起萬象鬥氣圈可合法補空檔；未習得技能不使用。單敵須確認沒有其他可能被波及的敵人；一般群攻仍需三敵，不會位移。");
            AddMelee(XaiverMeleeQuickOption.NoMeditation, "自動補鬥氣", "脫戰時自動補至五層，主循環關閉也可備戰；戰鬥中離敵且沒有可用遠距攻擊才補。尊重倒數、技能開關與原生冷卻。", invert: true);
            AddMelee(XaiverMeleeQuickOption.NoBalance, "不打震腳", "不主動使用震腳，保留已觀測的狀態。");
            AddMelee(XaiverMeleeQuickOption.Blitz, "必殺技", "允許使用已就緒的必殺技。");
            AddMelee(XaiverMeleeQuickOption.DelayReply, "延後絕空拳", "近身時保留至接近到期；離遠時仍可維持出手。");
            AddMelee(XaiverMeleeQuickOption.Spend, "傾瀉資源", "只有已滿且可合法插技時，提高鬥氣技能優先度。");
            AddMelee(XaiverMeleeQuickOption.WindAlign, "疾風對齊120", "義結金蘭即將就緒時短暫保留疾風極意。");
            AddMelee(XaiverMeleeQuickOption.Align120, "對齊爆發", "義結金蘭即將就緒時短暫保留紅蓮極意。");
            AddMelee(XaiverMeleeQuickOption.Solar, "震腳打陽", "在可用的武技形態內偏好練出陽之鬥氣，與打陰互斥。");
            AddMelee(XaiverMeleeQuickOption.Lunar, "震腳打陰", "在可用的武技形態內偏好練出陰之鬥氣，與打陽互斥。");
            AddMelee(XaiverMeleeQuickOption.Pool, "存資源", "義結金蘭即將就緒且不會溢出時短暫保留鬥氣。");
        }

        if (!floatingOverlay)
        {
            AddTankDefenseControls();
            if (XaiverTankDefensePolicy.Supported(row)) { Add("自動雪仇", DrawAutoReprisal); AddEmergencyInvulnerabilityControl(); }
        }

        var primaryPartyMitigationIndex = -1;
        XaiverPartyMitigationAction? secondaryPartyMitigation = null;
        if (XaiverPartyMitigationPolicy.Supported(row))
        {
            primaryPartyMitigationIndex=buttons.Count;
            if(XaiverPartyMitigationPolicy.SplitSupported(row))
            {
                var split=XaiverPartyMitigationPolicy.Actions(row);
                var primary=split[0];
                Add(UiZhTw.Label(primary.Name),()=>DrawSplitPartyMitigation(primary));
                secondaryPartyMitigation=split[1];
            }
            else Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawNonTankPartyMitigation);
        }

        if (XaiverRoleLab.Find(row).Role == "Melee")
        {
            if (floatingOverlay && !describeOnly)
            {
                // The common-cell arrangement may change the original index.
                // Track the existing renderer itself and swap only its final cell.
                var primaryRenderer=primaryPartyMitigationIndex>=0 ? buttons[primaryPartyMitigationIndex].Render : null;
                ArrangeMeleeSecondRow();
                if(primaryRenderer is not null)
                    XaiverPartyMitigationOverlayLayout.Place(row,buttons,buttons.FindIndex(x=>x.Render==primaryRenderer),()=>("",()=>ImGui.TableNextColumn()));
            }
            positionalGroupStart = buttons.Count;
            Add("真北", DrawAutomaticPositional);
            // Retain the old timeline key to label existing imported nodes. It is now display-only.
            Describe(XaiverMeleeQuickOption.Position, "身位提示（固定顯示）", _ => XaiverMeleeQuickOption.Position);
            // The former toggle's cell is intentionally empty in the quick overlay; keep AI in its old third column.
            if (floatingOverlay && !describeOnly) Add("", () => ImGui.TableNextColumn());
            AddMelee(XaiverMeleeQuickOption.BossModPosition, floatingOverlay ? "AI" : "AI身位",
                "啟用時使用已選的 BossMod 移動模式。只走身位時，走不到且真北可用才補真北。");
        }

        if (floatingOverlay && !describeOnly && !XaiverTankDefensePolicy.Supported(row) &&
            row is not (23 or 31) && XaiverMedicineEffects.For(row) is not null)
            AddObservedMedicine();

        if (floatingOverlay && !describeOnly && XaiverBurstMedicineChoice.JobProfiles.Contains(row) &&
            !XaiverBurstMedicineChoice.HasAutomaticTiming(row))
            Add("爆發藥", () => DrawButton("BurstMedicinePreview", "爆發藥", false, false,
                XaiverBurstMedicineChoice.AutomaticTimingBlockReason(row)));

        // Preserve all existing subsequent slots (including RDM burst medicine).
        // The second independent control takes the next unused cell.
        if(secondaryPartyMitigation is { } secondary)
            Add(UiZhTw.Label(secondary.Name),()=>DrawSplitPartyMitigation(secondary));
        if(floatingOverlay && !describeOnly && !XaiverMeleeCombatOverlayLayout.Supported(row))
            XaiverPartyMitigationOverlayLayout.Place(row,buttons,primaryPartyMitigationIndex,()=>("",()=>ImGui.TableNextColumn()));

        void ArrangeMeleeSecondRow()
        {
            // Move the existing actions; never duplicate a setting or invent an unavailable skill.
            var rangedLabel = row switch
            {
                Monk => monkRangedLabel,
                Dragoon => "遠離貫穿尖",
                Ninja => "遠離飛刀",
                Samurai => "遠離燕飛",
                Reaper => "遠離勾刃",
                Viper => "遠離飛蛇之牙",
                _ => "",
            };
            var cycle60 = Take("60爆發");
            var ranged = Take(rangedLabel);
            var area = Take("單體／群體");
            buttons.InsertRange(3, new[] { cycle60, ranged, area });
            XaiverMeleeCombatOverlayLayout.SwapCommonSlots(row,buttons);

            (string Label, Action Render) Take(string label)
            {
                var index = label.Length == 0 ? -1 : buttons.FindIndex(x => x.Label == label);
                if (index < 0) return ("", () => ImGui.TableNextColumn());
                var item = buttons[index];
                buttons.RemoveAt(index);
                return item;
            }
        }

        void Add(string label, Action action) => buttons.Add((label, action));

        void AddTankRangedControl()
        {
            switch (row)
            {
                case Paladin:
                    Describe(XaiverPaladinRangedOptions.ShieldLob, "遠離投盾", cfg => cfg.PaladinRangedOptions);
                    Describe(XaiverPaladinRangedOptions.HolySpirit, "遠離聖靈", cfg => cfg.PaladinRangedOptions);
                    Add("遠離聖靈", DrawPaladinRangedSwitch);
                    break;
                case Warrior:
                    AddSkills("遠離飛斧", "允許離開近戰範圍時以飛斧填補空檔，不會自動開怪。", 46);
                    break;
                case DarkKnight:
                    AddSkills("遠離傷殘", "允許傷殘作為遠距離備援。", 3624);
                    break;
                case Gunbreaker:
                    AddSkills("遠離閃雷彈", "近戰打不到時允許以閃雷彈填補空檔；只攻擊已交戰且在範圍內的目標。", 16143);
                    break;
            }
        }

        void AddTankThirdRow()
        {
            Add("自動雪仇", DrawAutoReprisal);
            Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawTankRaidwide);
            if (!describeOnly && XaiverMedicineEffects.For(row) is not null) AddObservedMedicine();
        }

        void AddObservedMedicine() =>
            Add("爆發藥", () =>
            {
                var enabled = XaiverMachinistMedicine.IsOverlayEnabled(row, configuration);
                if (!DrawButton("ObservedMedicine", "爆發藥", enabled, !pvp,
                    "120爆發同時啟用、原生爆發啟動技已選中且完整合法前插技足夠才用藥；右鍵可選首次或第二次爆發。")) return;
                configuration.ObservedMedicineJobs ??= new();
                if (enabled) configuration.ObservedMedicineJobs.Remove(row);
                else configuration.ObservedMedicineJobs.Add(row);
                configuration.Save();
            });

        void AddEmergencyInvulnerabilityControl() => Add("自動無敵", DrawEmergencyInvulnerability);

        void AddTankDefenseControls()
        {
            if (XaiverTankStancePolicy.For(row) is not null) Add("自動坦姿", DrawTankStance);
            if (floatingOverlay && XaiverTankDefensePolicy.Supported(row)) AddTankRangedControl();
            if (XaiverTankDefensePolicy.Supported(row)) Add("自動坦克減傷", DrawTankDefense);
            if (!floatingOverlay && XaiverTankDefensePolicy.Supported(row))
                Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawTankRaidwide);
        }

        void Describe<T>(T flag, string label, Func<Configuration, T> readSaved, bool invert = false) where T : struct, Enum =>
            timelineOptions.Add(new(XaiverTimelineJobControls.FlagKey(flag), label, invert,
                ReadSaved: cfg => readSaved(cfg).HasFlag(flag) != invert));
        void AddOption(XaiverJobCombatOption option, string label, string description)
        {
            if ((XaiverJobCombatOptions.Supported(row) & option) != 0)
                timelineOptions.Add(new(XaiverTimelineJobControls.FlagKey(option), label,
                    option == XaiverJobCombatOption.HoldBurst,
                    ReadSaved: cfg => XaiverJobCombatOptions.QuickToggleEnabled(row, cfg.CombatOptionsFor(row), option)));
            Add(label, () => DrawOption(option, label, description));
        }
        void AddPreference(XaiverMachinistQuickOption option, string label, string description)
        {
            Describe(option, label, cfg => cfg.MachinistQuickOptions);
            Add(label, () => DrawPreference(option, label, description));
        }
        void AddPaladin(XaiverPaladinRangedOptions flag, string label, string help) =>
            AddFlag(flag, label, help, cfg => cfg.PaladinRangedOptions,
                value => configuration.PaladinRangedOptions = value, XaiverPaladinRangedPolicy.Toggle);
        void AddSamurai(XaiverSamuraiQuickOption option, string label, string description)
        {
            Describe(option, label, cfg => cfg.SamuraiQuickOptions);
            Add(label, () => DrawSamurai(option, label, description));
        }
        void AddGunbreaker(XaiverGunbreakerQuickOption flag, string label, string help) =>
            AddFlag(flag, label, help, cfg => cfg.GunbreakerQuickOptions,
                value => configuration.GunbreakerQuickOptions = value, (value, option) => value ^ option);
        void AddMelee(XaiverMeleeQuickOption flag, string label, string description, bool invert = false)
        {
            if (flag != XaiverMeleeQuickOption.BossModPosition)
                Describe(flag, label, cfg => cfg.MeleeQuickOptionsFor(row), invert);
            if (floatingOverlay && !describeOnly && flag == XaiverMeleeQuickOption.Opener)
            {
                Add("", () => ImGui.TableNextColumn());
                return;
            }
            var linked = XaiverSixtySecondBurst.GroupedLegacyOption(row, builtForBurstLevel, flag.ToString());
            if (!floatingOverlay || linked || !XaiverSixtySecondBurst.GroupedLegacyOption(row, 100, flag.ToString()))
                Add(label, () => DrawMeleeOption(flag, label, description, invert, linked));
        }
        void AddBard(XaiverBardQuickOption flag, string label, string help, bool invert = false) =>
            AddFlag(flag, label, help, cfg => cfg.BardQuickOptions,
                value => configuration.BardQuickOptions = value, (value, option) => value ^ option, invert);
        void AddDancer(XaiverDancerQuickOption flag, string label, string help) =>
            AddFlag(flag, label, help, cfg => cfg.DancerQuickOptions,
                value => configuration.DancerQuickOptions = value, XaiverDancerQuickPolicy.Toggle);
        void AddSummoner(XaiverSummonerQuickOption flag, string label, string help, bool invert = false) =>
            AddFlag(flag, label, help, cfg => cfg.SummonerQuickOptions,
                value => configuration.SummonerQuickOptions = value, XaiverSummonerQuickPolicy.Toggle, invert);
        void AddRedMage(XaiverRedMageQuickOption flag, string label, string help, bool invert = false) =>
            AddFlag(flag, label, help, cfg => cfg.RedMageQuickOptions,
                value => configuration.RedMageQuickOptions = value, (value, option) => value ^ option, invert);
        void AddPct(XaiverPictomancerQuickOption flag, string label, string help) =>
            AddFlag(flag, label, help, cfg => cfg.PictomancerQuickOptions,
                value => configuration.PictomancerQuickOptions = value, (value, option) => value ^ option);

        void AddViper(XaiverViperQuickOption flag, string label, string help, bool invert = false) =>
            AddFlag(flag, label, help, cfg => cfg.ViperQuickOptions,
                value => configuration.ViperQuickOptions = value, (value, option) => value ^ option, invert);

        void AddFlag<T>(T flag, string label, string help, Func<Configuration, T> get, Action<T> set,
            Func<T, T, T> toggle, bool invert = false) where T : struct, Enum
        {
            Describe(flag, label, get, invert);
            // The battle grid retains its exact cell but does not expose a manual opener toggle.
            // Descriptions/general settings and the saved opener bit remain unchanged.
            if (floatingOverlay && !describeOnly && flag.ToString() == "Opener")
            {
                Add("", () => ImGui.TableNextColumn());
                return;
            }
            var linked = XaiverSixtySecondBurst.GroupedLegacyOption(row,builtForBurstLevel,flag.ToString());
            if (floatingOverlay && !linked && XaiverSixtySecondBurst.GroupedLegacyOption(row,100,flag.ToString())) return;
            var caption = linked ? flag.ToString() switch
            {
                "NoFlourish" => UiZhTw.Label("Flourish"),
                "NoDemi" => "大召喚",
                "NoAetherflow" => UiZhTw.Label("Energy Drain"),
                _ => label,
            } : label;
            Add(caption, () =>
            {
                var prior = get(configuration);
                var shown = XaiverTimelineJobControls.EffectiveFlags(row, prior, toggle);
                var controlled = Overridden(flag);
                var active=shown.HasFlag(flag)!=invert;
                var explanation=help;
                if(linked)
                {
                    var master=Plugin.SixtyBurstEnabled(row);
                    var preferred=XaiverSixtySecondBurst.LegacyPreference(flag.ToString(),prior.HasFlag(flag));
                    active=LinkedLegacyEffective(flag.ToString(),XaiverSixtySecondBurst.LegacyPreference(flag.ToString(),shown.HasFlag(flag)));
                    explanation+=LinkedBurstHelp(master,preferred);
                    if(flag.ToString()=="NoAetherflow")
                        explanation+=" 60爆發總開關只擋吸取能量／能量抽取，不取消已取得的豆子；個別設定仍涵蓋取得及消耗。";
                }
                if (!DrawButton($"{row}-{flag}", caption, active, !pvp && !controlled, explanation, controlled)) return;
                if(linked)
                {
                    var desired=!active;
                    if(XaiverSixtySecondBurst.LegacyPreference(flag.ToString(),prior.HasFlag(flag))!=desired)
                        set(toggle(prior,flag));
                    SetLinkedMembers(XaiverSixtySecondBurst.LegacyRows(row,flag.ToString()),desired);
                }
                else set(toggle(prior, flag));
                if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
                configuration.Save();
            });
        }
        void AddSkills(string label, string description, params uint[] ids)
        {
            timelineOptions.Add(new(XaiverTimelineJobControls.SkillKey(ids[0]), label, SkillRows: ids,
                ReadSaved: cfg => Array.TrueForAll(ids, id => XaiverSkillSwitches.Allows(cfg.DisabledSkillsByJob, row, id))));
            // PLD linked subcontrols occupy explicit grid cells; do not render another skill cell.
            if (floatingOverlay && row == Paladin && XaiverPaladinBurstOverlay.IsFamily(ids[0])) return;
            var linked=XaiverSixtySecondBurst.GroupedSkillControl(row,builtForBurstLevel,ids);
            // Below unlock, hide future group members except SAM's learned 120s version.
            if (floatingOverlay && !linked && XaiverSixtySecondBurst.RegistrySkillFamily(row,ids) &&
                !(row==Samurai && builtForBurstLevel is >=70 and <94)) return;
            // DRK stays strategy-oriented for unrelated controls; its actual 60s
            // individual descriptors are now visible linked controls.
            if (!floatingOverlay || linked || row != DarkKnight || ids[0]==3624)
                Add(label, () => DrawSkills(label, description, ids, linked));
        }
    }

    private void DrawGunbreakerStop()
    {
        var localGunbreaker = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == Gunbreaker;
        var running = localGunbreaker && (rotation.IsEnabled || Plugin.TimelineExecutor.RetryPending);
        if (DrawButton("gnb-stop", "停手", !running, !pvp && running,
                "停止 Xaiver 的循環和預備中的自動起手。要恢復時，可從主控窗重新啟動。"))
            rotation.Stop("已從戰技懸浮窗停手。");
    }

    private void DrawTankAlignment60()
    {
        var enabled = configuration.TankAlign60For(row);
        var shown = Plugin.TankAlign60For(row);
        var help = SixtyTooltip(row);
        var controlled = XaiverTimelineJobControls.HasOverride(row, "tank-align-60");
        if (!DrawButton($"tank60-{row}", "60爆發", shown, !pvp && !controlled && XaiverSixtySecondBurst.DisplayRows(row, BurstLevel(row)).Length>0, help, controlled)) return;
        configuration.SetTankAlign60For(row, !enabled);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
    }

    private void DrawPaladinBurstSubcontrol(bool magic)
    {
        var level=BurstLevel(row);
        var ids=XaiverPaladinBurstOverlay.Family(magic);
        var learned=XaiverPaladinBurstOverlay.EffectiveRow(magic,level)!=0;
        bool Saved(uint id)=>XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob,row,id);
        bool Effective(uint id)=>XaiverTimelineJobControls.EffectiveSkill(row,id,Saved(id));
        var preferred=XaiverPaladinBurstOverlay.IndividualPreference(magic,level,Saved);
        var master=Plugin.SixtyBurstEnabled(row);
        var shown=XaiverPaladinBurstOverlay.Effective(magic,level,
            Plugin.SixtyMemberEnabled(row,XaiverPaladinBurstOverlay.EffectiveRow(magic,level),level),Effective);
        var controlled=XaiverTimelineJobControls.HasOverride(row,XaiverTimelineJobControls.SkillKey(ids[0]));
        var label=UiZhTw.Label(XaiverPaladinBurstOverlay.Label(magic,level));
        var help=learned
            ? $"個別偏好：{(preferred ? "允許" : "停用")}；60爆發總開關：{(master ? "啟用" : "停用")}。總開關關閉後可獨立啟用此技能家族，不會開啟總開關。"
            : "目前同步等級尚未習得此技能，保留原有設定。";
        if (!DrawButton($"pld-60-linked-{ids[0]}",label,shown,!pvp && learned && !controlled,help,controlled)) return;
        SetLinkedMembers(ids,!shown);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawMeleeOption(XaiverMeleeQuickOption flag, string label, string description, bool invert, bool linked60 = false)
    {
        if (flag == XaiverMeleeQuickOption.BossModPosition)
        {
            DrawAiMovement(label, description);
            return;
        }
        var prior = configuration.MeleeQuickOptionsFor(row);
        var shown = Plugin.MeleeQuickOptions(row);
        var controlled = Overridden(flag);
        var active=shown.Has(flag)!=invert;
        if(linked60)
        {
            var master=Plugin.SixtyBurstEnabled(row);
            var preferred=XaiverSixtySecondBurst.LegacyPreference(flag.ToString(),prior.Has(flag));
            active=LinkedLegacyEffective(flag.ToString(),XaiverSixtySecondBurst.LegacyPreference(flag.ToString(),shown.Has(flag)));
            description+=LinkedBurstHelp(master,preferred);
        }
        if (!DrawButton($"melee-{flag}", label, active, !pvp && !controlled, description, controlled))
            return;
        configuration.MeleeQuickOptionsByJob ??= new();
        if(linked60)
        {
            var desired=!active;
            if(XaiverSixtySecondBurst.LegacyPreference(flag.ToString(),prior.Has(flag))!=desired)
                configuration.MeleeQuickOptionsByJob[row]=XaiverMeleeQuickPolicy.Toggle(prior,flag);
            SetLinkedMembers(XaiverSixtySecondBurst.LegacyRows(row,flag.ToString()),desired);
        }
        else
        {
            configuration.MeleeQuickOptionsByJob[row] = XaiverMeleeQuickPolicy.Toggle(prior, flag);
            if(flag==XaiverMeleeQuickOption.No60)configuration.ClearSixtyStandalone(row);
        }
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawDancerSaberThreshold()
    {
        var selected = configuration.DancerSaberDanceThreshold;
        var choice = selected == 0 ? "自動" : selected.ToString();
        var caption = $"劍舞：{choice}";
        const string popup = "dancer-saber-threshold##JobCombat";
        var savedSkill = XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob, row, 16005);
        var allowed = XaiverTimelineJobControls.EffectiveSkill(row, 16005, savedSkill);
        var enabled = configuration.DancerAutoSaberDance && allowed;
        var help = "左鍵啟用／停用普通劍舞，右鍵設定非爆發期伶俐門檻。自動保留80；50–90可選。保留已取得的拂曉舞、既有舞步及爆發優先順序。";
        if (!allowed) help += " 技能清單／時間軸目前停用劍舞；此處只修改個別循環偏好。";
        help += configuration.DancerAutoSaberDance ? " 已儲存偏好：開啟。" : " 已儲存偏好：停用。";
        if (DrawButton("dancer-saber-threshold", caption, enabled, !pvp, help,
                rightClick: () => ImGui.OpenPopup(popup)) && !pvp)
        {
            configuration.DancerAutoSaberDance = !configuration.DancerAutoSaberDance;
            if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
            configuration.Save();
        }
        if (!ImGui.BeginPopup(popup)) return;
        try
        {
            ImGui.BeginDisabled(pvp);
            try
            {
                Choice(0);
                for (var value = 50; value <= 90; value += 5) Choice(value);
            }
            finally { ImGui.EndDisabled(); }
        }
        finally { ImGui.EndPopup(); }

        void Choice(int value)
        {
            if (!ImGui.Selectable(value == 0 ? "自動（80）" : value.ToString(), selected == value) || pvp) return;
            configuration.DancerSaberDanceThreshold = value;
            if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
            configuration.Save();
        }
    }

    private void DrawAiMovement(string label, string description)
    {
        var selected = configuration.SelectedAiMovement(row);
        var locked = pvp || Overridden(XaiverMeleeQuickOption.BossModPosition);
        var status = selected == XaiverAiMovementMode.Full && !Plugin.SupportsFullBossModMovement
            ? "無法使用" : MovementLabel(selected);
        var caption = $"{label}：{status}";
        var help = description + " 左鍵啟用／關閉，右鍵設定模式及 AI 控制窗。重新啟動後不會自動開啟。";
        var popup = $"ai-movement-menu##JobCombat{row}";
        var enabled = selected != XaiverAiMovementMode.Off;
        if (DrawButton("ai-movement", caption, enabled, !locked, help, locked && !pvp,
                rightClick: () => ImGui.OpenPopup(popup)) && !locked)
        {
            Plugin.ApplyBossModMovementSelection(row, enabled
                ? XaiverAiMovementMode.Off : configuration.SavedAiMovementPreference(row));
        }

        if (!ImGui.BeginPopup(popup)) return;
        try
        {
            ImGui.BeginDisabled(locked);
            try
            {
                Choice(XaiverAiMovementMode.PositionalOnly);
                var supported = Plugin.SupportsFullBossModMovement;
                ImGui.BeginDisabled(!supported);
                try
                {
                    Choice(XaiverAiMovementMode.Full, supported ? null : "完整移動（目前不可用）");
                    ExplainOption(supported
                        ? "由 BossModReborn 管理移動，可能閃避機制；不保證優先身位，也不會替你施放技能。"
                        : "目前的 BossModReborn 未提供可驗證的完整移動接管介面。此模式不會啟用。");
                }
                finally { ImGui.EndDisabled(); }
                if (ImGui.Selectable("AI 控制窗") && !locked) Plugin.OpenBossModAiWindow();
            }
            finally { ImGui.EndDisabled(); }
        }
        finally { ImGui.EndPopup(); }

        void Choice(XaiverAiMovementMode mode, string? display = null)
        {
            if (!ImGui.Selectable(display ?? MovementLabel(mode), configuration.SavedAiMovementPreference(row) == mode) || locked)
                return;
            if (enabled)
                Plugin.ApplyBossModMovementSelection(row, mode);
            else
                configuration.SetAiMovementPreferenceWhileOff(row, mode, Plugin.SupportsFullBossModMovement);
        }
    }

    private static string MovementLabel(XaiverAiMovementMode mode) => mode switch
    {
        XaiverAiMovementMode.PositionalOnly => "只走身位",
        XaiverAiMovementMode.Full => "完整移動",
        _ => "關閉",
    };

    private (string? Text, XaiverPositionalNeed Side) PositionalHint(CombatAutoRotation runtime)
    {
        var now = Environment.TickCount64;
        var manual = !runtime.IsEnabled;
        var targetId = manual ? Plugin.TargetManager.Target?.GameObjectId ?? 0 : runtime.SelectedEncounterTarget;
        if (targetId == 0 || Plugin.ObjectTable.SearchById(targetId) is not IBattleNpc target ||
            !XaiverPveTarget.CanDamage(target)) return (null, XaiverPositionalNeed.None);
        var hint = manual
            ? Plugin.ManualPositionalHint.Read(row, Plugin.TargetManager.Target?.GameObjectId ?? 0, now)
            : runtime.ActiveJob == row && runtime.IsRunning && !runtime.WaitingForTarget &&
              !Plugin.TimelineExecutor.Active
                ? Plugin.PositionalHint.Read(row, runtime.SelectedEncounterTarget, now)
                : null;
        var fallback = !manual && (hint is null || row == 22) && runtime.ActiveJob == row && runtime.IsRunning &&
            !runtime.WaitingForTarget && !Plugin.TimelineExecutor.Active
            ? Plugin.DisplayPositionalFallback.Read(row, runtime.SelectedEncounterTarget, now) : null;
        if ((row == 22 ? fallback ?? hint : hint ?? fallback) is { } action)
        {
            var side = action.Required == XaiverPositionalNeed.Flank ? "側面" : "背面";
            return ($"{(manual || fallback is not null ? "身位預判" : "技能身位")}：【{side}】{UiZhTw.Label(action.Skill)}", action.Required);
        }
        return (null, XaiverPositionalNeed.None);
    }

    private void DrawAutomaticPositional()
    {
        var enabled = configuration.TrueNorthFor(row);
        if (!DrawButton("true-north", "真北", enabled, !pvp,
                "開啟後，只有下一招的身位確定不符且真北可安全使用時才會補真北；不會移動角色。")) return;
        configuration.SetTrueNorthFor(row, !enabled);
    }

    private static uint BurstLevel(uint job) =>
        Plugin.ObjectTable.LocalPlayer is { } active && active.ClassJob.RowId == job ? active.Level : 100u;

    private string SixtyTooltip(uint job)
    {
        var rows = XaiverSixtySecondBurst.DisplayRows(job, BurstLevel(job));
        if (rows.Length == 0) return "目前等級尚未習得 60 秒爆發技能。";
        bool SkillPreference(uint id) => XaiverTimelineJobControls.EffectiveSkill(job,id,
            XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob,job,id));
        bool FlagPreference(string flag) => flag switch
        {
            "NoFlourish" => !Plugin.DancerQuickOptions.HasFlag(XaiverDancerQuickOption.NoFlourish),
            "NoDemi" => !Plugin.SummonerQuickOptions.HasFlag(XaiverSummonerQuickOption.NoDemi),
            "NoAetherflow" => !Plugin.SummonerQuickOptions.HasFlag(XaiverSummonerQuickOption.NoAetherflow),
            "Gluttony" => Plugin.MeleeQuickOptions(job).Has(XaiverMeleeQuickOption.Gluttony),
            _ => true,
        };
        var labels = rows.Select(id =>
        {
            var name = UiZhTw.Label(XaiverPveActionIdentity.Key(id) ?? id.ToString());
            var allowed = XaiverSixtySecondBurst.IndividualPreference(job,id,SkillPreference,FlagPreference)||
                Plugin.StandaloneSixtyMember(job,id,BurstLevel(job))&&SkillPreference(id);
            var effective=allowed&&Plugin.SixtyMemberEnabled(job,id,BurstLevel(job));
            return $"{name}（{(effective ? "目前允許" : "目前停用")}）";
        });
        return $"60 秒爆發：{string.Join("、", labels)}。\n關閉會清除此職業獨立啟用，所有連動技能停用；之後可獨立啟用單項，不開啟總開關。重新開啟總開關還原已保存的個別偏好。已觸發後續、普通循環、120 秒不受影響。";
    }

    private static string BurstTooltip(uint job)
    {
        var level = BurstLevel(job);
        var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        return XaiverJobBurstTooltip.Describe(job, level, key => UiZhTw.Label(key),
            id => !sheet.TryGetRow(id, out var action) || action.ClassJobLevel <= level);
    }

    private bool Overridden<T>(T flag) where T : struct, Enum =>
        XaiverTimelineJobControls.HasOverride(row, XaiverTimelineJobControls.FlagKey(flag));

    private void DrawOption(XaiverJobCombatOption option, string label, string description)
    {
        var enabledForJob = (supported & option) != 0;
        var shown = XaiverTimelineJobControls.EffectiveFlags(row, options,
            (current, selected) => XaiverJobCombatOptions.ToggleQuickOption(row, current, selected));
        var controlled = Overridden(option);
        if (DrawButton($"combat-{option}", label, XaiverJobCombatOptions.QuickToggleEnabled(row, shown, option),
                enabledForJob && !pvp && !controlled, enabledForJob || option == XaiverJobCombatOption.HoldBurst ? description : "目前職業不支援這個選項。", controlled))
            options = XaiverJobCombatOptions.ToggleQuickOption(row, options, option);
    }

    private void DrawDarkKnightReserve()
    {
        var shown = XaiverDarkKnightPolicy.ReserveEnabled(configuration.DarkKnightReserveMp);
        const string help = "預設關閉。已學會至黑之夜（70 級）或任務狀態不明時，保留 3000 MP 供手動減傷；免費暗技不扣 MP。與傾瀉資源互斥，自動坦克減傷獨立，不鎖住這項偏好。";
        if (!DrawButton("drk-reserve-mp", "預留3000MP", shown, !pvp, help)) return;
        SelectDarkKnightReserve(true);
    }

    private void DrawDarkKnightDump()
    {
        var shown = !XaiverDarkKnightPolicy.ReserveEnabled(configuration.DarkKnightReserveMp);
        const string help = "預設開啟，與預留3000MP互斥。不固定保留3000MP，仍依爆發、暗技、魔力及安全插技條件使用資源。已確認的原生本人死刑或已授權時間軸黑夜需求會暫時保留魔力；未確認的下一擊不預留，也不能保證每次都有魔力。";
        if (!DrawButton("drk-dump-resources", "傾瀉資源", shown, !pvp, help)) return;
        SelectDarkKnightReserve(false);
    }

    private void SelectDarkKnightReserve(bool reserve)
    {
        if (configuration.DarkKnightReserveMp == reserve) return;
        configuration.DarkKnightReserveMp = reserve;
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawPaladinRangedSwitch()
    {
        var shown = Plugin.PaladinRangedOptions;
        var selected = XaiverPaladinRangedPolicy.Selection(shown, configuration.PaladinRangedSelection);
        var label = selected == XaiverPaladinRangedOptions.ShieldLob ? "遠離投盾" : "遠離聖靈";
        var controlled = Overridden(XaiverPaladinRangedOptions.ShieldLob) || Overridden(XaiverPaladinRangedOptions.HolySpirit);
        if (DrawButton("pld-ranged-mode", label, shown != XaiverPaladinRangedOptions.None,
            !pvp && !controlled, "左鍵開啟／關閉遠距離備援；右鍵切換只用投盾／優先聖靈（不可用時備援投盾）。不影響正常循環或主動開怪。", controlled,
            rightClick: () => ApplyFloatingRangedClick(true)))
            ApplyFloatingRangedClick(false);

        void ApplyFloatingRangedClick(bool rightClick)
        {
            var next = XaiverPaladinRangedPolicy.FloatingClick(configuration.PaladinRangedOptions, configuration.PaladinRangedSelection, rightClick);
            configuration.PaladinRangedOptions = next.Active;
            configuration.PaladinRangedSelection = next.Selected;
            if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
            configuration.Save();
        }
    }

    private void DrawAutoReprisal()
    {
        var enabled = configuration.AutoReprisalFor(row);
        if (!DrawButton("tank-reprisal", "自動雪仇", enabled, !pvp,
            "循環已啟用時，辨識可信全隊傷害讀條，確認施放者於雪仇範圍且沒有重複狀態。同步開啟自動坦克減傷時，經確認的普通四人近距拉怪可在自身減傷無候選時備援雪仇；不對未交戰、未知讀條或已覆蓋敵方施放。")) return;
        configuration.SetAutoReprisalFor(row, !enabled);
    }

    private void DrawTankStance()
    {
        var enabled = XaiverTankStancePolicy.Enabled(row, configuration.AutoTankStanceJobs);
        if (!DrawButton("tank-stance", "自動坦姿", enabled, !pvp,
                "各坦克職業獨立設定，預設關閉。循環開啟或關閉都可用；確認自身未開坦姿、已學會且遊戲允許時才開啟。不會幫你關坦姿、不判斷主坦／副坦，也不替隊友施放。")) return;
        configuration.AutoTankStanceJobs ??= new();
        if (enabled) configuration.AutoTankStanceJobs.Remove(row);
        else configuration.AutoTankStanceJobs.Add(row);
        configuration.Save();
    }

    private void DrawEmergencyInvulnerability()
    {
        var enabled = XaiverEmergencyInvulnerabilityPolicy.Enabled(row, configuration.AutoEmergencyInvulnerabilityJobs);
        if (!DrawButton("tank-emergency-invulnerability", "自動無敵", enabled, !pvp,
            "每個坦克獨立開關，預設關閉。啟用時自身 HP 不高於 15% 即在遊戲允許時優先使用無敵；不受循環、時間軸、爆發、普通減傷或目標限制。練習及 PvP 不送技。會消耗預排無敵的冷卻。")) return;
        configuration.AutoEmergencyInvulnerabilityJobs ??= new();
        if (enabled) configuration.AutoEmergencyInvulnerabilityJobs.Remove(row);
        else configuration.AutoEmergencyInvulnerabilityJobs.Add(row);
        configuration.Save();
    }

    private void DrawSplitPartyMitigation(XaiverPartyMitigationAction action)
    {
        var savedAllowed=XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob,row,action.Row);
        var allowed=XaiverTimelineJobControls.EffectiveSkill(row,action.Row,savedAllowed);
        var controlled=XaiverTimelineJobControls.HasOverride(row,XaiverTimelineJobControls.SkillKey(action.Row));
        var preferred=XaiverPartyMitigationPolicy.ActionEnabled(row,action.Row,configuration.AutoNonTankPartyMitigationJobs,configuration.SplitPartyMitigationActions);
        var learned=BurstLevel(row)>=action.Level;
        var label=UiZhTw.Label(action.Name);
        var condition=action.Target==XaiverPartyMitigationTarget.Hostile
            ? "只對確認的團傷施術者使用；不以 BMR-only 預判攻擊敵方。"
            : "確認團傷或 BMR 團傷預判、有涵蓋隊伍且同類狀態未覆蓋才使用。";
        if(!DrawButton($"split-party-defense-{action.Row}",label,preferred&&learned&&allowed,!pvp&&learned&&!controlled,
            $"單獨控制本技能的自動團減（Lv{action.Level}）；個別偏好：{(preferred?"允許":"停用")}。保留原生冷卻、範圍、時間軸與安全插技。{condition}"
            +(!learned?" 目前同步等級尚未習得；原偏好保留。":"")
            +(!allowed?" 個別技能已被關閉；既有技能開關保留。":"")
            +(row==Machinist&&action.Row==16889?" 低血量自動減傷仍由原本的獨立選項控制。":""),controlled))return;
        configuration.AutoNonTankPartyMitigationJobs??=new();
        configuration.SplitPartyMitigationActions??=new();
        if(XaiverPartyMitigationPolicy.SetAction(row,action.Row,!preferred,configuration.AutoNonTankPartyMitigationJobs,configuration.SplitPartyMitigationActions))
            configuration.Save();
    }

    private void DrawNonTankPartyMitigation()
    {
        var enabled = XaiverPartyMitigationPolicy.Enabled(row, configuration.AutoNonTankPartyMitigationJobs);
        var level=BurstLevel(row);
        var label=XaiverPartyMitigationDisplay.Label(row,level,UiZhTw.Label);
        var available=XaiverPartyMitigationDisplay.Learned(row,level).Length>0;
        if (!DrawButton("non-tank-party-defense", label, enabled && available, !pvp && available,
                XaiverPartyMitigationDisplay.Summary(row,level,UiZhTw.Label) +
                " 各職業獨立，預設關閉。已知全體傷害或 BMR 團傷預判且有安全插技才使用；敵方減傷只對確認讀條的施術者。尊重信賴的同類狀態、等級、資源、距離、時間軸與既有手動操作；不受單體／群體輸出模式影響。")) return;
        configuration.AutoNonTankPartyMitigationJobs ??= new();
        if (enabled) configuration.AutoNonTankPartyMitigationJobs.Remove(row);
        else configuration.AutoNonTankPartyMitigationJobs.Add(row);
        configuration.Save();
    }

    private void DrawTankDefense()
    {
        var enabled = configuration.AutoTankDefenseJobs?.Contains(row) == true;
        var options=configuration.TankPullDefenseFor(row);
        var popup=$"tank-pull-defense##JobCombat{row}";
        var description="總開關預設關閉。依已知死刑或原三敵／70% HP 小怪門檻，普通四人迷宮預設另採預防型策略，於安全插技使用自身減傷；團減、無敵、雪仇獨立，時間軸優先。右鍵設定預防型拉怪策略。";
        if (options.Enabled) description += $" 預防型策略：{options.MinimumEnemies} 敵／{options.HpLimitPercent}% HP。";
        if (DrawButton("tank-defense", "自動坦克減傷", enabled, !pvp, description,
                rightClick:()=>ImGui.OpenPopup(popup)))
        {
            configuration.AutoTankDefenseJobs ??= new();
            if (enabled) configuration.AutoTankDefenseJobs.Remove(row);
            else configuration.AutoTankDefenseJobs.Add(row);
            configuration.Save();
        }
        if(!ImGui.BeginPopup(popup))return;
        try
        {
            ImGui.BeginDisabled(pvp);
            try
            {
                var extra=options.Enabled;var enemies=options.MinimumEnemies;var hp=options.HpLimitPercent;
                var changed=ImGui.Checkbox("RSR 式預防型拉怪減傷",ref extra);
                changed |= ImGui.SliderInt("最低近距敵數",ref enemies,2,8);
                changed |= ImGui.SliderInt("本人 HP 上限（%）",ref hp,1,100);
                ImGui.TextWrapped("共用本職自動減傷總開關。預設 2 敵、100% HP，可取消以回到舊策略；僅一般四人迷宮，同一批近距敵人持續交戰並已觀察到本人 HP 下降後可提前。舊 3 敵／70% HP 安全路徑仍保留。");
                if(changed)configuration.SetTankPullDefenseFor(row,new(extra,enemies,hp));
            }
            finally {ImGui.EndDisabled();}
        }
        finally {ImGui.EndPopup();}
    }

    private void DrawTankRaidwide()
    {
        var enabled = configuration.AutoTankRaidwideFor(row);
        var level=BurstLevel(row);
        var label=XaiverPartyMitigationDisplay.Label(row,level,UiZhTw.Label);
        var available=XaiverPartyMitigationDisplay.Learned(row,level).Length>0;
        if (!DrawButton("tank-raidwide", label, enabled && available, !pvp && available,
                XaiverPartyMitigationDisplay.Summary(row,level,UiZhTw.Label) +
                " 各坦克職業獨立開關。已知團傷或可信 BMR 團傷即將命中時，於安全插技自動使用本職團減；已有減傷不重覆，時間軸優先，不會影響自己的死刑減傷、雪仇或無敵。")) return;
        configuration.SetAutoTankRaidwideFor(row, !enabled);
    }

    private void DrawEsuna()
    {
        var enabled = XaiverDispelPolicy.Enabled(row, configuration.AutoEsunaJobs);
        if (!DrawButton("esuna", "自動驅散", enabled, !pvp,
                "各治療職分別設定，預設關閉。戰鬥中優先補血，再用復原解除自己或 30 公尺內隊友可驅散、剩餘超過 1.25 秒的狀態。")) return;
        configuration.AutoEsunaJobs ??= new();
        if (enabled) configuration.AutoEsunaJobs.Remove(row);
        else configuration.AutoEsunaJobs.Add(row);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawScholarAutoSummon()
    {
        if (!DrawButton("sch-auto-summon", "自動召喚仙女", configuration.AutoSummonScholarFairy, !pvp,
                "預設開啟。戰鬥循環中確認仙女缺失才補召喚；保留熾天使、轉化及緊急治療優先，停用不影響手動召喚。")) return;
        configuration.AutoSummonScholarFairy = !configuration.AutoSummonScholarFairy;
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawScholarUnionRelease()
    {
        if (!DrawButton("sch-union-release", "自動融光解除", configuration.AutoDissolveScholarUnion, !pvp,
                "預設關閉。戰鬥中只在已確認自己或自己的仙女維持的融光目標達 95% 血量（或死亡）時安全解除，已知即將承受死刑時保留；不替你開始連線。")) return;
        configuration.AutoDissolveScholarUnion = !configuration.AutoDissolveScholarUnion;
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawArea()
    {
        var area = rotation.AreaPreferenceFor(configuration, row);
        if (DrawButton("job-area", "群體", area, !pvp && configuration.RotationEnabledFor(row),
                "全職業共用。開啟：實際範圍內有 3 個以上已交戰目標自動切群體；不足 3 個回單體。關閉：普通輸出維持單體。保留原技能序列及選敵方式。" +
                (configuration.AreaLegacyAmbiguous ? "\n舊設定不一致，暫時關閉；請選擇此共用開關。" : "")))
            rotation.TrySetAreaPreference(configuration, row, !area);
    }

    private void DrawSamurai(XaiverSamuraiQuickOption option, string label, string description)
    {
        var prior = configuration.SamuraiQuickOptions;
        var controlled = Overridden(option);
        if (!DrawButton($"samurai-{option}", label, (Plugin.SamuraiQuickOptions & option) != 0, !pvp && !controlled, description, controlled)) return;
        configuration.SamuraiQuickOptions = XaiverSamuraiQuickPolicy.Toggle(prior, option);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private bool LinkedMemberEffective(uint id,uint level)
    {
        if(!XaiverSixtySecondBurst.Contains(row,level,id)||!Plugin.SixtyMemberEnabled(row,id,level))return false;
        return XaiverSixtySecondBurst.Family(row,id).Where(member=>XaiverSixtySecondBurst.Contains(row,level,member))
            .All(member=>XaiverTimelineJobControls.EffectiveSkill(row,member,
                XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob,row,member)));
    }
    private bool LinkedLegacyEffective(string flag,bool currentFlag)
    {
        var level=BurstLevel(row);
        return XaiverSixtySecondBurst.LegacyRows(row,flag).Any(id=>LinkedMemberEffective(id,level)&&
            (currentFlag||Plugin.StandaloneSixtyMember(row,id,level)));
    }
    private void SetLinkedMembers(uint[] ids,bool enabled)
    {
        configuration.DisabledSkillsByJob??=new();
        var members=ids.SelectMany(id=>XaiverSixtySecondBurst.Family(row,id)).Distinct().ToArray();
        foreach(var member in members)XaiverSkillSwitches.Set(configuration.DisabledSkillsByJob,row,member,enabled);
        configuration.SetSixtyStandalone(row,members,enabled);
    }
    private static string LinkedBurstHelp(bool master,bool preferred) =>
        $" 保存個別偏好：{(preferred ? "允許" : "停用")}；60爆發總開關：{(master ? "啟用" : "停用")}。總開關關閉時可獨立啟用此項，不改總開關。";

    private void DrawSkills(string label, string description, uint[] ids, bool linked60 = false)
    {
        bool Saved(uint id)=>XaiverSkillSwitches.Allows(configuration.DisabledSkillsByJob,row,id);
        bool Effective(uint id)=>XaiverTimelineJobControls.EffectiveSkill(row,id,Saved(id));
        var enabled=linked60 ? XaiverSixtySecondBurst.LinkedSkillPreference(row,BurstLevel(row),ids,Saved) :
            Array.TrueForAll(ids,Saved);
        var shown=linked60 ? XaiverSixtySecondBurst.LinkedSkillPreference(row,BurstLevel(row),ids,Effective) :
            Array.TrueForAll(ids,Effective);
        if(linked60)
        {
            var master=Plugin.SixtyBurstEnabled(row);
            shown=ids.Any(id=>LinkedMemberEffective(id,BurstLevel(row)));
            description+=LinkedBurstHelp(master,enabled);
        }
        var controlled = XaiverTimelineJobControls.HasOverride(row, XaiverTimelineJobControls.SkillKey(ids[0]));
        if (!DrawButton($"mch-skill-{ids[0]}", label, shown, !pvp && !controlled, description, controlled)) return;
        if(linked60)SetLinkedMembers(ids,!shown);
        else
        {
            configuration.DisabledSkillsByJob ??= new();
            foreach (var id in ids)
                XaiverSkillSwitches.Set(configuration.DisabledSkillsByJob, row, id, !enabled);
        }
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    private void DrawPreference(XaiverMachinistQuickOption option, string label, string description)
    {
        var prior = configuration.MachinistQuickOptions;
        var controlled = Overridden(option);
        if (!DrawButton($"mch-style-{option}", label, (Plugin.MachinistQuickOptions & option) != 0, !pvp && !controlled, description, controlled)) return;
        configuration.MachinistQuickOptions = XaiverMachinistLivePolicy.Toggle(prior, option);
        if (Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId == row) Plugin.ClearActionHints();
        configuration.Save();
    }

    internal Action? OpenBurstMedicineSettings { get; set; }

    private bool DrawButton(string id, string label, bool enabled, bool clickable, string description,
        bool timelineControlled = false, bool lockedOn = false, Action? rightClick = null)
    {
        if (timelineControlled)
            description += " 目前由本場時間軸套用；停止後還原。";
        var visibleColumn = ImGui.TableNextColumn();
        if (asCheckboxes)
        {
            ImGui.BeginDisabled(!clickable);
            try
            {
                var checkedValue = enabled;
                var changed = ImGui.Checkbox($"{label}##JobCombat{id}", ref checkedValue);
                ExplainButton();
                return changed && clickable;
            }
            finally { ImGui.EndDisabled(); }
        }
        var lit = enabled && (clickable || timelineControlled);
        // A protected reserve remains visibly ON even while it cannot be toggled.
        lit |= enabled && lockedOn;
        var look = appearance!.Look;
        // An off button always stays achromatic, even when the selected theme is tinted.
        var offFill = XaiverColor.FromHex(look.IsLight ? 0xC8C8C8u : 0x353535u);
        var offHover = XaiverColor.FromHex(look.IsLight ? 0xBDBDBDu : 0x414141u);
        var offBorder = XaiverColor.FromHex(look.IsLight ? 0x848484u : 0x6B6B6Bu);
        var fill = lit && look.IsMetallic ? look.Accent.WithAlpha(1) :
            lit ? XaiverColor.Lerp(look.SecondaryBackground, look.Accent, .66f).WithAlpha(1) : offFill;
        var hover = lit && look.IsMetallic ? look.Accent.WithAlpha(1) :
            lit ? XaiverColor.Lerp(look.SecondaryBackground, look.Accent, .75f).WithAlpha(1) : offHover;
        var border = lit ? look.Accent.WithAlpha(.95f) : offBorder;
        var ink = lit && look.IsMetallic ? look.OnAccent : MathF.Min(XaiverColor.ContrastRatio(XaiverColor.White, fill),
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
            try
            {
                // Keep the native label/ID, button size, disabled state and input behavior.
                // Suppress only its original ink, then draw the measured same-font caption.
                var textColor = ImGui.GetColorU32(ImGuiCol.Text);
                ImGui.PushStyleColor(ImGuiCol.Text, 0u);
                try { pressed = ImGui.Button($"{label}##JobCombat{id}", new Vector2(-1, ButtonHeightEm * ImGui.GetFontSize())); }
                finally { ImGui.PopStyleColor(); }
                if (visibleColumn)
                {
                    var caption = XaiverJobCombatWindowFit.OverlayCaption(label);
                    frameLabels.Add((caption, textColor, ImGui.GetItemRectMin(), ImGui.GetItemRectMax(),
                        ImGui.CalcTextSize(caption), ImGui.IsItemVisible()));
                    if (caption != label) description = $"{label}：{description}";
                }
            }
            finally { ImGui.PopStyleColor(); }
            ExplainButton();
            return pressed && clickable;
        }
        finally
        {
            ImGui.EndDisabled();
            ImGui.PopStyleColor(4);
        }

        void ExplainButton()
        {
            if (clickable && rightClick != null && ImGui.IsItemHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                rightClick();
            if (!pvp && XaiverBurstMedicineChoice.JobProfiles.Contains(row) && label == "爆發藥" &&
                ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            {
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Right)) OpenBurstMedicineSettings?.Invoke();
                ExplainOption($"{description} {XaiverMachinistMedicine.Describe(row)} 右鍵開啟／關閉爆發藥設定。");
            }
            else ExplainOption(description);
        }
    }

    private void DrawUniformButtonLabels()
    {
        if (frameLabels.Count == 0) return;
        // The complete rendered grid, including runtime captions, chooses exactly
        // one scale. Actual cell bounds avoid assumptions about table rounding.
        var em = ImGui.GetFontSize();
        var scale = XaiverJobCombatWindowFit.UniformLabelScale(
            frameLabels.Select(x => (x.Measured, x.Max - x.Min)), em, CommonCaptionWidth(em));
        if (scale <= 0) return;
        var draw = ImGui.GetWindowDrawList();
        foreach (var item in frameLabels)
        {
            if (!item.Visible) continue;
            var position = item.Min + (item.Max - item.Min - item.Measured * scale) * .5f;
            draw.PushClipRect(item.Min + Vector2.One, item.Max - Vector2.One, true);
            try { draw.AddText(ImGui.GetFont(), em * scale, position, item.Color, item.Label.AsSpan()); }
            finally { draw.PopClipRect(); }
        }
    }

    private void ExplainOption(string description)
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        var text = (pvp ? "只適用於 PvE。" : description).TrimEnd();
        var viewport = ImGui.GetMainViewport();
        var padding = ImGui.GetStyle().WindowPadding;
        var contentWidth = MeasureTooltipWidth(text, viewport.WorkSize.X - 2 * padding.X);
        var width = MathF.Ceiling(contentWidth + 2 * padding.X);
        var height = ImGui.CalcTextSize(text, false, contentWidth).Y + 2 * padding.Y;
        var mouse = ImGui.GetMousePos();
        var min = viewport.WorkPos;
        var max = min + viewport.WorkSize;
        var gap = MathF.Max(8, ImGui.GetFontSize() * .7f);
        var x = mouse.X + gap + width <= max.X ? mouse.X + gap : mouse.X - gap - width;
        var pos = new Vector2(Math.Clamp(x, min.X, MathF.Max(min.X, max.X - width)),
            Math.Clamp(mouse.Y + gap * .35f, min.Y, MathF.Max(min.Y, max.Y - height)));
        ImGui.SetNextWindowPos(pos, ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(width, 0), ImGuiCond.Always);
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + contentWidth);
        try { ImGui.TextUnformatted(text); }
        finally
        {
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
    }
    private static float MeasureTooltipWidth(string text, float availableWidth)
    {
        var naturalSize = ImGui.CalcTextSize(text);
        var lineHeight = ImGui.GetTextLineHeight();
        var widest = MathF.Max(1, MathF.Floor(MathF.Min(availableWidth, naturalSize.X + 2)));
        // Keep short hints compact. Give longer hints room for ~2–3 lines at the active font size.
        var preferred = naturalSize.Y > lineHeight * 1.5f ? naturalSize.X / 2 : naturalSize.X / 2.5f;
        var narrowest = MathF.Min(widest, MathF.Ceiling(MathF.Max(lineHeight * 12, preferred)));
        // Use the same ImGui wrap measurement as rendering; it handles mixed CJK/Latin text.
        // On a very narrow viewport keep the full text even when it needs more than three lines.
        while (narrowest < widest)
        {
            var mid = MathF.Floor((narrowest + widest) / 2);
            if (ImGui.CalcTextSize(text, false, mid).Y <= 3 * lineHeight + 0.5f)
                widest = mid;
            else
                narrowest = mid + 1;
        }
        return widest;
    }

}
