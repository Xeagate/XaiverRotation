using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using Dalamud.Game.ClientState.Conditions;
using System.Numerics;
using Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.ImGuiFileDialog;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed class ActionTimelineWindow : Window
{
    private readonly XaiverAppearance appearance;
    private readonly XaiverCombatTimeline timeline;
    private readonly XaiverTimelinePlayback playback;
    private readonly CombatAutoRotation rotation;
    private readonly Configuration configuration;
    private string importStatus = "";
    private bool useBardSettings;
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
    internal XaiverTimelineEditorWindow EditorWindow { get; }
    private readonly Dictionary<uint, uint> categories = new();

    internal ActionTimelineWindow(XaiverAppearance appearance, XaiverCombatTimeline timeline,
        XaiverTimelinePlayback playback, CombatAutoRotation rotation, Configuration configuration, XaiverJobOpenerWorkspace jobOpeners)
        : base("Xaiver時間軸###XaiverCombatTimeline")
    {
        this.appearance = appearance;
        this.timeline = timeline;
        this.playback = playback;
        this.rotation = rotation;
        this.configuration = configuration;
        this.jobOpeners = jobOpeners;
        EditorWindow = new XaiverTimelineEditorWindow(appearance,
            editorDialogs => editor.Draw(editorDialogs, loadedSource, ApplyEditorDraft));
        Flags |= ImGuiWindowFlags.NoBackground;
        Size = new Vector2(1160, 670);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(560, 400), MaximumSize = new Vector2(2400, 1600) };
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        dialogs.Draw();
        if (!ImGui.BeginTabBar("XaiverTimelineTabs")) return;
        try
        {
            if (ImGui.BeginTabItem("時間軸規劃"))
            {
                try
                {
                    DrawPlan();
                    ImGui.Separator();
                    if (ImGui.Button("開啟時間軸編輯器"))
                        EditorWindow.Open();
                }
                finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("起手"))
            {
                try { DrawOpener(); } finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("執行對照"))
            {
                try { DrawExecutionJournal(); } finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("戰鬥紀錄"))
            {
                try { DrawRecord(); } finally { ImGui.EndTabItem(); }
            }
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawPlan()
    {
        ImGui.TextWrapped("支援 相容 PTL、傳統觸發軸及 Xaiver 編輯器 JSON。讀條條件預設比對目前選取的敵人；可在時間軸明確指定 NPC 名稱 ID。");
        ImGui.TextWrapped("停止、死亡、團滅或換區不會卸載時間軸。僅本次遊戲開啟期間保留；重開遊戲後不會自動載入。");
        if (ImGui.TreeNode("支援的職業節點"))
        {
            foreach (var node in XaiverTimelineJobNodes.Supported) DrawCueText($"{node.Label}（{node.Type}）：{node.Description}");
            ImGui.TreePop();
        }
        if (ImGui.Button("匯入 JSON 檔"))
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
        ImGui.SameLine();
        if (ImGui.Button("從剪貼簿載入 JSON")) LoadPlan(ImGui.GetClipboardText());
        if (playback.Plan is not null)
        {
            ImGui.SameLine();
            if (ImGui.Button("卸載時間軸")) UnloadPlan();
        }
        if (importStatus.Length != 0) DrawCueText(importStatus);
        DrawRecentPlans();
        DrawRecentDeleteDialog();
        if (playback.Plan is not { } plan) return;
        DrawCueText($"已載入：{plan.Title}｜{plan.Format}｜{plan.CueCount} 個提示或職業節點");
        ImGui.TextDisabled($"職業：{(plan.Job == 0 ? "不限" : plan.Job.ToString())}　區域：{(plan.Territory == 0 ? "不限" : plan.Territory.ToString())}");
        if (plan.Warnings.Count > 0 && ImGui.TreeNode($"匯入與播放警告（{plan.Warnings.Count}）"))
        {
            foreach (var warning in plan.Warnings) DrawCueText(warning);
            ImGui.TreePop();
        }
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
        if (plan.ExecutesOpener && ImGui.Button("檢查起手 ID")) RunPreflight(plan);
        if (!playback.IsArmed && XaiverTimelineObservation.Context().Job == 23)
            ImGui.Checkbox("允許這場戰鬥使用時間軸指定的詩人歌長", ref useBardSettings);
        if (playback.IsArmed || Plugin.TimelineExecutor.RetryPending)
        {
            if (ImGui.Button(Plugin.TimelineExecutor.RetryPending ? "取消自動重新預備" : "停止執行"))
            {
                if (plan.ExecutesOpener) rotation.Stop("已停止時間軸起手及自動循環。");
                Plugin.TimelineExecutor.Reset();
                playback.Stop();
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
        else if (!plan.CanArm)
            ImGui.TextDisabled("此時間軸只有倒數手動清單，沒有可預備的播放內容。");
        else if (ImGui.Button(plan.ExecutesOpener ? "預備下一場自動起手" : "預備下一場戰鬥"))
        {
            if (plan.ExecutesOpener && Plugin.IsTraining)
                importStatus = "練習模式不會提交技能；請先關閉練習模式。";
            else if ((!plan.ExecutesOpener || RunPreflight(plan)) &&
                     playback.Arm(XaiverTimelineObservation.Context(), Plugin.Condition[ConditionFlag.InCombat], useBardSettings) &&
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
        if (plan.ExecutesOpener && preflight is { Count: > 0 } report)
        {
            for (var i = 0; i < Math.Min(report.Count, 20); i++)
            {
                var finding = report[i];
                DrawCueText((XaiverOpenerValidation.BlocksArming(finding.Issue) ? "錯誤｜" : "提醒｜") + finding.Describe());
            }
            if (report.Count > 20) DrawCueText($"另有 {report.Count - 20} 項未列出。");
        }
        DrawCueText(playback.Status);
        if (plan.ExecutesOpener && Plugin.TimelineExecutor.Status.Length != 0)
            DrawCueText(Plugin.TimelineExecutor.Status);
        if (playback.InProgress) ImGui.TextUnformatted($"當前時間　{FormatTime(playback.Elapsed)}");
        foreach (var cue in playback.Recent)
            DrawCueText($"{FormatTime(cue.At)}　{CueLabel(cue)}");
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
                    ImGui.BeginDisabled(current || playback.IsArmed || playback.InProgress ||
                        Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending);
                    bool clicked;
                    try { clicked = ImGui.SmallButton(current ? "使用中###Load" : "載入###Load"); }
                    finally { ImGui.EndDisabled(); }
                    if (clicked)
                    {
                        ApplyEditedPlan(plan, source, id);
                        break;
                    }
                    ImGui.SameLine();
                    if (ImGui.SmallButton("編輯"))
                    {
                        editor.TryEditRecent(id, source);
                        EditorWindow.Open();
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
        if (!ImGui.BeginPopupModal("從本次清單刪除？##XaiverRecentDelete", ImGuiWindowFlags.AlwaysAutoResize)) return;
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

    private void LoadPlan(string json, XaiverTimelineFileOrigin? origin = null)
    {
        exportStatus = "";
        try
        {
            if (!ApplyEditedPlan(XaiverTimelinePlan.Parse(json), json, origin: origin))
                importStatus = "請先停止舊時間軸的執行或預備，再載入。";
        }
        catch (FormatException ex) { importStatus = ex.Message; }
    }

    private bool ApplyEditorDraft(XaiverTimelinePlan plan, string source) =>
        ApplyEditedPlan(plan, source, editor.RecentDraftId, editor.DraftFileOrigin);

    private bool ApplyEditedPlan(XaiverTimelinePlan plan, string source, Guid? editedRecent = null, XaiverTimelineFileOrigin? origin = null)
    {
        // Editing or validating is inert. A validated draft may replace only an inactive
        // plan and loading it never arms the opener or starts the combat rotation.
        if (playback.IsArmed || playback.InProgress || Plugin.TimelineExecutor.RetryPending || Plugin.TimelineExecutor.Active)
            return false;
        LoadParsedPlan(plan, source, editedRecent, origin);
        return true;
    }

    private void LoadParsedPlan(XaiverTimelinePlan parsed, string source, Guid? editedRecent, XaiverTimelineFileOrigin? origin)
    {
        StopOldOpener();
        referenceStart = 0;
        referenceCues = [];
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
        importStatus = "載入成功。請先確認規劃再預備。";
    }

    private void UnloadPlan()
    {
        exportStatus = "";
        StopOldOpener();
        referenceStart = 0;
        referenceCues = [];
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
        var player = Plugin.ObjectTable.LocalPlayer;
        if (!Plugin.ClientState.IsLoggedIn || player is null)
        {
            ImGui.TextDisabled("登入並切換至戰鬥職業後，即可編輯該職業的起手。");
            return;
        }

        var job = XaiverRoleLab.Find(player.ClassJob.RowId);
        if (job.Row == 0)
        {
            ImGui.TextDisabled("目前職業不支援起手編輯。");
            return;
        }

        jobOpeners.Draw(job.Row);
    }

    private void DrawExecutionJournal()
    {
        ImGui.TextWrapped("只記錄目前／上一場已預備時間軸。同步來自實際觀察，按時鐘觸發不等同讀條同步。客戶端接受的技能不等於已命中。");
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
            ImGui.TableSetupColumn("預定");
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

    private void DrawRecord()
    {
        if (!XaiverPresentationOptions.ShowRecord(configuration.TimelineRecordCombatOnly,
            configuration.TimelineRecordActiveOnly, Plugin.Condition[ConditionFlag.InCombat], rotation.IsEnabled))
        {
            ImGui.TextWrapped("目前條件不顯示戰鬥紀錄。紀錄仍可累積；可在「設定 → 視窗與提示」調整，規劃與起手不受影響。");
            return;
        }

        var snapshot = timeline.Snapshot();
        ImGui.TextUnformatted(snapshot.InCombat ? "目前戰鬥" : "最近一場戰鬥");
        ImGui.TextWrapped("時間從偵測到進入戰鬥起算。只記錄 Xaiver 已送出、客戶端接受的技能；最新在上，不等於已命中，也不包含手動施放、自動攻擊或被動效果。");
        if (snapshot.Entries.Count == 0)
        {
            ImGui.TextDisabled("目前沒有已送出的技能。");
            return;
        }

        var recordRowHeight = (ImGui.GetTextLineHeightWithSpacing() + 4) *
            XaiverPresentationOptions.Scale(configuration.TimelineRecordRowScale);
        if (!configuration.TimelineRecordShowAbilities &&
            !System.Linq.Enumerable.Any(snapshot.Entries, entry =>
                XaiverPresentationOptions.IncludeRecordRow(ActionCategory(entry.Row), showAbilities: false)))
        {
            ImGui.TextDisabled("沒有符合顯示條件的紀錄。");
            return;
        }
        if (!ImGui.BeginTable("XaiverCombatTimelineRows", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY |
                ImGuiTableFlags.SizingStretchProp, ImGui.GetContentRegionAvail()))
            return;
        try
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("經過時間");
            ImGui.TableSetupColumn("技能");
            ImGui.TableSetupColumn("類型");
            ImGui.TableHeadersRow();
            foreach (var entry in snapshot.Entries)
            {
                var category = ActionCategory(entry.Row);
                if (!XaiverPresentationOptions.IncludeRecordRow(category, configuration.TimelineRecordShowAbilities)) continue;
                ImGui.TableNextRow(ImGuiTableRowFlags.None, recordRowHeight);
                ImGui.TableSetColumnIndex(0);
                var elapsed = entry.ElapsedMilliseconds;
                ImGui.TextUnformatted($"{elapsed / 60_000:00}:{elapsed / 1_000 % 60:00}.{elapsed % 1_000:000}");
                ImGui.TableSetColumnIndex(1);
                DrawCueText(UiZhTw.Label(entry.Name));
                ImGui.TableSetColumnIndex(2);
                ImGui.TextUnformatted(category switch
                {
                    2 => "法術",
                    3 => "武器技",
                    4 => "能力",
                    0 => "未分類",
                    _ => "其他",
                });
            }
        }
        finally { ImGui.EndTable(); }
    }

    private uint ActionCategory(uint row)
    {
        if (categories.TryGetValue(row, out var category)) return category;
        if (!Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(row, out var action)) return 0;
        return categories[row] = action.ActionCategory.RowId;
    }
}
