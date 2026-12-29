using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Dalamud.Game.ClientState.Conditions;
using System.Numerics;
using Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility;
using Dalamud.Interface.ImGuiFileDialog;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed class ActionTimelineWindow : Window
{
    private readonly XaiverAppearance appearance;
    private readonly XaiverTimelinePlayback playback;
    private readonly CombatAutoRotation rotation;
    private readonly Configuration configuration;
    private string importStatus = "";
    private bool useBardSettings;
    private bool useHudSettings;
    private bool useLiveSkills;
    private bool useJobOptions;
    private bool auditUndoneOnly;
    private string exportStatus = "";
    private List<XaiverTimelineExecutor.PreflightFinding>? preflight;
    private readonly FileDialogManager dialogs = new();
    private readonly XaiverTimelineEditorPanel editor = new();
    private readonly XaiverJobOpenerWorkspace jobOpeners;
    private string? loadedSource;
    private long referenceStart;
    private IReadOnlyList<XaiverTimelineCue> referenceCues = [];
    private readonly List<(Guid Id, XaiverTimelinePlan Plan, string Source, XaiverTimelineFileOrigin? Origin)> recentPlans = new();
    private Guid? pendingRecentDelete;
    private string recentDeleteError = "";
    private int raidTrigger, raidActionMode, raidSkillRow;
    private uint raidDraftJob;
    private bool raidOptionBatch;
    private string raidSkillSearch = "";
    private readonly Dictionary<string, bool> raidOptionDraft = new(StringComparer.Ordinal);
    private bool selectInlineEditor;
    private bool fitOnOpen = true;

    internal ActionTimelineWindow(XaiverAppearance appearance,
        XaiverTimelinePlayback playback, CombatAutoRotation rotation, Configuration configuration, XaiverJobOpenerWorkspace jobOpeners)
        : base("Xaiver時間軸###XaiverCombatTimeline")
    {
        this.appearance = appearance;
        editor.TabAppearance = appearance;
        this.playback = playback;
        editor.DraftMutated=()=>playback.CancelDrkContinuous("已開啟或修改時間軸草稿，黑騎連續戰鬥授權已撤銷。");
        this.rotation = rotation;
        editor.CanReleaseOpening=()=>rotation.CanReleaseDrkTeamOpening;
        editor.ReleaseOpening=rotation.TryReleaseDrkTeamOpening;
        this.configuration = configuration;
        editor.InitializeActLive(configuration);
        this.jobOpeners = jobOpeners;
        Flags |= ImGuiWindowFlags.NoBackground;
        Size = new Vector2(1560, 870);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(560, 400), MaximumSize = new Vector2(2400, 1600) };
        SizeCondition = ImGuiCond.Always;
    }

    internal void TickActLive(long now, uint entity, uint territory) => editor.TickActLive(now, entity, territory);
    internal XaiverActLiveSession.Snapshot? ActSnapshot() => editor.ActSnapshot();
    internal void StopActLive() => editor.StopActLive();

    public override void OnOpen() => fitOnOpen = true;

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        var scale = MathF.Max(.01f, ImGuiHelpers.GlobalScale);
        var em = ImGui.GetFontSize();
        // Minimum comfortable content width of 81 em plus four column paddings,
        // outer margins, and the scrollbar. Refit on open, never on each frame.
        var fit = XaiverTimelineWindowFit.Measure(viewport.WorkSize, em, scale);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = Vector2.Min(new Vector2(560, 400), fit),
            MaximumSize = Vector2.Max(fit, (viewport.WorkSize - new Vector2(24)) / scale),
        };
        Size = fitOnOpen ? fit : null;
        if (fitOnOpen)
        {
            ImGui.SetNextWindowPos(viewport.WorkPos + (viewport.WorkSize - fit * scale) * .5f, ImGuiCond.Always);
            fitOnOpen = false;
        }
    }

    public override void OnClose() { editor.OnActLiveWindowClosed(); XaiverTimelineNoticeOverlay.Preview=false; }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f, minimumOpacity: .95f);
        dialogs.Draw();
        var selectOpener = editor.ConsumeOpenerRequest();
        if (selectOpener) selectInlineEditor = false;
        if (!ImGui.BeginTabBar("XaiverTimelineTabsOuterEditorRight")) return;
        try
        {
            if (editor.BeginReadableEditorTab("時間軸規劃", ImGuiTabItemFlags.None))
            {
                try { DrawPlan(); } finally { ImGui.EndTabItem(); }
            }
            if (editor.BeginReadableEditorTab("時間軸編輯", ImGuiTabItemFlags.None))
            {
                try { DrawEditing(); } finally { ImGui.EndTabItem(); }
            }
            if (editor.BeginReadableEditorTab("自訂起手", selectOpener ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None))
            {
                try { DrawOpener(); } finally { ImGui.EndTabItem(); }
            }
            if (editor.BeginReadableEditorTab("執行對照", ImGuiTabItemFlags.None))
            {
                try { DrawExecutionJournal(); } finally { ImGui.EndTabItem(); }
            }
            if (editor.BeginReadableEditorTab("診斷", ImGuiTabItemFlags.None))
            {
                try { DrawDiagnostics(); } finally { ImGui.EndTabItem(); }
            }
            var editorFlags = ImGuiTabItemFlags.Trailing | ImGuiTabItemFlags.NoReorder;
            if (selectInlineEditor) editorFlags |= ImGuiTabItemFlags.SetSelected;
            if (editor.BeginReadableEditorTab("Xaiver 時間軸編輯器", editorFlags))
            {
                selectInlineEditor = false;
                try { editor.Draw(dialogs, loadedSource, ApplyEditorDraft); } finally { ImGui.EndTabItem(); }
            }
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawCurrentDutyShortcut()
    {
        var context = XaiverTimelineObservation.Context();
        var observation = XaiverTimelineQuickMode.ObservationSource(context.Territory);
        if (!context.IsValid || observation is null) return;
        bool busy = playback.IsArmed || playback.IsAutoFollowEnabled || playback.InProgress ||
            Plugin.TimelineExecutor.RetryPending || Plugin.TimelineExecutor.Active || referenceStart != 0 ||
            Plugin.Condition[ConditionFlag.InCombat];
        ImGui.BeginDisabled(busy);
        try
        {
            if (ImGui.Button("依目前副本載入觀察（只提示）")) LoadQuickPlan(observation);
        }
        finally { ImGui.EndDisabled(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("只載入目前副本的唯讀觀察，不會自動預備或施放技能。");
    }

    private void LoadQuickPlan(string source, XaiverTimelineFileOrigin? origin = null)
    {
        if (playback.IsArmed || playback.IsAutoFollowEnabled || playback.InProgress ||
            Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending || referenceStart != 0 ||
            Plugin.Condition[ConditionFlag.InCombat]) return;
        try
        {
            var plan = XaiverTimelinePlan.Parse(source);
            if (!XaiverTimelineQuickMode.IsPassive(plan)) { importStatus = "此捷徑只允許唯讀觀察。"; return; }
            if (!ApplyEditedPlan(plan, source, origin: origin)) importStatus = "請先停止原時間軸。";
        }
        catch (FormatException ex) { importStatus = ex.Message; }
    }

    private void OpenTimelineFile()
    {
        dialogs.OpenFileDialog("選擇時間軸", ".json,.ptl", (accepted, path) =>
        {
            if (!accepted) return;
            try
            {
                var (source, origin) = XaiverTimelineEditorData.ReadTimelineFile(path);
                LoadPlan(source, origin);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
            { importStatus = "無法讀取檔案，請確認檔案可開啟且使用 UTF-8。"; }
            catch (FormatException ex) { importStatus = ex.Message; }
        });
    }

    private void DrawPlan()
    {
        DrawCurrentDutyShortcut();
        XaiverTimelineNoticeOverlay.DrawSettings(configuration);
        var state = XaiverTimelineOverview.State(playback, Plugin.TimelineExecutor.RetryPending, referenceStart != 0);
        if (playback.Plan is { } current)
        {
            DrawCueText($"{state}　｜　{current.Title}");
            if (current.Warnings.Count > 0)
                ImGui.TextUnformatted($"匯入與播放警告 {current.Warnings.Count} 項，請見「診斷」。");
            if (current.ExecutesOpener && preflight is { Count: > 0 } checks)
            {
                var errors = checks.Count(row => XaiverOpenerValidation.BlocksArming(row.Issue));
                ImGui.TextUnformatted($"起手檢查：{errors} 項錯誤、{checks.Count - errors} 項提醒，請見「診斷」。");
            }
            if (playback.IsUcobPldStAutoMitigation)
                ImGui.TextWrapped("騎士 ST 自動減傷已啟用，請保持面板開啟。");
            if (playback.IsAutoHintEnabled)
                ImGui.TextWrapped("僅提示，不會施放技能。");
            if (playback.IsArmed || (!playback.IsAutoFollowEnabled && playback.Status != "已載入，尚未啟動。"))
                DrawCueText(playback.Status);
            if (current.ExecutesOpener && Plugin.TimelineExecutor.Status.Length != 0)
                DrawCueText(Plugin.TimelineExecutor.Status);
            if (playback.InProgress) ImGui.TextUnformatted($"當前時間　{FormatTime(playback.Elapsed)}");
            DrawPlaybackControls(current);
            foreach (var cue in playback.Recent.Take(3))
                DrawCueText($"{FormatTime(cue.At)}　{CueLabel(cue)}");

            ImGui.Separator();
        }
        else ImGui.TextUnformatted("尚未載入　｜　請選擇 JSON 或 PTL 檔案。");

        ImGui.TextDisabled("完整黑騎 V3：匯入／載入即允許本次副本連續執行；草稿預覽不啟用。");
        if (ImGui.Button("匯入 JSON 檔")) OpenTimelineFile();
        ImGui.SameLine();
        if (ImGui.Button("從剪貼簿載入 JSON")) LoadPlan(ImGui.GetClipboardText());
        if (playback.Plan is not null)
        {
            ImGui.SameLine();
            if (ImGui.Button("卸載時間軸")) UnloadPlan();
        }
        if (importStatus.Length != 0) DrawCueText(importStatus);
        if (recentPlans.Count != 0) ImGui.TextDisabled("切換或修改已匯入的規劃，請到「時間軸編輯」。");
    }

    private void DrawEditing()
    {
        ImGui.TextWrapped("修改已匯入的時間軸，請按清單中的「編輯」。清單只保留到本次遊戲結束。");
        DrawRecentPlans();
        DrawRecentDeleteDialog();
        if (importStatus.Length != 0) DrawCueText(importStatus);
        if (playback.Plan is not { } plan) return;
        if (plan.IsObservedRaidPreview && !plan.IsUcobDrkStMitigation && !playback.IsArmed)
            DrawRaidApplication(plan);
        if (plan.Countdown.Count > 0 && ImGui.TreeNode(plan.ExecutesOpener ? "倒數起手動作" : "倒數手動清單（不自動播放）"))
        {
            foreach (var note in plan.Countdown)
                DrawCueText($"倒數剩 {note.RemainingMs / 1000d:0.###} 秒　{note.Label}");
            ImGui.TreePop();
        }
        if (ImGui.TreeNode("瞭解規劃中的提示"))
        {
            // Sample only a bounded number of preview rows; all enabled cues still run.
            for (var i = 0; i < Math.Min(40, plan.Preview.Count); i++)
            {
                var cue = plan.Preview[i];
                DrawCueText(plan.Format == "Xaiver 編輯器" ? $"{FormatTime(cue.At)}　{CueLabel(cue)}" : $"• {CueLabel(cue)}");
            }
            if (plan.Preview.Count > 40) ImGui.TextDisabled("此處只預覽前 40 個節點。");
            ImGui.TreePop();
        }
    }

    private void DrawDiagnostics()
    {
        ImGui.TextWrapped("支援 相容 PTL、傳統觸發軸及 Xaiver 編輯器 JSON。讀條條件預設比對目前選取的敵人；可在時間軸明確指定 NPC 名稱 ID。");
        ImGui.TextWrapped("停止、死亡、團滅或換區不會卸載時間軸。僅本次遊戲開啟期間保留；重開遊戲後不會自動載入。");
        if (ImGui.TreeNode("支援的職業節點"))
        {
            foreach (var node in XaiverTimelineJobNodes.Supported) DrawCueText($"{node.Label}（{node.Type}）：{node.Description}");
            ImGui.TreePop();
        }
        if (playback.Plan is not { } plan) return;
        DrawCueText($"已載入：{plan.Title}｜{plan.Format}｜{plan.CueCount} 個提示或職業節點");
        ImGui.TextDisabled($"職業：{(plan.Job == 0 ? "不限" : plan.Job.ToString())}　區域：{(plan.Territory == 0 ? "不限" : plan.Territory.ToString())}");
        if (plan.Warnings.Count > 0 && ImGui.TreeNode($"匯入與播放警告（{plan.Warnings.Count}）"))
        {
            foreach (var warning in plan.Warnings) DrawCueText(warning);
            ImGui.TreePop();
        }
        foreach (var cue in playback.Recent) DrawCueText($"{FormatTime(cue.At)}　{CueLabel(cue)}");
        if (plan.UcobPldStMitigationVersion == 4)
            foreach (var row in plan.UcobPldStDefenses)
                DrawCueText($"P{row.Phase}｜讀條 {row.Cast} 第 {row.Ordinal} 次 → {XaiverUcobDefenseEditor.Name(row.Action)}（僅確定打你）");
        if (plan.ExecutesOpener && preflight is { Count: > 0 } report)
        {
            for (var i = 0; i < Math.Min(report.Count, 20); i++)
            {
                var finding = report[i];
                DrawCueText((XaiverOpenerValidation.BlocksArming(finding.Issue) ? "錯誤｜" : "提醒｜") + finding.Describe());
            }
            if (report.Count > 20) DrawCueText($"另有 {report.Count - 20} 項未列出。");
        }
        if (playback.IsArmed || !playback.IsAutoFollowEnabled) DrawCueText(playback.Status);
        if (plan.ExecutesOpener && Plugin.TimelineExecutor.Status.Length != 0)
            DrawCueText(Plugin.TimelineExecutor.Status);
    }

    internal static string DrkActivationStatus(XaiverTimelinePlayback pb,XaiverTimelinePlan plan)
    {
        if(!ReferenceEquals(pb.Plan,plan))return "原生減傷設定存在；此草稿尚未套用。";
        if(pb.IsDrkPendingLoad)return "已允許：等待指定副本、完整八人隊伍、原循環與脫戰；目前不送技。";
        if(!pb.IsDrkContinuousEnabled)return "未啟用／已取消；目前不送技。";
        return pb.DrkContinuousStage switch
        {
            XaiverDrkContinuousStage.ActivePull=>"本場執行已啟用：23 條原生安排仍依真實讀條、對象、合法技能核對。",
            XaiverDrkContinuousStage.AwaitRotationAfterWipe=>"已確認團滅；等待原循環重新啟用、脫戰及新進戰。",
            XaiverDrkContinuousStage.AwaitWipeAfterDeath or XaiverDrkContinuousStage.AwaitWipeAfterCombatEnd=>"本場已停止送技；只等待確認原生團滅。",
            XaiverDrkContinuousStage.Intermission=>"原本場過場觀察中；等待原循環，不另開新場。",
            _=>"已允許：等待確認脫戰後新進戰，目前未送技。"
        };
    }

    private void DrawPlaybackControls(XaiverTimelinePlan plan, bool simple = false)
    {
        if (simple && !XaiverTimelineQuickMode.IsPassive(plan)) return;
        if (!simple && plan.ExecutesOpener && ImGui.Button("檢查起手 ID")) RunPreflight(plan);
        if (!simple && !playback.IsArmed && XaiverTimelineObservation.Context().Job == 23)
            ImGui.Checkbox("允許這場戰鬥使用時間軸指定的詩人歌長", ref useBardSettings);
        if (!simple && !playback.IsArmed && !plan.ReferenceOnly && plan.Preview.Any(c => c.HudVisible.HasValue))
            ImGui.Checkbox("允許本場節點切換戰技懸浮窗", ref useHudSettings);
        if (!simple && !playback.IsArmed && !XaiverTimelinePlayback.SupportsDrkContinuous(plan) && !playback.IsDrkContinuousEnabled && !plan.ReferenceOnly && !plan.ExecutesOpener && plan.HasLiveSkillNodes && !plan.IsUcobPldStMitigation)
            ImGui.Checkbox("允許本場時間軸送出佇列技能", ref useLiveSkills);
        if (!simple && !playback.IsArmed && !plan.ReferenceOnly && plan.HasJobOptionNodes)
            ImGui.Checkbox("允許本場時間軸切換戰技選項", ref useJobOptions);
        if (!simple && plan.CanAutoFollowHints && !playback.IsArmed && !playback.IsAutoHintEnabled && !Plugin.TimelineExecutor.RetryPending &&
            ImGui.Button("自動跟隨戰鬥（只提示）"))
        {
            if (playback.EnableAutoHints(XaiverTimelineObservation.Context(), Plugin.Condition[ConditionFlag.InCombat]))
                importStatus = "";
            else
                importStatus = "請先脫戰，並確認時間軸指定的職業及副本與目前相同。";
        }
        if (!simple && plan.IsUcobDrkStMitigation)
        {
            if(XaiverTimelinePlayback.SupportsDrkContinuous(plan))
            {
                ImGui.TextWrapped($"{plan.UcobDrkStAssignments.Count} 條原生減傷是實戰安排；{plan.UcobDrkReferenceCueCount} 條戰報行為組仍只供參考。明確載入／驗證並套用即允許本次絕巴哈連續戰鬥，不需另勾或預備。只在正確 LV70 黑騎、八人隊伍、循環開啟、脫戰後全新進戰及實際王讀條核對時送技；不會開啟循環、切目標或在副本外送技。");
                DrawCueText(DrkActivationStatus(playback,plan));
                if(!playback.HasDrkAuthorization)
                    ImGui.TextWrapped("目前未啟用；如需重新允許，請重新匯入／載入或驗證並套用本份時間軸。");
            }
            else
                ImGui.TextWrapped("本軸以實際王讀條、階段及受擊對象同步，不以開戰後固定秒數強制放招。需 LV70、絕巴哈暗黑騎士；勾選允許技能才會送出。");

            if (plan.UcobDrkStAssignments.Any(XaiverUcobDrkMitigation.IsGoldenSolo))
                ImGui.TextWrapped($"本草稿保留 P5 第 {plan.UcobDrkStAssignments.Single(XaiverUcobDrkMitigation.IsGoldenSolo).Ordinal} 次死亡輪迴無敵；P4 請用一般減傷。需實際王讀條指向你、指定輪次完整觀察及八人單吃站位確認。不能由插件替你挑釁或移動。");
            else if (plan.UcobDrkStAssignments.Any(a => a.Action == XaiverUcobDrkMitigation.LivingDead))
                ImGui.TextWrapped("本草稿安排 P4 無敵；行屍走肉冷卻 300 秒，P5 預排無敵須改由團隊分工。");
            if (plan.UcobDrkStAssignments.Any(XaiverUcobDrkMitigation.IsGoldenShared))
                ImGui.TextWrapped(plan.UcobDrkStAssignments.Any(a=>a.TeamPlan) ? "V4 共享死亡輪迴：第一、三次；實際雙坦站位確認後依合法插技窗口逐項送出，未確認不送技。" : "共享死亡輪迴：第一、四次；以原生受擊對象為圓心，雙坦皆在內且其他六人離開，未知站位不送出。");
            if (plan.UcobDrkStAssignments.Any(a => a.Recipient == XaiverRaidMitigationRecipient.CoTank))
                ImGui.TextWrapped("盟友黑夜只對原生讀條實際指向的另一坦、確認全隊身份與可用距離才送出，不改目前選取目標。");
            if (ImGui.TreeNode("王技能 → 受擊對象 → 減傷分工"))
            {
                foreach (var row in plan.UcobDrkStAssignments)
                    DrawCueText(XaiverUcobDrkMitigation.Describe(row));
                ImGui.TreePop();
            }
        }
        if (!simple && plan.IsUcobPldStMitigation && !playback.IsArmed && !playback.IsAutoFollowEnabled && !Plugin.TimelineExecutor.RetryPending)
        {
            bool targeted = plan.UcobPldStMitigationVersion >= 2;
            if (plan.UcobPldStMitigationVersion >= 3)
                ImGui.TextWrapped($"此檔團減分工：Morn Afah 第 {string.Join("、", plan.UcobPldStMornOrdinals)} 次嘗試幕簾；未就緒或錯過不改到別輪。確認符合隊伍分工再啟用。");
            if (plan.UcobPldStMitigationVersion == 4 && ImGui.TreeNode("確認各階段減傷分工"))
            {
                foreach (var row in plan.UcobPldStDefenses)
                    DrawCueText($"P{row.Phase}｜{(row.Cast == 9897 ? "雙塔尼亞" : row.Cast == 9910 ? "奈爾" : "巴哈姆特")} 第 {row.Ordinal} 次 → {XaiverUcobDefenseEditor.Name(row.Action)}");
                ImGui.TreePop();
            }
            bool planned = plan.UcobPldStMitigationVersion == 4;
            ImGui.TextWrapped(planned
                ? "P1–P4 依這份檔案的分工，在確認死刑打自己時才嘗試鐵壁、預警或盾陣；雪仇另限 P3。P5 只在指定的分攤輪次嘗試幕簾。不啟動循環、不切目標。"
                : targeted
                    ? "P1–P4 只有讀條明確指向你、忠義至少 50 且技能可用才嘗試盾陣；P5 只嘗試此檔指定的分攤輪次。保持此面板開啟；不啟動循環、不切目標。"
                    : "每場只在確認黃金巴哈首個 Morn Afah 分攤時嘗試一次自身神聖幕簾。需保持此面板開啟並選取王；不啟動循環、不切目標。");
            ImGui.TextWrapped("匯入檔的啟用不保存；請保持面板開啟。");
            if (ImGui.Button(planned ? "自動跟隨戰鬥（騎士 ST 自動減傷）"
                : targeted ? "自動跟隨戰鬥（騎士 ST 盾陣／幕簾）" : "自動跟隨戰鬥（僅騎士 ST 幕簾）"))
            {
                importStatus = !Plugin.IsTraining && playback.EnableUcobPldStAutoMitigation(
                    XaiverTimelineObservation.Context(), Plugin.Condition[ConditionFlag.InCombat])
                    ? ""
                    : "先脫戰，確認目前為騎士、區域為絕巴哈姆特且未開練習模式。";
            }
        }
        if (playback.IsArmed || playback.IsAutoFollowEnabled || playback.HasDrkAuthorization || Plugin.TimelineExecutor.RetryPending)
        {
            if (ImGui.Button(playback.HasDrkAuthorization ? "取消黑騎連續戰鬥授權" : Plugin.TimelineExecutor.RetryPending ? "取消自動重新預備" :
                playback.IsUcobPldStAutoMitigation ? "取消騎士 ST 自動減傷" :
                playback.IsAutoHintEnabled ? "取消自動提示" : "停止執行"))
            {
                if (plan.ExecutesOpener) rotation.Stop("已停止時間軸起手及自動循環。");
                Plugin.TimelineExecutor.Reset();
                playback.Stop();
                importStatus = "";
            }
        }
        else if (plan.ReferenceOnly)
        {
            ImGui.TextWrapped("離線演練：以合併刻度測試提示，不代表實戰同步，不執行任何技能。");
            if (referenceStart == 0 && ImGui.Button("開始離線演練"))
            {
                referenceCues = plan.ReferenceRehearsal();
                referenceStart = Environment.TickCount64;
            }
            if (referenceStart != 0)
            {
                var elapsed = Math.Max(0, Environment.TickCount64 - referenceStart);
                if (ImGui.Button("停止離線演練")) referenceStart = 0;
                DrawCueText($"演練時間：{FormatTime(elapsed)}");
                foreach (var cue in referenceCues.Where(x => x.At <= elapsed).OrderByDescending(x => x.At)
                    .ThenByDescending(x => x.SkillMode).Take(5))
                    DrawCueText($"{FormatTime(cue.At)}　{CueLabel(cue)}");
                if (referenceCues.Count == 0 || elapsed > referenceCues[^1].At + 5000) referenceStart = 0;
            }
        }
        else if (XaiverTimelinePlayback.SupportsDrkContinuous(plan)) { /* explicit loading is the only activation */ }
        else if (!plan.CanArm)
            ImGui.TextDisabled("此時間軸只有倒數手動清單，沒有可預備的播放內容。");
        else if (simple && (XaiverTimelineObservation.Context() is var current &&
            (!current.IsValid || !plan.Matches(current.Job, current.Territory) || Plugin.Condition[ConditionFlag.InCombat])))
            ImGui.TextDisabled("目前無法預備：確認角色、職業及副本相符，並先脫戰。");
        else if (ImGui.Button(simple ? "預備下一場（只提示）" : plan.ExecutesOpener ? "預備下一場自動起手" : "預備下一場戰鬥"))
        {
            bool allowHudForThisPull = !simple && useHudSettings;
            bool allowSkillsForThisPull = !simple && useLiveSkills && rotation.IsEnabled && !Plugin.IsTraining;
            bool askedToUseSkills = !simple && useLiveSkills;
            bool allowJobOptionsForThisPull = !simple && useJobOptions;
            useHudSettings = useLiveSkills = useJobOptions = false;
            if (askedToUseSkills && !allowSkillsForThisPull)
                importStatus = "請先啟用自動或手動循環，並離開純教學模式。";
            else if (plan.ExecutesOpener && Plugin.IsTraining)
                importStatus = "練習模式不會提交技能；請先關閉練習模式。";
            else if ((!plan.ExecutesOpener || RunPreflight(plan)) &&
                     playback.Arm(XaiverTimelineObservation.Context(), Plugin.Condition[ConditionFlag.InCombat], !simple && useBardSettings, allowHudForThisPull, allowSkillsForThisPull, allowJobOptionsForThisPull) &&
                     plan.ExecutesOpener)
            {
                var area = rotation.IsEnabled ? rotation.AreaMode : Plugin.DefaultAreaFor(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0);
                rotation.Start(areaMode: area, automatic: rotation.AutomaticTargeting);
                if (rotation.IsEnabled)
                    Plugin.TimelineExecutor.Arm(plan);
                else
                    playback.Stop("無法啟動自動起手：請確認職業循環已啟用。");
            }
        }
    }

    private void DrawRaidApplication(XaiverTimelinePlan plan)
    {
        if (!ImGui.TreeNode("實戰應用｜讀條觸發技能或戰技選項")) return;
        try
        {
            ImGui.TextWrapped("只在這本絕本確實觀察到指定讀條時觸發。設定後，每次預備仍須另勾允許；未設定的讀條只提示。");
            for (int i = 0; i < plan.RaidBindings.Count; i++)
            {
                var binding = plan.RaidBindings[i];
                DrawCueText($"讀條 #{binding.TriggerAction} → {CueLabel(binding.Cue)}（職業 {binding.Cue.Job}）");
                ImGui.SameLine();
                if (ImGui.SmallButton($"移除##RemoveRaidBinding{i}"))
                {
                    ApplyRaidBindingChange(items => items.RemoveAt(i));
                    return;
                }
            }
            if (loadedSource is not null && plan.RaidBindings.Count > 0 &&
                ImGui.Button("另存實戰應用版"))
            {
                var source = loadedSource;
                dialogs.SaveFileDialog("另存實戰應用版", ".json", "Xaiver-Raid-Application", "json",
                    (accepted, path) =>
                    {
                        if (!accepted) return;
                        try { File.WriteAllText(path, source, new UTF8Encoding(false)); importStatus = "已另存實戰應用版。"; }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        { importStatus = "無法另存實戰應用版。"; }
                    });
            }
            var job = XaiverTimelineObservation.Context().Job;
            if (job == 0 || XaiverRoleLab.Find(job).Row == 0)
            {
                ImGui.TextDisabled("請先登入並切換到要設定的戰鬥職業。");
                return;
            }
            if (raidDraftJob != job)
            {
                raidDraftJob = job;
                raidSkillRow = 0;
                raidSkillSearch = "";
                raidOptionDraft.Clear();
            }
            var role = XaiverRoleLab.Find(job);
            ImGui.TextDisabled($"套用職業：{UiZhTw.Label(role.Code ?? "")}");
            ImGui.InputInt("觸發的首領讀條技能 ID", ref raidTrigger);
            ImGui.Combo("動作", ref raidActionMode, new[] { "加入佇列", "強制使用", "戰技選項（單一／批次）" }, 3);
            if (raidActionMode is 0 or 1)
            {
                var selected = raidSkillRow > 0 && Plugin.DataManager.GetExcelSheet<GameAction>()
                    .TryGetRow((uint)raidSkillRow, out var selectedRow)
                    ? XaiverLocalActionRows.DisplayName(selectedRow) : "點選技能圖示";
                if (ImGui.BeginCombo("要送出的技能", selected, ImGuiComboFlags.HeightLarge))
                {
                    try
                    {
                        ImGui.InputTextWithHint("##RaidSkillSearch", "可依技能名稱或 ID 篩選", ref raidSkillSearch, 96);
                        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
                        var level = XaiverUltimateTimelines.DutyLevel(plan.Territory);
                        var actions = XaiverSkillPanel.GetSkills(role).Where(skill => sheet.TryGetRow(skill.Id, out var row) &&
                            XaiverTimelineExecutor.CanBindLiveRaidAction(row, job) && (level == 0 || row.ClassJobLevel <= level)).ToArray();
                        if (XaiverTimelineEditorPanel.DrawOpenerSkillGrid(actions, (uint)raidSkillRow,
                                UiZhTw.SearchKey(raidSkillSearch), slot: null) is { } skill)
                        {
                            raidSkillRow = (int)skill.Id;
                            ImGui.CloseCurrentPopup();
                        }
                    }
                    finally { ImGui.EndCombo(); }
                }
            }
            if (raidActionMode == 2)
            {
                if (ImGui.RadioButton("單一選項", !raidOptionBatch) && raidOptionBatch)
                {
                    raidOptionBatch = false;
                    if (raidOptionDraft.Count > 1) raidOptionDraft.Clear();
                }
                ImGui.SameLine();
                if (ImGui.RadioButton("批次選項", raidOptionBatch)) raidOptionBatch = true;
                ImGui.TextDisabled("亮是開，暗是關。未設定的選項沿用職業設定。");
                XaiverTimelineJobControls.DrawOptionGrid(job, raidOptionBatch,
                    key => raidOptionDraft.TryGetValue(key, out var value) ? value : null, (key, value) =>
                    {
                        if (value is null) raidOptionDraft.Remove(key);
                        else
                        {
                            if (!raidOptionBatch) raidOptionDraft.Clear();
                            if (raidOptionDraft.Count < 24 || raidOptionDraft.ContainsKey(key))
                                raidOptionDraft[key] = value.Value;
                        }
                    });
            }
            var valid = raidTrigger > 0 && plan.RaidBindings.Count < 64 && (raidActionMode == 2
                ? raidOptionDraft.Count is > 0 and <= 24 : raidSkillRow > 0);
            ImGui.BeginDisabled(!valid);
            try
            {
                if (!ImGui.Button("加入實戰應用節點")) return;
                var action = new JsonObject { ["JobId"] = job };
                if (raidActionMode == 2)
                {
                    var supported = XaiverTimelineJobControls.ForJob(job);
                    var options = new JsonArray();
                    foreach (var (key, enabled) in raidOptionDraft)
                        if (supported.Any(x => x.Key == key))
                            options.Add(new JsonObject { ["Key"] = key, ["Enabled"] = enabled });
                    action["Type"] = "joboptions";
                    action["Options"] = options;
                }
                else
                {
                    var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
                    if (!sheet.TryGetRow((uint)raidSkillRow, out var row) ||
                        !XaiverTimelineExecutor.CanBindLiveRaidAction(row, job))
                    {
                        importStatus = "此技能不適用於目前選擇的職業。";
                        return;
                    }
                    action["Type"] = raidActionMode == 1 ? "forceaction" : "queueaction";
                    action["ActionId"] = raidSkillRow;
                    action["Name"] = XaiverLocalActionRows.DisplayName(row);
                }
                ApplyRaidBindingChange(items => items.Add(new JsonObject
                {
                    ["TriggerActionId"] = raidTrigger,
                    ["Action"] = action
                }));
                raidOptionDraft.Clear();
            }
            finally { ImGui.EndDisabled(); }
        }
        finally { ImGui.TreePop(); }
    }

    private void ApplyRaidBindingChange(Action<JsonArray> edit)
    {
        if (loadedSource is null || playback.IsArmed || playback.InProgress) return;
        try
        {
            var copy = JsonNode.Parse(loadedSource.TrimStart('\uFEFF'))?.AsObject()
                ?? throw new FormatException("無法複製實戰計畫。");
            if (copy["xaiverRaidBindings"] is not JsonArray items)
                copy["xaiverRaidBindings"] = items = new JsonArray();
            edit(items);
            var json = copy.ToJsonString();
            var parsed = XaiverTimelinePlan.Parse(json);
            if (!parsed.IsObservedRaidPreview || !ApplyEditedPlan(parsed, json))
                importStatus = "目前不能套用這份實戰應用設定。";
            else importStatus = "已套用實戰應用副本；原參考軸未更動。";
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException)
        {
            importStatus = ex.Message;
        }
    }

    private void DrawRecentPlans()
    {
        if (recentPlans.Count == 0 || !ImGui.CollapsingHeader("本次遊戲的時間軸清單", ImGuiTreeNodeFlags.DefaultOpen)) return;
        if (!ImGui.BeginTable("XaiverRecentPlans", 5, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp)) return;
        var requestDelete = false;
        try
        {
            ImGui.TableSetupColumn("名稱", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("職業 ID");
            ImGui.TableSetupColumn("區域 ID");
            ImGui.TableSetupColumn("格式");
            var style = ImGui.GetStyle();
            var actionWidth = ImGui.CalcTextSize("使用中編輯刪除").X + 6 * style.FramePadding.X + 2 * style.ItemSpacing.X;
            ImGui.TableSetupColumn("操作", ImGuiTableColumnFlags.WidthFixed, actionWidth);
            ImGui.TableHeadersRow();
            for (var i = 0; i < recentPlans.Count; i++)
            {
                var (id, plan, source, _) = recentPlans[i];
                var current = ReferenceEquals(plan, playback.Plan);
                ImGui.TableNextRow();
                Cell(plan.Title);
                Cell(plan.Job == 0 ? "不限" : plan.Job.ToString());
                Cell(plan.Territory == 0 ? "不限" : plan.Territory.ToString());
                Cell(plan.Format);
                ImGui.TableNextColumn();
                ImGui.PushID(id.ToString("N"));
                try
                {
                    ImGui.BeginDisabled((current && (!XaiverTimelinePlayback.SupportsDrkContinuous(plan) || playback.HasDrkAuthorization)) || playback.IsArmed || playback.InProgress ||
                        Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending);
                    bool clicked;
                    try { clicked = ImGui.SmallButton(current && (!XaiverTimelinePlayback.SupportsDrkContinuous(plan) || playback.HasDrkAuthorization) ? "使用中###Load" : "載入###Load"); }
                    finally { ImGui.EndDisabled(); }
                    if (clicked)
                    {
                        ApplyEditedPlan(plan, source, id, autoArm: true);
                        break;
                    }
                    ImGui.SameLine();
                    if ((!plan.IsObservedRaidPreview || plan.UcobPldStMitigationVersion == 4 ||
                         (!plan.IsUcobPldStMitigation && plan.RaidBindings.Any(b => b.Cue.LiveSkill))) && ImGui.SmallButton("編輯"))
                    {
                        editor.TryEditRecent(id, source);
                        selectInlineEditor = true;
                    }
                    ImGui.SameLine();
                    if (ImGui.SmallButton("刪除"))
                    {
                        pendingRecentDelete = id;
                        recentDeleteError = "";
                        requestDelete = true;
                    }
                }
                finally { ImGui.PopID(); }
            }
        }
        finally { ImGui.EndTable(); }
        if (requestDelete) ImGui.OpenPopup("從本次清單刪除？##XaiverRecentDelete");
    }

    private void DrawRecentDeleteDialog()
    {
        if (pendingRecentDelete is null) return;
        if (!ImGui.BeginPopup("從本次清單刪除？##XaiverRecentDelete", ImGuiWindowFlags.AlwaysAutoResize))
        {
            pendingRecentDelete = null; // Outside click / Escape cancels the request.
            return;
        }
        try
        {
            var index = recentPlans.FindIndex(row => row.Id == pendingRecentDelete);
            if (index < 0)
            {
                pendingRecentDelete = null;
                ImGui.CloseCurrentPopup();
                return;
            }
            var (_, plan, _, origin) = recentPlans[index];
            ImGui.TextUnformatted("從本次清單刪除？");
            ImGui.TextUnformatted($"時間軸：{plan.Title}");
            if (origin is not null)
            {
                ImGui.TextUnformatted("確認後，將永久刪除下列檔案以及本次清單項目：");
                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 440);
                try { ImGui.TextUnformatted(origin.FullPath); }
                finally { ImGui.PopTextWrapPos(); }
            }
            else ImGui.TextUnformatted("沒有對應的原始檔；只移除本次遊戲的清單項目。");
            ImGui.TextDisabled("不會卸載或停止目前使用中的時間軸。");
            if (recentDeleteError.Length != 0) DrawCueText(recentDeleteError);
            if (ImGui.Button(origin is null ? "確認移除" : "永久刪除原始檔"))
            {
                try
                {
                    var deleted = origin?.DeleteIfUnchanged();
                    recentPlans.RemoveAt(index);
                    pendingRecentDelete = null;
                    importStatus = deleted switch
                    {
                        true => "已刪除原始檔及清單項目。",
                        false => "原始檔已不存在，已從本次清單移除。",
                        _ => "已從本次遊戲的時間軸清單移除。",
                    };
                    ImGui.CloseCurrentPopup();
                }
                catch (IOException ex) { recentDeleteError = ex.Message; }
                catch (UnauthorizedAccessException) { recentDeleteError = "沒有刪除權限，檔案與清單項目均已保留。"; }
            }
            ImGui.SameLine();
            if (ImGui.Button("取消"))
            {
                pendingRecentDelete = null;
                ImGui.CloseCurrentPopup();
            }
        }
        finally { ImGui.EndPopup(); }
    }

    private bool RunPreflight(XaiverTimelinePlan plan)
    {
        preflight = null;
        try
        {
            var findings = XaiverTimelineExecutor.Preflight(plan);
            preflight = findings;
            var errors = findings.FindAll(row => XaiverOpenerValidation.BlocksArming(row.Issue)).Count;
            var warnings = findings.Count - errors;
            importStatus = errors > 0 ? $"發現 {errors} 項起手設定錯誤；修正後重新套用或匯入，才能預備。"
                : warnings > 0 ? $"ID 檢查通過，有 {warnings} 項提醒。"
                : "起手 ID、技能類型與目標欄位檢查通過；冷卻與變招仍以實際戰鬥為準。";
            return errors == 0;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Xaiver opener preflight could not read game data.");
            importStatus = "無法讀取遊戲技能資料，起手尚未預備。";
            return false;
        }
    }

    private bool LoadPlan(string json, XaiverTimelineFileOrigin? origin = null)
    {
        exportStatus = "";
        try
        {
            if (ApplyEditedPlan(XaiverTimelinePlan.Parse(json), json, origin: origin, autoArm: true)) return true;
            importStatus = "請先停止舊時間軸的執行或預備，再載入。";
        }
        catch (FormatException ex) { importStatus = ex.Message; }
        return false;
    }

    private bool ApplyEditorDraft(XaiverTimelinePlan plan, string source) =>
        (playback.IsAutoFollowEnabled || Plugin.Condition[ConditionFlag.InCombat]) ? false :
        plan.IsObservedRaidPreview && !XaiverTimelinePlayback.SupportsDrkContinuous(plan) && plan.UcobPldStMitigationVersion != 4 && !plan.RaidBindings.Any(b => b.Cue.LiveSkill) ? ApplyEditedPlan(plan, source) :
            ApplyEditedPlan(plan, source, editor.RecentDraftId, editor.DraftFileOrigin, autoArm: true);

    private bool ApplyEditedPlan(XaiverTimelinePlan plan, string source, Guid? editedRecent = null, XaiverTimelineFileOrigin? origin = null, bool autoArm = false)
    {
        // A different load/apply must never inherit an existing duty consent.
        playback.CancelDrkContinuous("時間軸已重新載入或套用；黑騎連續戰鬥授權已撤銷。");
        // Only explicit load/apply may arm; editing, preview and validation remain inert.
        if (playback.IsArmed || playback.InProgress || Plugin.TimelineExecutor.RetryPending || Plugin.TimelineExecutor.Active)
            return false;
        if ((plan.UcobPldStMitigationVersion == 4 || playback.Plan?.UcobPldStMitigationVersion == 4) &&
            (playback.IsAutoFollowEnabled || Plugin.Condition[ConditionFlag.InCombat])) return false;
        LoadParsedPlan(plan, source, editedRecent, origin);
        if(autoArm && XaiverTimelinePlayback.SupportsDrkContinuous(plan))
        {
            importStatus=playback.RequestDrkLoad(XaiverDrkContinuousNative.ReadLoadContext(),
                Plugin.Condition[ConditionFlag.InCombat],Environment.TickCount64)
                ? "已載入並允許黑騎 V3 本次副本；等待合適情境後自動同步新進戰。"
                : "已載入，但未允許執行：請用黑騎脫戰重新載入（副本外或指定絕巴哈內）。";
            return true;
        }
        if (autoArm && plan.HasLiveSkillNodes && !plan.HasNativePartyRaidwideIntents && !plan.ReferenceOnly && !plan.IsObservedRaidPreview && !plan.ExecutesOpener)
        {
            var context = XaiverTimelineObservation.Context();
            if (!rotation.IsEnabled || Plugin.IsTraining)
                importStatus = "已載入；請先啟用循環並離開純教學模式，才能預備實際施放。";
            else if (plan.Job == 0 || plan.Territory == 0 || !plan.Matches(context.Job, context.Territory))
                importStatus = "已載入；職業與副本必須明確相符才能自動預備。";
            else if (playback.Arm(context, Plugin.Condition[ConditionFlag.InCombat], useLiveSkills: true))
                importStatus = "已載入並預備下一場戰鬥。";
        }
        return true;
    }

    private void LoadParsedPlan(XaiverTimelinePlan parsed, string source, Guid? editedRecent, XaiverTimelineFileOrigin? origin)
    {
        StopOldOpener();
        referenceStart = 0;
        referenceCues = [];
        useHudSettings = useLiveSkills = useJobOptions = false;
        playback.Load(parsed);
        loadedSource = source;
        static bool SamePath(XaiverTimelineFileOrigin? left, XaiverTimelineFileOrigin right) =>
            left is not null && string.Equals(left.FullPath, right.FullPath, StringComparison.OrdinalIgnoreCase);
        var previous = editedRecent is { } original
            ? recentPlans.Find(row => row.Id == original)
            : origin is not null
                ? recentPlans.Find(row => SamePath(row.Origin, origin))
                : recentPlans.Find(row => row.Origin is null && row.Source == source);
        var recentId = previous.Id == Guid.Empty ? Guid.NewGuid() : previous.Id;
        origin ??= previous.Origin;
        recentPlans.RemoveAll(row => row.Id == recentId ||
            (origin is null ? row.Origin is null && row.Source == source : SamePath(row.Origin, origin)));
        recentPlans.Insert(0, (recentId, parsed, source, origin));
        if (recentPlans.Count > 8) recentPlans.RemoveAt(recentPlans.Count - 1);
        preflight = null;
        useBardSettings = false;
        importStatus = "";
    }

    private void UnloadPlan()
    {
        exportStatus = "";
        StopOldOpener();
        referenceStart = 0;
        referenceCues = [];
        useHudSettings = useLiveSkills = useJobOptions = false;
        playback.Unload();
        loadedSource = null;
        preflight = null;
        useBardSettings = false;
        importStatus = "已卸載時間軸，原始匯入檔不受影響。";
    }

    private void StopOldOpener()
    {
        if (playback.Plan?.ExecutesOpener == true && (playback.IsArmed || Plugin.TimelineExecutor.RetryPending))
            rotation.Stop("原時間軸的自動起手已停止。");
        Plugin.TimelineExecutor.Forget();
    }

    internal static void DrawCueText(string text)
    {
        ImGui.PushTextWrapPos(0);
        try { ImGui.TextUnformatted(text); } finally { ImGui.PopTextWrapPos(); }
    }

    internal static string CueLabel(XaiverTimelineCue cue)
    {
        if (cue.ActionId == 0) return cue.Label;
        var name = Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(cue.ActionId, out var row) && !row.IsPvP
            ? XaiverLocalActionRows.DisplayName(row) : $"{cue.Label}（技能 {cue.ActionId}）";
        if (cue.LiveSkill)
            return cue.SkillMode == XaiverTimelineSkillMode.Force ? $"強制使用（需本場允許）｜{name}" : $"加入佇列（需本場允許）｜{name}";
        return cue.SkillMode switch
        {
            XaiverTimelineSkillMode.Force => $"強制使用（提示）｜{name}",
            XaiverTimelineSkillMode.Queue => $"加入佇列（提示）｜{name}",
            _ => name,
        };
    }

    private static string FormatTime(long elapsed) =>
        $"{elapsed / 60_000:00}:{elapsed / 1_000 % 60:00}.{elapsed % 1_000:000}";

    private void DrawOpener()
    {
        if (editor.DrawImportedOpenerWorkspace(dialogs, loadedSource, ApplyEditorDraft)) return;
        var player = Plugin.ObjectTable.LocalPlayer;
        if (Plugin.ClientState.IsLoggedIn && player is not null && XaiverRoleLab.Find(player.ClassJob.RowId) is { Row: > 0 } job)
            jobOpeners.Draw(job.Row);
        else ImGui.TextDisabled("登入並切換至支援的戰鬥職業後，即可編輯該職業的起手方案。");
    }

    internal static void DrawUcobOutputWindow(XaiverTimelinePlayback pb)
    {
        var snapshot=pb.UcobOutputWindow;
        ImGui.TextWrapped("本場原生觀察：可傷害門檻通過不是命中證明；不可選取與已核對無敵不同。後續剩餘輸出時間：未知（不由歷史秒數猜測）。不供自動停手、送技或爆發。");
        string StatusName(XaiverUcobObservedOutputWindow.Status s)=>s switch
        {
            XaiverUcobObservedOutputWindow.Status.Eligible=>"可傷害門檻通過",
            XaiverUcobObservedOutputWindow.Status.VerifiedTrioUntargetable=>"已核對三重奏後不可選取",
            XaiverUcobObservedOutputWindow.Status.OtherUntargetable=>"不可選取（原因未確認）",
            XaiverUcobObservedOutputWindow.Status.ConfirmedImmune=>"可選取但已核對無敵",
            _=>"未知／未觀察"
        };
        ImGui.TextUnformatted($"目前：{StatusName(snapshot.Current)}｜開窗觀察：{(snapshot.OpenedAt is long t?$"{t/1000d:0.000}s":"—")}");
        if(snapshot.History.Count==0){ImGui.TextDisabled("尚無具連續證據的已結束輸出區間。");return;}
        if(!ImGui.BeginTable("UcobP3ObservedOutputIntervals",5,ImGuiTableFlags.RowBg|ImGuiTableFlags.ScrollY,new Vector2(0,160)))return;
        try
        {
            ImGui.TableSetupScrollFreeze(0,1);
            ImGui.TableSetupColumn("王／開窗觀察");ImGui.TableSetupColumn("最後可傷害樣本");ImGui.TableSetupColumn("停手觀察");
            ImGui.TableSetupColumn("確認原因");ImGui.TableSetupColumn("重回可傷害");
            ImGui.TableHeadersRow();
            foreach(var w in snapshot.History)
            {
                ImGui.TableNextRow();ImGui.TableNextColumn();ImGui.TextWrapped($"{w.Boss}｜{w.OpenedAt/1000d:0.000}s");
                ImGui.TableNextColumn();ImGui.TextWrapped($"{w.LastEligibleAt/1000d:0.000}s｜已觀察跨度 {(w.LastEligibleAt-w.OpenedAt)/1000d:0.000}s");
                ImGui.TableNextColumn();ImGui.TextUnformatted($"{w.StopObservedAt/1000d:0.000}s");
                ImGui.TableNextColumn();ImGui.TextWrapped(StatusName(w.StopKind)+(w.Trio is { } tr?$"｜#{tr.Cast} 開始 {tr.CastStart/1000d:0.000}s":""));
                ImGui.TableNextColumn();ImGui.TextUnformatted(w.ReturnedAt is long r?$"{r/1000d:0.000}s":"未確認");
            }
        }
        finally{ImGui.EndTable();}
        ImGui.TextDisabled("只顯示本場連續樣本，區間終點在最後可傷害樣本與停手樣本之間。未知／斷線／換王不補估。");
    }

    private void DrawExecutionJournal()
    {
        ImGui.TextWrapped("只記錄目前／上一場已預備時間軸。同步來自實際觀察，按時鐘觸發不等同讀條同步。客戶端接受的技能不等於已命中。");
        if (playback.Plan is { Territory: XaiverUcobRaidPreview.Territory } ucob &&
            (ucob.IsUcobRaidPreview||ucob.HasNativeUcobEventIntents) &&
            ImGui.CollapsingHeader("絕巴哈 P3 本場輸出窗（唯讀）"))
            DrawUcobOutputWindow(playback);
        ImGui.Checkbox("只看等待、略過或異常", ref auditUndoneOnly);
        var rows = playback.Journal.Snapshot();
        if (!string.IsNullOrEmpty(exportStatus)) DrawCueText(exportStatus);
        if (rows.Count > 0 && playback.Plan is { } plan && ImGui.Button("匯出本場執行對照 JSON"))
        {
            // Snapshot at the click, not later when the file dialog returns.
            var json = XaiverTimelineExport.Serialize(plan.Title, plan.Job, plan.Territory, rows);
            dialogs.SaveFileDialog("儲存時間軸執行對照", ".json", "Xaiver-Timeline-Execution", "json",
                (accepted, path) =>
                {
                    if (!accepted) return;
                    try
                    {
                        XaiverTimelineEditorData.WriteNewDraftFile(path, json);
                        exportStatus = "已儲存本次執行對照。檔案只寫入你選擇的位置，不上傳。";
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FormatException)
                    {
                        exportStatus = "無法儲存；請選擇可寫入的位置及新的檔名。原有檔案不會覆蓋。";
                    }
                });
        }
        if (rows.Count == 0)
        {
            ImGui.TextDisabled("尚無本次時間軸的同步或送出紀錄。");
            return;
        }
        if (!ImGui.BeginTable("XaiverTimelineExecutionJournal", 4, ImGuiTableFlags.RowBg |
            ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY, ImGui.GetContentRegionAvail())) return;
        try
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("項目");
            ImGui.TableSetupColumn(playback.Plan?.IsUcobDrkStMitigation == true ? "事件／窗口" : "預定");
            ImGui.TableSetupColumn("觀察／判定");
            ImGui.TableSetupColumn("結果");
            ImGui.TableHeadersRow();
            foreach (var entry in rows)
            {
                if (auditUndoneOnly && entry.State is (XaiverTimelineJournalState.Synced or
                    XaiverTimelineJournalState.Nominal or XaiverTimelineJournalState.Accepted)) continue;
                ImGui.TableNextRow();
                Cell(entry.Row == 0 ? entry.Label : $"{entry.Label}・#{entry.Row}");
                Cell(At(entry.PlannedAt));
                Cell(entry.ObservedAt is { } seen ? At(seen) : "—");
                Cell(string.IsNullOrEmpty(entry.Detail) ? JournalLabel(entry.State) :
                    $"{JournalLabel(entry.State)}：{entry.Detail}");
            }
        }
        finally { ImGui.EndTable(); }
    }

    private static string JournalLabel(XaiverTimelineJournalState state) => state switch
    {
        XaiverTimelineJournalState.WaitingForAnchor => "等待同步",
        XaiverTimelineJournalState.Synced => "已同步",
        XaiverTimelineJournalState.Nominal => "按時鐘",
        XaiverTimelineJournalState.AnchorMissed => "錯過同步",
        XaiverTimelineJournalState.WaitingForTime => "等預定窗口",
        XaiverTimelineJournalState.ClientBusy => "客戶端忙碌",
        XaiverTimelineJournalState.AnimationLock => "等待動畫鎖",
        XaiverTimelineJournalState.Unavailable => "尚未就緒",
        XaiverTimelineJournalState.InvalidCondition => "條件不符",
        XaiverTimelineJournalState.MissingTarget => "目標未就緒",
        XaiverTimelineJournalState.WeaveWindow => "插技窗口不足",
        XaiverTimelineJournalState.Rejected => "遊戲未接受",
        XaiverTimelineJournalState.Accepted => "已送出",
        XaiverTimelineJournalState.Expired => "逾時略過",
        XaiverTimelineJournalState.MissingGcd => "缺少該格 GCD，略過",
        XaiverTimelineJournalState.SkillDisabled => "技能已停用，略過",
        _ => "已停止",
    };

    private static string At(long milliseconds) => $"{(milliseconds < 0 ? "-" : "+")}{Math.Abs(milliseconds) / 1000d:0.000} 秒";

    private static void Cell(string text)
    {
        ImGui.TableNextColumn();
        DrawCueText(text);
    }

}
