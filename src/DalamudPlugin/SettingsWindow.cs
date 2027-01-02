using System;
using System.Numerics;
using System.Linq;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Shared settings content for the main window; it has no independent window lifecycle.
internal sealed class SettingsWindow
{
    private static readonly (uint Rgb, string Label)[] AccentChoices =
    [
        (0, "主題原色"),
        (0xBEA6F4, "薰衣草紫"),
        (0xEFB6C4, "玫瑰粉"),
        (0x9FD5A9, "薄荷綠"),
        (0xA3CBFA, "天際藍"),
    ];
    private readonly Configuration configuration;
    private readonly CombatAutoRotation autoRotation;
    private string optionSearch = "";
    private string? requestedTab;
    private uint burstMedicinePreviewJob;

    private Dictionary<XaiverPotionStat, List<(uint Row, string Name)>>? medicineOptions;
    private static readonly (string Tab, string Keywords)[] OptionSearch =
    [
        ("通用", "手動 技能 巨集 排隊 佇列 macro /ac"),
        ("系統", "副本 完成 復活 死亡 倒下 團滅 起手 重試 退戰 延時 關閉 伺服器 資訊列 DTR 模式 通知 過場 區域"),
        ("自動與目標", "控制 啟停 單體 群怪 AoE 判定 不出招 診斷 自動 選敵 目標 更新 頻率 毫秒 練習 真北 PvE GCD 提前 送出 技能 排隊 佇列 延遲 秒"),
        ("視窗與提示", "視窗開關 小型控制 懸浮窗 戰技懸浮窗 技能 HUD 滑鼠 穿透 鎖定 冷卻 GCD 高度 戰鬥 視窗 下一招 預計目標 時間軸 紀錄 oGCD 能力"),
    ];

    public SettingsWindow(Configuration configuration, CombatAutoRotation autoRotation)
    {
        this.configuration = configuration;
        this.autoRotation = autoRotation;
        SelectedLook = ResolveLook();
    }

    internal Action? OpenJobs { get; set; }
    internal Action<bool>? SetFloating { get; set; }
    internal Func<bool>? FloatingVisible { get; set; }
    internal Action<bool>? ChangeJobCombatOptionsVisible { get; set; }
    internal Func<bool>? JobCombatOptionsVisible { get; set; }
    internal Action<bool>? ChangeHudVisible { get; set; }
    internal Func<bool>? HudVisible { get; set; }
    internal Action? LocateHud { get; set; }
    internal Action<bool>? ChangeControlVisible { get; set; }
    internal Func<bool>? ControlVisible { get; set; }
    internal Action<bool>? ChangeTrainingMode { get; set; }
    internal Action? OpenQueue { get; set; }
    internal XaiverLook SelectedLook { get; private set; }

    internal void DrawPluginOptions()
    {
        DrawOptionSearch();
        if (!ImGui.BeginTabBar("XaiverSettingsTabs", ImGuiTabBarFlags.FittingPolicyScroll)) return;
        try
        {
            DrawTab("通用", DrawGeneral);
            DrawTab("系統", DrawSystem);
            DrawTab("自動與目標", DrawCombatOptions);
            DrawTab("視窗與提示", DrawQuickPanelSettings);
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawOptionSearch()
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##PluginOptionSearch", "搜尋插件設定（例：團滅、冷卻、HUD）", ref optionSearch, 80);
        if (string.IsNullOrWhiteSpace(optionSearch)) return;
        var found = false;
        foreach (var (tab, keywords) in OptionSearch)
        {
            if (!XaiverSystemOptions.Matches(optionSearch, tab, keywords)) continue;
            found = true;
            if (ImGui.Selectable($"前往：{tab}"))
            {
                requestedTab = tab;
                optionSearch = "";
                break;
            }
        }
        if (!found) ImGui.TextDisabled("找不到相符的設定分頁。");
        ImGui.Separator();
    }

    private void DrawSystem()
    {
        ImGui.TextUnformatted("戰鬥停止與恢復");
        Toggle("副本完成時停止循環", configuration.StopRotationOnDutyCompleted, v => configuration.StopRotationOnDutyCompleted = v);
        Toggle("倒下後停止，復活時需手動啟動", configuration.StopRotationOnDeath, v => configuration.StopRotationOnDeath = v);
        Toggle("團滅後重新預備已啟用的起手", configuration.RetryOpenerAfterWipe, v => configuration.RetryOpenerAfterWipe = v);
        ImGui.TextWrapped("不勾選倒下停止時，只有確認仍是同一場戰鬥才會續接。團滅重試不會載入新時間軸，也不會重啟沒有授權起手的一般循環。切換區域、職業或進入過場仍會停止。");
        Toggle("退戰後延時關閉循環", configuration.StopAfterCombat, v => configuration.StopAfterCombat = v);
        if (configuration.StopAfterCombat)
        {
            var delay = XaiverPostCombatStop.DelaySeconds(configuration.PostCombatStopDelaySeconds);
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderInt("##PostCombatStopSeconds", ref delay,
                XaiverPostCombatStop.MinDelaySeconds, XaiverPostCombatStop.MaxDelaySeconds, "退戰後等待 %d 秒"))
                configuration.PostCombatStopDelaySeconds = delay;
            if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        }
        ImGui.TextWrapped("只有進入戰鬥後離戰才會開始計時；重新進入戰鬥會取消這一次的倒數。不勾選時保留待命。");
        ImGui.Separator();
        Toggle("在伺服器資訊列顯示 Xaiver 狀態", configuration.ShowStatusOnServerBar, v => configuration.ShowStatusOnServerBar = v);
        ImGui.TextWrapped("在資訊列左鍵點 Xaiver 狀態，依序切換：關閉 → 自動 → 手動 → 關閉。PvP 區域不能切換。");
        if (configuration.ShowStatusOnServerBar)
            Toggle("伺服器資訊列使用簡短名稱", configuration.CompactServerBarStatus, v => configuration.CompactServerBarStatus = v);
        Toggle("顯示模式切換提示", configuration.ModeChangeNotifications, v => configuration.ModeChangeNotifications = v);
        ImGui.TextWrapped("只在模式變更時提示一次；不會在每次進退戰時重複提醒。");
    }

    private void Toggle(string label, bool current, Action<bool> saveValue)
    {
        if (!ImGui.Checkbox(label, ref current)) return;
        saveValue(current);
        configuration.Save();
    }

    internal static void DrawBardSongSettings(Configuration configuration)
    {
        ImGui.TextUnformatted("吟遊詩人：各首歌曲預計持續時間");
        ImGui.TextWrapped("設定每首歌唱了幾秒才換下一首，不是歌曲剩餘秒數。只有下一首歌已解鎖、開啟且可插技時才會換歌。");
        var order = XaiverRangedAutoPolicy.NormalizeSongOrder(configuration.BardSongOrderIndex);
        string[] orderLabels =
        [
            "放浪神 → 賢者 → 軍神", "放浪神 → 軍神 → 賢者",
            "賢者 → 放浪神 → 軍神", "賢者 → 軍神 → 放浪神",
            "軍神 → 放浪神 → 賢者", "軍神 → 賢者 → 放浪神",
        ];
        var orderChanged = ImGui.Combo("歌軸順序", ref order, orderLabels, orderLabels.Length);
        var plan = configuration.BardSongDurations;
        var minuet = plan.WanderersMinuet;
        var ballad = plan.MagesBallad;
        var paeon = plan.ArmysPaeon;
        var changed = ImGui.SliderInt("放浪神的小步舞曲（秒）", ref minuet,
            XaiverBardSongDurations.MinSeconds, XaiverBardSongDurations.MaxSeconds);
        changed |= ImGui.SliderInt("賢者的敘事謠（秒）", ref ballad,
            XaiverBardSongDurations.MinSeconds, XaiverBardSongDurations.MaxSeconds);
        changed |= ImGui.SliderInt("軍神的讚美歌（秒）", ref paeon,
            XaiverBardSongDurations.MinSeconds, XaiverBardSongDurations.MaxSeconds);
        changed |= orderChanged;
        if (ImGui.Button("還原預設歌軸"))
        {
            order = 0;
            minuet = XaiverBardSongDurations.DefaultMinuet;
            ballad = XaiverBardSongDurations.DefaultBallad;
            paeon = XaiverBardSongDurations.DefaultPaeon;
            changed = true;
        }
        if (changed)
        {
            var normalized = new XaiverBardSongDurations(minuet, ballad, paeon).Normalize();
            configuration.BardSongOrderIndex = order;
            configuration.BardMinuetSeconds = normalized.WanderersMinuet;
            configuration.BardBalladSeconds = normalized.MagesBallad;
            configuration.BardPaeonSeconds = normalized.ArmysPaeon;
            configuration.Save();
        }
        ImGui.TextWrapped("預設依序為 43、43、34 秒（共 120 秒）。前兩次換歌稍晚時，預設會在小步舞曲已就緒後略早結束讚美歌。自訂歌軸依設定，不自動縮短。");
    }

    private void DrawGeneral()
    {
        ImGui.TextUnformatted("預設循環提供者");
        ImGui.Separator();
        ImGui.TextUnformatted("Xaiver 內建循環");
        ImGui.TextWrapped("預設使用 XaiverRotation 自行實作的內建循環，不含第三方 ACR 原始碼或程式。");
        ImGui.Separator();
        if (ImGui.Button("開啟技能佇列／手動技能巨集")) OpenQueue?.Invoke();
        if (ImGui.Button("開啟職業選項")) OpenJobs?.Invoke();
    }

    private void DrawCombatOptions()
    {
        if (!ImGui.BeginTabBar("XaiverAutoTabs")) return;
        try
        {
            DrawCombatSubtab("控制", DrawTargetControls);
            DrawCombatSubtab("技能銜接", DrawGcdQueueSettings);
            DrawCombatSubtab("判定", () => XaiverDecisionPanel.Draw(autoRotation));
            DrawCombatSubtab("選敵設定", DrawTargetSettings);
        }
        finally { ImGui.EndTabBar(); }
    }

    private static void DrawCombatSubtab(string label, Action draw)
    {
        if (!ImGui.BeginTabItem(label)) return;
        try { draw(); }
        finally { ImGui.EndTabItem(); }
    }

    private void DrawTargetControls()
    {
        ImGui.TextUnformatted("目標與啟停");
        ControlWidgets.Header(autoRotation);
        ControlWidgets.DrawMode(autoRotation, configuration);
        ImGui.Spacing();
        ImGui.BulletText("手動模式跟隨你選擇的敵方目標；須進入戰鬥才會執行循環。");
        ImGui.BulletText("變更角色、職業或區域會停止循環。");
        ImGui.BulletText("開關全職業群體功能，不會更改選敵方式；實際命中 3 敵才自動群攻。");
        ImGui.BulletText("技能 HUD 單獨開啟不會啟動循環。");
        ImGui.TextWrapped("快捷列巨集：/xaiver manual、/xaiver auto、/xaiver stop。");
    }

    internal void DrawGcdQueueSettings()
    {
        ImGui.TextUnformatted("公共冷卻（GCD）與原生技能佇列");
        ImGui.TextWrapped("調整下一個 GCD 提前交給遊戲佇列的秒數，非修改公共冷卻或動畫鎖。0 秒關閉提前送出；正常 GCD 和插技不受影響。可 Ctrl＋左鍵直接輸入秒數；已由遊戲接受的佇列不會被強制清除。");
        var ahead = configuration.GcdQueueAheadSeconds;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderFloat("##GcdQueueAheadSeconds", ref ahead, XaiverGcdQueueTiming.MinSeconds,
                XaiverGcdQueueTiming.MaxSeconds, "GCD 提前送出時間：%.2f 秒"))
            configuration.GcdQueueAheadSeconds = ahead;
        if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        if (ImGui.Button("恢復預設 0.35 秒##GcdQueueAheadReset"))
        {
            configuration.GcdQueueAheadSeconds = XaiverGcdQueueTiming.DefaultSeconds;
            configuration.Save();
        }
        ImGui.TextWrapped("適用 21 個一般職業的已驗證普通 GCD（未武裝或執行時間軸）。特殊連段、變身、舞步及準備技仍依原本原生窗口。一般 GCD 上限兩個插技，短 GCD 一個；提高秒數不保證原生接受，失敗時照常等待 GCD 就緒。");
    }

    internal void FollowCurrentBurstMedicineJob() => burstMedicinePreviewJob = 0;

    internal void DrawBurstMedicineSettings()
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted("爆發藥");
        ImGui.TextWrapped("各主屬性必須先指定一瓶。120爆發與爆發藥都要開啟。可選實際爆發對齊、冷卻完成就使用或自訂開戰後秒數；三者都必須有原生可用藥品與完整插技時間。不事後補藥；未選或缺貨不會改喝別瓶。");
        ImGui.TextWrapped("機工士保留野火配對前插技、依實際野火計次（群體與目標更換後暫不自動）。詩人、舞者、武士、武僧、忍者、龍騎士、鐮刀使、毒蛇劍士、黑魔法師、召喚師、赤魔導士、繪靈法師依本人實際爆發增益或核心技能效果與兩種首次用藥模式。坦克：暗黑騎士依實際分身；騎士、戰士、絕槍戰士依本人每隔一次實際60秒爆發，若節奏不再明確就停用。這三坦與賢者的120爆發切換只控制120配對用藥，不影響60秒循環。尚未驗證實機完整傷害覆蓋。補師優先治療、驅散與已知傷害；賢者按實際 Psyche 配對。青魔、馴獸師暫不自動用藥。");
        var currentJob = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        if (currentJob == 0)
            ImGui.TextWrapped("目前職業：未登入或無法取得。");
        else if (!XaiverBurstMedicineChoice.HasAutomaticTiming(currentJob))
            ImGui.TextWrapped("目前職業：" + XaiverBurstMedicineChoice.AutomaticTimingBlockReason(currentJob));
        else
        {
            var enabled = XaiverMachinistMedicine.IsOverlayEnabled(currentJob, configuration);
            ImGui.TextWrapped(enabled ? "戰技懸浮窗：爆發藥已勾選。" : "戰技懸浮窗：爆發藥未勾選，不會自動用藥。");
            ImGui.TextWrapped(XaiverMachinistMedicine.Describe(currentJob));
        }
        medicineOptions ??= XaiverMachinistMedicine.Options();
        configuration.BurstMedicineChoices ??= new();
        DrawSlot(XaiverPotionStat.Strength, "力量");
        DrawSlot(XaiverPotionStat.Dexterity, "靈巧");
        DrawSlot(XaiverPotionStat.Intelligence, "智力");
        DrawSlot(XaiverPotionStat.Mind, "意力");
        ImGui.Spacing();
        var previewJob = burstMedicinePreviewJob == 0 ? currentJob : burstMedicinePreviewJob;
        if (ImGui.BeginCombo("職業預覽##BurstPotionJob", burstMedicinePreviewJob == 0
            ? $"目前職業（{JobName(currentJob)}）" : JobName(previewJob)))
        {
            try
            {
                if (ImGui.Selectable("跟隨目前職業", burstMedicinePreviewJob == 0)) burstMedicinePreviewJob = 0;
                foreach (var job in XaiverBurstMedicineChoice.JobProfiles)
                    if (ImGui.Selectable($"{JobName(job)}##BurstPotionJob{job}", burstMedicinePreviewJob == job))
                        burstMedicinePreviewJob = job;
            }
            finally { ImGui.EndCombo(); }
        }
        previewJob = burstMedicinePreviewJob == 0 ? currentJob : burstMedicinePreviewJob;
        if (XaiverBurstMedicineChoice.JobStat(previewJob) is { } stat)
        {
            var label = stat switch
            {
                XaiverPotionStat.Strength => "力量",
                XaiverPotionStat.Dexterity => "靈巧",
                XaiverPotionStat.Intelligence => "智力",
                _ => "意力",
            };
            ImGui.TextUnformatted($"{JobName(previewJob)}／主屬性：{label}");
            ImGui.TextWrapped(XaiverMachinistMedicine.Describe(previewJob));
            if (previewJob == 31 || XaiverMedicineEffects.For(previewJob) is not null)
            {
                var timing=configuration.MedicineTimingFor(previewJob);
                static string TimingLabel(XaiverMedicineTiming value)=>value switch
                {
                    XaiverMedicineTiming.Elapsed=>"自訂戰鬥時間",
                    XaiverMedicineTiming.CooldownReady=>"冷卻完成就使用",
                    _=>"依實際爆發"
                };
                ImGui.BeginDisabled(Plugin.Condition[ConditionFlag.InCombat]);
                if(ImGui.BeginCombo("用藥時機##MedicineTiming",TimingLabel(timing)))
                {
                    try
                    {
                        foreach(var option in Enum.GetValues<XaiverMedicineTiming>())
                            if(ImGui.Selectable(TimingLabel(option),timing==option)&&timing!=option)
                            { configuration.SetMedicineTiming(previewJob,option);configuration.Save();timing=option; }
                    }
                    finally{ImGui.EndCombo();}
                }
                if(timing==XaiverMedicineTiming.CooldownReady)
                    ImGui.TextWrapped("開戰後指定藥品冷卻完成，下一個合法完整插技時機使用；須於開戰前選定。只在原生冷卻實際開始且完成後再次使用，不重複送出已嘗試的藥品。");
                if(timing==XaiverMedicineTiming.Elapsed)
                {
                    var plan=configuration.TimedMedicinePlanFor(previewJob)??XaiverTimedMedicinePlan.Unset;
                    var first=plan.First;var second=plan.Second;var third=plan.Third;
                    var changed=ImGui.InputInt("第一次（開戰後秒數）##MedicineTime1",ref first);
                    changed|=ImGui.InputInt("第二次（開戰後秒數）##MedicineTime2",ref second);
                    changed|=ImGui.InputInt("第三次（-1 停用）##MedicineTime3",ref third);
                    if(changed)
                    {
                        plan=new(Math.Clamp(first,-1,3600),Math.Clamp(second,-1,3600),Math.Clamp(third,-1,3600));
                        configuration.TimedMedicinePlans??=new();configuration.TimedMedicinePlans[previewJob]=plan;configuration.Save();
                    }
                    ImGui.TextWrapped(plan.Valid?"已設定 "+string.Join("、",Enumerable.Range(0,plan.Count).Select(i=>(plan.At(i)/60).ToString("00")+":"+(plan.At(i)%60).ToString("00")))+"。時點後四秒內有合法插技才嘗試，錯過不補；原生藥品冷卻、庫存及安全優先。":"未完成：需兩個依序遞增的非負秒數，第三次可填 -1。不會自動用藥。");
                    ImGui.TextWrapped("須於開戰前設定，只有觀測到本場開戰才會啟用；戰中修改不套用本場。");
                }
                ImGui.EndDisabled();
                if(timing==XaiverMedicineTiming.Burst)
                {
                var mode = configuration.MedicineStartFor(previewJob);
                if (ImGui.BeginCombo("首次用藥##ObservedMedicineStart", mode == XaiverMedicineStart.SecondBurst ? "第二次實際爆發" : "第一次實際爆發"))
                {
                    try
                    {
                        foreach (var option in Enum.GetValues<XaiverMedicineStart>())
                            if (ImGui.Selectable(option == XaiverMedicineStart.Opening ? "第一次實際爆發" : "第二次實際爆發", mode == option))
                            {
                                configuration.ObservedMedicineStarts ??= new();
                                configuration.ObservedMedicineStarts[previewJob] = option;
                                configuration.Save();
                            }
                    }
                    finally { ImGui.EndCombo(); }
                }
                }
            }
            ImGui.TextWrapped(!XaiverBurstMedicineChoice.HasAutomaticTiming(previewJob)
                ? "執行狀態：" + XaiverBurstMedicineChoice.AutomaticTimingBlockReason(previewJob)
                : XaiverMachinistMedicine.IsOverlayEnabled(previewJob, configuration)
                    ? "執行狀態：爆發藥已勾選；120爆發也須啟用，並符合所選時機、指定藥品及安全插技條件。"
                    : "執行狀態：已接既有爆發時機，但懸浮窗未勾選。");
        }
        string JobName(uint row) => row switch
        {
            0 => "未登入",
            36 => "青魔導士（特職）",
            43 => "馴獸師（特職）",
            _ => Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>().TryGetRow(row, out var job)
                ? job.Name.ToString() : $"職業 {row}",
        };

        void DrawSlot(XaiverPotionStat stat, string label)
        {
            configuration.BurstMedicineChoices.TryGetValue(stat, out var row);
            medicineOptions.TryGetValue(stat, out var choices);
            var selected = choices?.Find(item => item.Row == row).Name;
            if (!ImGui.BeginCombo($"{label}##BurstPotion{stat}", selected ?? "未選")) return;
            try
            {
                if (ImGui.Selectable("未選", row == 0) && configuration.BurstMedicineChoices.Remove(stat))
                    configuration.Save();
                if (choices is null) return;
                foreach (var item in choices)
                    if (ImGui.Selectable($"{item.Name}##BurstPotion{item.Row}", row == item.Row) && row != item.Row)
                    {
                        configuration.BurstMedicineChoices[stat] = item.Row;
                        configuration.Save();
                    }
            }
            finally { ImGui.EndCombo(); }
        }
    }

    private void DrawTargetSettings()
    {
        ImGui.TextUnformatted("自動選敵預設優先順序");
        XaiverTargetPriority? priority = configuration.TargetPriorityFor(0);
        if (XaiverSettingsChoices.TargetPriority("##DefaultTargetPriority", ref priority, allowInherit: false) && priority is { } value)
        {
            configuration.AutomaticTargetPriority = value;
            configuration.Save();
        }
        ImGui.TextWrapped("自動模式只在開始時切換畫面目標一次；未選敵時依優先順序攻擊已交戰的 PvE 敵人，不會重新鎖定。");
        var refresh = XaiverSystemOptions.TargetRefresh(configuration.AutoTargetRefreshMilliseconds);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderInt("##TargetRefresh", ref refresh, XaiverSystemOptions.MinTargetRefresh,
            XaiverSystemOptions.MaxTargetRefresh, "自動選敵檢查間隔：%d 毫秒"))
            configuration.AutoTargetRefreshMilliseconds = refresh;
        if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        ImGui.TextWrapped("調整內部選敵的檢查間隔，不會重新鎖定畫面目標或變更出招速度。");
        if (ImGui.SmallButton("還原選敵間隔"))
        {
            configuration.AutoTargetRefreshMilliseconds = XaiverSystemOptions.DefaultTargetRefresh;
            configuration.Save();
        }
        ImGui.Separator();
        var training = configuration.TrainingMode;
        if (ImGui.Checkbox("練習模式：只提示、不代打", ref training)) ChangeTrainingMode?.Invoke(training);
        ImGui.TextWrapped("在戰鬥中由技能 HUD 顯示當下可用建議，不會送出技能。切換此設定會先停止循環；請重新選擇自動或手動選敵。");
        var trueNorth = configuration.UseTrueNorthForPositionals;
        if (ImGui.Checkbox("近戰預設：身位不符時使用真北", ref trueNorth))
        {
            configuration.UseTrueNorthForPositionals = trueNorth;
            configuration.Save();
        }
        if (ImGui.Button("開啟職業選項")) OpenJobs?.Invoke();
    }

    internal void DrawDisplay()
    {
        ImGui.TextUnformatted("主題底色");
        ImGui.TextWrapped("液態玻璃為預設外觀；文字與按鈕維持清楚。場景太亮時可提高底色濃度。");
        {
            var density = Math.Clamp(configuration.DensityFor(SelectedLook), 0, 100);
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderInt("##AppearanceDensity", ref density, 0, 100, "底色濃度：%d%%"))
            {
                configuration.AppearanceDensity = density;
                configuration.AppearanceDensityCustomized = true;
            }
            if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
            DrawSurfacePreview();
        }
        ImGui.Separator();
        ImGui.TextUnformatted("繁中介面文字");
        DrawScale("繁中介面文字大小", () => XaiverPresentationOptions.TextScalePercent(configuration.UiTextScale),
            value => configuration.UiTextScale = value, applyOnRelease: true);
        if (ImGui.Button("恢復繁中文字預設##XaiverTextDefault"))
        {
            scaleDrafts.Remove("繁中介面文字大小");
            configuration.UiTextScale = XaiverPresentationOptions.DefaultTextScale;
            configuration.Save();
        }
        ImGui.TextWrapped("主介面及技能 HUD 預設 112%；小懸浮窗與戰技懸浮窗採緊湊字級（預設約 100%），隨此設定等比例調整，不改遊戲字型、個人位置或鎖定。");
        ImGui.Separator();
        ImGui.TextUnformatted("懸浮窗外觀");
        var followTheme = configuration.FloatingFollowTheme;
        if (ImGui.Checkbox("懸浮窗跟隨介面主題", ref followTheme))
        {
            configuration.FloatingFollowTheme = followTheme;
            configuration.Save();
        }
        ImGui.TextWrapped("只控制「自動／手動／關閉」小懸浮窗。預設跟隨介面主題；手動取消時保留黑金紫晶。戰技懸浮窗依介面主題顯示，關閉的按鈕仍為灰色。");
        var floatingDensity = Math.Clamp(configuration.FloatingControlDensity, 0, 100);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderInt("##FloatingControlDensity", ref floatingDensity, 0, 100, "小懸浮窗底色濃度：%d%%"))
            configuration.FloatingControlDensity = floatingDensity;
        if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        ImGui.TextWrapped("預設 50%，場景仍能透過面板看見；目前選中的模式、圖示與文字保留對比。只改小懸浮窗，不影響主介面或戰技懸浮窗。");
        ImGui.Separator();
        ImGui.TextUnformatted("主題外觀");
        if (ImGui.BeginTable("XaiverThemeModes", 2, ImGuiTableFlags.SizingStretchSame))
        {
            try
            {
                DrawMode("晝出", AppearanceCatalog.Day);
                DrawMode("夜幕", AppearanceCatalog.Night);
            }
            finally { ImGui.EndTable(); }
        }

        ImGui.Spacing();
        DrawThemeSelector();
        ImGui.Spacing();
        ImGui.TextUnformatted("整體配色");
        ImGui.TextWrapped("選色票時，主題底色、面板和邊框會一起染色。第一枚是主題原色；教學高亮另行設定。");
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var accentColumns = Math.Clamp((int)((Math.Max(0, ImGui.GetContentRegionAvail().X) + gap) / (37 + gap)),
            1, AccentChoices.Length);
        for (var i = 0; i < AccentChoices.Length; i++)
        {
            if (i % accentColumns != 0) ImGui.SameLine();
            DrawAccent(AccentChoices[i].Rgb, AccentChoices[i].Label);
        }
        ImGui.Spacing();

        if (ImGui.Button("恢復預設外觀"))
        {
            configuration.Appearance = "Neutral";
            configuration.AppearanceVariant = AppearanceCatalog.Night;
            configuration.AppearanceAccent = 0;
            configuration.UseGlassBackground = true;
            configuration.UseNativeGlass = true;
            configuration.AppearanceDensity = XaiverSurfaceStyle.DefaultDensityPercent;
            configuration.AppearanceDensityCustomized = false;
            configuration.FloatingControlDensity = XaiverFloatingGlass.DefaultDensityPercent;
            configuration.FloatingFollowTheme = true;
            ApplyTheme();
        }
        ImGui.Separator();

        var showDiagnostics = configuration.ShowAdvancedDiagnostics;
        if (ImGui.Checkbox("顯示進階診斷", ref showDiagnostics))
        {
            configuration.ShowAdvancedDiagnostics = showDiagnostics;
            if (!showDiagnostics) XaiverLiveDiagnostics.Retained.Clear();
            configuration.Save();
        }

    }

    private void DrawSurfacePreview()
    {
        var opacity = XaiverSurfaceStyle.MattePanelOpacity(SelectedLook,
            XaiverSurfaceStyle.Density(configuration.DensityFor(SelectedLook)));
        if (!ImGui.BeginTable("##XaiverSurfacePreview", 2, ImGuiTableFlags.SizingStretchSame)) return;
        try
        {
            ImGui.TableNextColumn();
            Paint("亮背景", XaiverColor.White);
            ImGui.TableNextColumn();
            Paint("暗背景", XaiverColor.Black);
        }
        finally { ImGui.EndTable(); }

        void Paint(string label, XaiverColor background)
        {
            var width = ImGui.GetContentRegionAvail().X;
            if (!float.IsFinite(width) || width < 16) return;
            var bounds = new Vector2(width, ImGui.GetFrameHeight() + 8);
            var p = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(p, p + bounds, background.ToAbgr(), 5);
            var fill = XaiverSurfaceStyle.Composite(SelectedLook.Background, background, opacity);
            draw.AddRectFilled(p + new Vector2(3), p + bounds - new Vector2(3), fill.ToAbgr(), 5);
            if (SelectedLook.IsMetallic)
                XaiverWindowSurface.DrawMatteWash(draw, p + new Vector2(3), p + bounds - new Vector2(3), 5, XaiverSurfaceStyle.MatteTint(SelectedLook));
            draw.AddText(p + new Vector2(9, 5), SelectedLook.Label.ToAbgr(), label);
            ImGui.Dummy(bounds);
        }
    }

    private void DrawThemeSelector()
    {
        var theme = AppearanceCatalog.ThemeFor(configuration.Appearance);
        var availableWidth = ImGui.GetContentRegionAvail().X;
        if (!float.IsFinite(availableWidth) || availableWidth < 1) return;
        ImGui.TextUnformatted("主題配色");
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var quickSize = MathF.Min(availableWidth, MathF.Max(28f, ImGui.GetFrameHeight()));
        var quickColumns = Math.Clamp((int)((availableWidth + gap) / (quickSize + gap)),
            1, AppearanceCatalog.Themes.Count);
        for (var i = 0; i < AppearanceCatalog.Themes.Count; i++)
        {
            if (i % quickColumns != 0) ImGui.SameLine();
            var option = AppearanceCatalog.Themes[i];
            var name = UiZhTw.LookFamilyName(option.Family);
            var palette = AppearanceCatalog.ResolveDisplay(option.Family,
                SelectedLook.IsLight ? AppearanceCatalog.Day : AppearanceCatalog.Night, 0);
            if (ImGui.Button($"##QuickTheme-{option.Family}", new Vector2(quickSize)) && option != theme)
                Select(option);
            if (quickSize >= 16)
            {
                var selected = option == theme;
                var center = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) * .5f;
                var draw = ImGui.GetWindowDrawList();
                var radius = quickSize * .27f;
                draw.AddCircleFilled(center, radius, palette.Accent.ToAbgr());
                draw.AddCircle(center, radius + 2f,
                    (selected ? SelectedLook.Label : SelectedLook.Separator).ToAbgr(), 0, selected ? 2f : 1f);
                if (selected && quickSize >= 24)
                {
                    draw.AddLine(center + new Vector2(-4, 0), center + new Vector2(-1, 3), palette.OnAccent.ToAbgr(), 2);
                    draw.AddLine(center + new Vector2(-1, 3), center + new Vector2(5, -4), palette.OnAccent.ToAbgr(), 2);
                }
            }
            if (ImGui.IsItemHovered() || ImGui.IsItemFocused()) ImGui.SetTooltip(name);
        }
        ImGui.Spacing();

        var minimum = MathF.Max(110, ImGui.CalcTextSize("黑金紫晶").X + 2 * ImGui.GetStyle().FramePadding.X + 18);
        var columns = AppearanceCatalog.ThemeCardColumns(availableWidth, minimum, gap);
        var cardWidth = MathF.Max(1, MathF.Floor((availableWidth - gap * (columns - 1)) / columns));
        var cardHeight = MathF.Max(48, ImGui.GetFrameHeight() + 18);
        for (var i = 0; i < AppearanceCatalog.Themes.Count; i++)
        {
            if (i % columns != 0) ImGui.SameLine();
            var option = AppearanceCatalog.Themes[i];
            var selected = option == theme;
            var label = UiZhTw.LookFamilyName(option.Family);
            var palette = AppearanceCatalog.ResolveDisplay(option.Family,
                SelectedLook.IsLight ? AppearanceCatalog.Day : AppearanceCatalog.Night, 0);
            ImGui.PushID(option.Family);
            ImGui.PushStyleColor(ImGuiCol.Button, (selected ? palette.Accent : palette.SecondaryBackground).ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, (selected ? palette.Accent : palette.TertiaryBackground).ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, (selected ? palette.Accent : palette.TertiaryBackground).ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.Text, (selected ? palette.OnAccent : palette.Label).ToAbgr());
            ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new Vector2(.5f, .25f));
            var clicked = ImGui.Button(label, new Vector2(cardWidth, cardHeight));
            ImGui.PopStyleVar();
            ImGui.PopStyleColor(4);
            var draw = ImGui.GetWindowDrawList();
            var p = ImGui.GetItemRectMin();
            var q = ImGui.GetItemRectMax();
            var rounding = ImGui.GetStyle().FrameRounding;
            draw.AddRect(p + Vector2.One, q - Vector2.One,
                (selected ? palette.OnAccent.WithAlpha(.65f) : palette.Separator).ToAbgr(), rounding);
            if (cardWidth >= 52)
            {
                var swatches = new[] { palette.Background, palette.SecondaryBackground, palette.Separator, palette.Accent };
                for (var swatch = 0; swatch < swatches.Length; swatch++)
                {
                    var x = p.X + (cardWidth - 40) * .5f + swatch * 11;
                    var a = new Vector2(x, q.Y - 13);
                    var b = a + new Vector2(7);
                    draw.AddRectFilled(a, b, swatches[swatch].WithAlpha(1).ToAbgr(), 2);
                    draw.AddRect(a, b, (selected ? palette.OnAccent : palette.Label).WithAlpha(.64f).ToAbgr(), 2);
                }
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(option.Description);
            if (clicked && !selected) Select(option);
            ImGui.PopID();
        }

        ImGui.TextWrapped(theme.Description);
        ImGui.TextDisabled($"目前外觀：{UiZhTw.LookName(SelectedLook.Name)}");

        void Select(AppearanceTheme option)
        {
            configuration.Appearance = AppearanceCatalog.SelectFamily(option.Family, configuration.Appearance,
                configuration.AppearanceVariant);
            ApplyTheme();
            theme = option;
        }
    }

    private void DrawMode(string title, int mode)
    {
        ImGui.TableNextColumn();
        var selected = SelectedLook.IsLight == (mode == AppearanceCatalog.Day);
        if (selected)
        {
            var look = SelectedLook;
            ImGui.PushStyleColor(ImGuiCol.Button, look.Accent.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.Text, look.OnAccent.ToAbgr());
            ImGui.PushStyleColor(ImGuiCol.Border, look.Separator.ToAbgr());
            if (look.IsMetallic)
            {
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, look.Accent.ToAbgr());
                ImGui.PushStyleColor(ImGuiCol.ButtonActive, look.Accent.ToAbgr());
            }
        }
        var clicked = ImGui.Button(title, new Vector2(-1, 30));
        if (selected) ImGui.PopStyleColor(SelectedLook.IsMetallic ? 5 : 3);
        if (clicked && !selected)
        {
            configuration.AppearanceVariant = mode;
            ApplyTheme();
        }
    }

    private void DrawAccent(uint rgb, string label)
    {
        ImGui.PushID(label);
        if (ImGui.InvisibleButton("##Accent", new Vector2(37, 37)) && configuration.AppearanceAccent != rgb)
        {
            configuration.AppearanceAccent = rgb;
            ApplyTheme();
        }
        var center = ImGui.GetItemRectMin() + new Vector2(18.5f);
        var draw = ImGui.GetWindowDrawList();
        var fill = rgb == 0 ? AppearanceCatalog.ResolveDisplay(configuration.Appearance, configuration.AppearanceVariant, 0).Accent : XaiverColor.FromHex(rgb);
        draw.AddCircleFilled(center, 11, fill.ToAbgr());
        if (configuration.AppearanceAccent == rgb)
        {
            draw.AddCircle(center, 15, SelectedLook.Label.ToAbgr(), 24, 2);
            var ink = XaiverColor.ContrastRatio(XaiverColor.White, fill) >= XaiverColor.ContrastRatio(XaiverColor.Black, fill)
                ? XaiverColor.White : XaiverColor.Black;
            draw.AddLine(center + new Vector2(-4, 0), center + new Vector2(-1, 3), ink.ToAbgr(), 2);
            draw.AddLine(center + new Vector2(-1, 3), center + new Vector2(5, -4), ink.ToAbgr(), 2);
        }
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(label);
            ImGui.EndTooltip();
        }
        ImGui.PopID();
    }

    private XaiverLook ResolveLook() =>
        AppearanceCatalog.ResolveDisplay(configuration.Appearance, configuration.AppearanceVariant, configuration.AppearanceAccent);

    private void ApplyTheme()
    {
        SelectedLook = ResolveLook();
        configuration.Save();
    }

    private readonly System.Collections.Generic.Dictionary<string, int> scaleDrafts = new();

    private void DrawScale(string label, Func<int> get, Action<int> set, bool applyOnRelease = false)
    {
        var value = scaleDrafts.TryGetValue(label, out var draft) ? draft : XaiverPresentationOptions.ScalePercent(get());
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderInt($"##XaiverScale{label}", ref value, XaiverPresentationOptions.MinScale,
            XaiverPresentationOptions.MaxScale, $"{label}：%d%%"))
        {
            if (applyOnRelease) scaleDrafts[label] = value;
            else set(value);
        }
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            if (scaleDrafts.Remove(label, out var committed)) set(committed);
            configuration.Save();
        }
    }

    private void DrawOverlayVisibility(string label, XaiverOverlayVisibilityMode mode,
        Action<XaiverOverlayVisibilityMode> set)
    {
        mode = XaiverOverlayVisibility.Normalize(mode);
        string Label(XaiverOverlayVisibilityMode value) => value switch
        {
            XaiverOverlayVisibilityMode.CombatOnly => "僅戰鬥中顯示",
            XaiverOverlayVisibilityMode.DutyOnly => "僅副本內顯示",
            XaiverOverlayVisibilityMode.CombatOrDuty => "戰鬥中或副本內顯示",
            _ => "始終顯示",
        };
        if (!ImGui.BeginCombo(label, Label(mode))) return;
        try
        {
            foreach (var value in Enum.GetValues<XaiverOverlayVisibilityMode>())
            {
                if (ImGui.Selectable(Label(value), value == mode) && value != mode)
                {
                    set(value);
                    configuration.Save();
                }
                if (value == mode) ImGui.SetItemDefaultFocus();
            }
        }
        finally { ImGui.EndCombo(); }
    }

    private void DrawQuickPanelSettings()
    {
        ImGui.TextUnformatted("視窗開關");
        var showControl = ControlVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示小型控制", ref showControl)) ChangeControlVisible?.Invoke(showControl);
        var showFloating = FloatingVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示懸浮窗", ref showFloating)) SetFloating?.Invoke(showFloating);
        var showJobCombatOptions = JobCombatOptionsVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示戰技懸浮窗", ref showJobCombatOptions))
            ChangeJobCombatOptionsVisible?.Invoke(showJobCombatOptions);
        ImGui.TextDisabled("兩個懸浮窗預設開啟；切換職業時沿用設定。");
        var showHud = HudVisible?.Invoke() == true;
        if (ImGui.Checkbox("顯示技能 HUD", ref showHud)) ChangeHudVisible?.Invoke(showHud);
        ImGui.SameLine();
        if (ImGui.Button("定位／預覽技能 HUD")) LocateHud?.Invoke();
        ImGui.TextDisabled("顯示公共冷卻、下一招與近期技能；無候選時仍顯示等待狀態。定位預覽不啟動循環。");
        ImGui.Separator();
        ImGui.TextUnformatted("浮層顯示條件");
        ImGui.TextWrapped("各視窗獨立設定，全職業共用。登入且角色已進入遊戲才顯示；登出、角色選擇及轉場自動隱藏。自動隱藏只影響畫面，不會關閉視窗、停止循環或重設時間軸；手動關閉的行為不變。");
        DrawOverlayVisibility("小型控制##ControlVisibility", configuration.ControlVisibility, v => configuration.ControlVisibility = v);
        DrawOverlayVisibility("懸浮窗##FloatingVisibility", configuration.FloatingVisibility, v => configuration.FloatingVisibility = v);
        DrawOverlayVisibility("戰技懸浮窗##JobCombatVisibility", configuration.JobCombatVisibility, v => configuration.JobCombatVisibility = v);
        DrawOverlayVisibility("技能 HUD##HudVisibility", configuration.HudVisibility, v => configuration.HudVisibility = v);
        ImGui.TextDisabled("僅副本內：包含副本準備及團滅後。手動定位技能 HUD 可暫時預覽；離線僅顯示定位文字，不讀取即時資料。");
        ImGui.Separator();
        ImGui.TextUnformatted("視窗與技能提示");
        Toggle("技能 HUD 顯示下一招與預計目標", configuration.HudShowNextAction, v => configuration.HudShowNextAction = v);
        Toggle("鎖定技能 HUD 位置與尺寸", configuration.HudLocked, v => configuration.HudLocked = v);
        Toggle("技能 HUD 滑鼠穿透", configuration.HudClickThrough, v => configuration.HudClickThrough = v);
        Toggle("鎖定小型控制位置與尺寸", configuration.ControlLocked, v => configuration.ControlLocked = v);
        ImGui.TextWrapped("滑鼠穿透時，可從這裡或用 /xaiver hud 關閉視窗。小型控制鎖定後仍可點按按鈕。");
        var barHeight = XaiverSystemOptions.GcdBarHeight(configuration.GcdBarHeight);
        var customBar = barHeight != 0;
        if (ImGui.Checkbox("自訂公共冷卻列高度", ref customBar))
        {
            configuration.GcdBarHeight = customBar ? 16 : 0;
            configuration.Save();
            barHeight = configuration.GcdBarHeight;
        }
        if (customBar)
        {
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderInt("##GcdBarHeight", ref barHeight, XaiverSystemOptions.MinBarHeight,
                XaiverSystemOptions.MaxBarHeight, "公共冷卻列高度：%d"))
                configuration.GcdBarHeight = barHeight;
            if (ImGui.IsItemDeactivatedAfterEdit()) configuration.Save();
        }
        ImGui.Separator();
        ImGui.TextUnformatted("時間軸顯示");
        Toggle("鎖定時間軸視窗位置與尺寸", configuration.TimelineLocked, v => configuration.TimelineLocked = v);
        Toggle("戰鬥紀錄只在戰鬥中顯示", configuration.TimelineRecordCombatOnly, v => configuration.TimelineRecordCombatOnly = v);
        Toggle("戰鬥紀錄只在循環啟用時顯示", configuration.TimelineRecordActiveOnly, v => configuration.TimelineRecordActiveOnly = v);
        Toggle("戰鬥紀錄顯示能力（oGCD）", configuration.TimelineRecordShowAbilities, v => configuration.TimelineRecordShowAbilities = v);
        DrawScale("戰鬥紀錄列高", () => configuration.TimelineRecordRowScale, v => configuration.TimelineRecordRowScale = v);
        ImGui.TextWrapped("只調整戰鬥紀錄的顯示，不改變紀錄資料、已載入的時間軸或起手。");
        ImGui.Separator();
        ImGui.TextUnformatted("小型控制內容");
        var cooldown = configuration.QuickShowCooldown;
        var trace = configuration.QuickShowTrace;
        if (ImGui.Checkbox("顯示公共冷卻", ref cooldown))
        {
            configuration.QuickShowCooldown = cooldown;
            configuration.Save();
        }
        if (ImGui.Checkbox("顯示最近送出的技能", ref trace))
        {
            configuration.QuickShowTrace = trace;
            configuration.Save();
        }
        var pressFeedback = configuration.ShowSkillPressFeedback;
        if (ImGui.Checkbox("顯示技能按下動畫", ref pressFeedback))
        {
            configuration.ShowSkillPressFeedback = pressFeedback;
            configuration.Save();
        }
        ImGui.TextWrapped("技能送出後，對應熱鍵格會短暫亮起兩到三次。只顯示按壓效果，不會重複施放或模擬鍵鼠輸入。");
    }

    private void DrawTab(string title, Action draw)
    {
        var selectedBySearch = requestedTab == title;
        if (!ImGui.BeginTabItem(title, selectedBySearch ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) return;
        if (selectedBySearch) requestedTab = null;
        try
        {
            if (!Plugin.UsesNativeGlass) { draw(); return; }
            var visible = XaiverWindowSurface.BeginRegion($"##SettingsBody{title}", new Vector2(0, 0), true, 0.38f);
            try { if (visible) draw(); }
            finally { ImGui.EndChild(); }
        }
        finally { ImGui.EndTabItem(); }
    }
}
