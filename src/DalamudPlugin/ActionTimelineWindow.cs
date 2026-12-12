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
    internal XaiverTimelineEditorWindow EditorWindow { get; }

    internal ActionTimelineWindow(XaiverAppearance appearance,
        XaiverTimelinePlayback playback, CombatAutoRotation rotation, Configuration configuration, XaiverJobOpenerWorkspace jobOpeners)
        : base("Xaiver時間軸###XaiverCombatTimeline")
    {
        this.appearance = appearance;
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
        }
        finally { ImGui.EndTabBar(); }
    }

    private XaiverTimelinePlan? builtInPlan;
    private string? builtInSource, builtInHash;
    private XaiverTimelinePlan? persistedHintPlan;

    private void DrawPlan()
    {
        ImGui.TextWrapped("支援 相容 PTL、傳統觸發軸及 Xaiver 編輯器 JSON。讀條條件預設比對目前選取的敵人；可在時間軸明確指定 NPC 名稱 ID。");
        ImGui.TextWrapped("停止、死亡、團滅或換區不會卸載時間軸。只有明確選擇「載入並啟用提示」的檔案會保留，下次登入同一角色時可恢復。");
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
        ImGui.SameLine();
        if (ImGui.Button("載入並啟用提示檔"))
            dialogs.OpenFileDialog("選擇只提示的時間軸", ".json,.ptl", (accepted, path) =>
            {
                if (!accepted) return;
                try
                {
                    var (source, origin) = XaiverTimelineEditorData.ReadTimelineFile(path);
                    LoadAndEnableSavedHint(source, origin);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException or FormatException)
                { importStatus = "無法讀取提示軸，請確認檔案格式與 UTF-8 編碼。"; }
            });
        ImGui.TextWrapped("只提示，不出招或修改設定。用對應職業脫戰時可先載入；進指定副本的新戰鬥才開始。");
        if (configuration.SavedHintTimelineOwner != 0 && configuration.SavedHintTimelineOwner == Plugin.PlayerState.ContentId &&
            ImGui.Button("取消保存的自動提示"))
            CancelSavedHint(stopPlayback: true);
        if (ImGui.Button("載入並啟用絕巴哈騎士 ST 軸"))
            LoadAndEnableBundledUcob();
        ImGui.TextWrapped("此按鈕會保存內建騎士 ST 軸並啟用自動減傷；可先在副本外用騎士、脫戰時按。只在絕巴哈的新戰鬥執行。此為 Garuda 戰報的分工範例，請先與隊友確認；幕簾預設只用第一輪。");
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
        if (plan.IsObservedRaidPreview && !playback.IsArmed)
            DrawRaidApplication(plan);
        if (plan.ExecutesOpener && ImGui.Button("檢查起手 ID")) RunPreflight(plan);
        if (!playback.IsArmed && XaiverTimelineObservation.Context().Job == 23)
            ImGui.Checkbox("允許這場戰鬥使用時間軸指定的詩人歌長", ref useBardSettings);
        if (!playback.IsArmed && !plan.ReferenceOnly && plan.Preview.Any(c => c.HudVisible.HasValue))
            ImGui.Checkbox("允許本場節點切換戰技懸浮窗", ref useHudSettings);
        if (!playback.IsArmed && !plan.ReferenceOnly && !plan.ExecutesOpener && plan.HasLiveSkillNodes && !plan.IsUcobPldStMitigation)
            ImGui.Checkbox("允許本場時間軸送出佇列技能", ref useLiveSkills);
        if (!playback.IsArmed && !plan.ReferenceOnly && plan.HasJobOptionNodes)
            ImGui.Checkbox("允許本場時間軸切換戰技選項", ref useJobOptions);
        if (plan.CanAutoFollowHints && !playback.IsArmed && !playback.IsAutoHintEnabled && !Plugin.TimelineExecutor.RetryPending &&
            ImGui.Button("自動跟隨戰鬥（只提示）"))
        {
            if (playback.EnableAutoHints(XaiverTimelineObservation.Context(), Plugin.Condition[ConditionFlag.InCombat]))
                importStatus = "等待新戰鬥。團滅後會等脫戰，再跟隨下一場；不會替你施放技能。";
            else
                importStatus = "請先脫戰，並確認時間軸指定的職業及副本與目前相同。";
        }
        bool savedBuiltIn = HasSavedBundledConsent;
        if (savedBuiltIn)
        {
            ImGui.TextWrapped("內建騎士 ST 軸已啟用。關閉面板不停止；在絕巴哈、騎士且新進戰時才會執行。");
            if (ImGui.Button("取消騎士 ST 自動減傷"))
                CancelBundledUcobConsent(stopPlayback: true);
        }
        if (plan.IsUcobPldStMitigation && !savedBuiltIn && !ReferenceEquals(plan, builtInPlan) && !playback.IsArmed && !playback.IsAutoFollowEnabled && !Plugin.TimelineExecutor.RetryPending)
        {
            bool targeted = plan.UcobPldStMitigationVersion >= 2;
            if (plan.UcobPldStMitigationVersion >= 3)
                ImGui.TextWrapped($"此檔團減分工：Morn Afah 第 {string.Join("、", plan.UcobPldStMornOrdinals)} 次嘗試幕簾；未就緒或錯過不改到別輪。確認符合隊伍分工再啟用。");
            if (plan.UcobPldStMitigationVersion == 4)
                foreach (var row in plan.UcobPldStDefenses)
                    ImGui.TextWrapped($"P{row.Phase}｜讀條 {row.Cast} 第 {row.Ordinal} 次 → 減傷技能 {row.Action}（僅確定打你）");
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
                    ? "已啟用；等待新戰鬥。團滅後會等待新的脫戰到進戰。"
                    : "先脫戰，確認目前為騎士、區域為絕巴哈姆特且未開練習模式。";
            }
        }
        if (!savedBuiltIn && (playback.IsArmed || playback.IsAutoFollowEnabled || Plugin.TimelineExecutor.RetryPending))
        {
            if (ImGui.Button(Plugin.TimelineExecutor.RetryPending ? "取消自動重新預備" :
                playback.IsUcobPldStAutoMitigation ? "取消騎士 ST 自動減傷" :
                playback.IsAutoHintEnabled ? "取消自動提示" : "停止執行"))
            {
                CancelSavedHint(stopPlayback: false);
                if (plan.ExecutesOpener) rotation.Stop("已停止時間軸起手及自動循環。");
                Plugin.TimelineExecutor.Reset();
                playback.Stop();
            }
        }
        else if (!savedBuiltIn && plan.ReferenceOnly)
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
        else if (!savedBuiltIn && !plan.CanArm)
            ImGui.TextDisabled("此時間軸只有倒數手動清單，沒有可預備的播放內容。");
        else if (!savedBuiltIn && ImGui.Button(plan.ExecutesOpener ? "預備下一場自動起手" : "預備下一場戰鬥"))
        {
            bool allowHudForThisPull = useHudSettings;
            bool allowSkillsForThisPull = useLiveSkills && rotation.IsEnabled && !Plugin.IsTraining;
            bool askedToUseSkills = useLiveSkills;
            bool allowJobOptionsForThisPull = useJobOptions;
            useHudSettings = useLiveSkills = useJobOptions = false;
            if (askedToUseSkills && !allowSkillsForThisPull)
                importStatus = "請先啟用自動或手動循環，並離開純教學模式。";
            else if (plan.ExecutesOpener && Plugin.IsTraining)
                importStatus = "練習模式不會提交技能；請先關閉練習模式。";
            else if ((!plan.ExecutesOpener || RunPreflight(plan)) &&
                     playback.Arm(XaiverTimelineObservation.Context(), Plugin.Condition[ConditionFlag.InCombat], useBardSettings, allowHudForThisPull, allowSkillsForThisPull, allowJobOptionsForThisPull) &&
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
                    if (!plan.IsObservedRaidPreview && ImGui.SmallButton("編輯"))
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

    private void LoadBundledUcobPldSt()
    {
        if (!ReadBundledUcob() || builtInSource is null ||
            !LoadPlan(builtInSource, bundled: true))
            importStatus = "無法載入內建騎士 ST 軸，或請先停止目前的時間軸。";
    }

    private bool ReadBundledUcob()
    {
        if (builtInSource is not null) return true;
        const string resource = "Xaiver.Dalamud.Assets.UcobPldStGaruda.json";
        using var stream = typeof(ActionTimelineWindow).Assembly.GetManifestResourceStream(resource);
        if (stream is null) return false;
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        builtInSource = reader.ReadToEnd();
        builtInHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(builtInSource)));
        return true;
    }

    internal bool IsBundledUcobLoaded => builtInPlan is not null && ReferenceEquals(playback.Plan, builtInPlan);
    internal bool HasSavedBundledConsent => IsBundledUcobLoaded &&
        configuration.SavedUcobStConsent.Matches(Plugin.PlayerState.ContentId, builtInHash, builtIn: true);

    private void LoadAndEnableBundledUcob()
    {
        var owner = Plugin.PlayerState.ContentId;
        if (!Plugin.ClientState.IsLoggedIn || Plugin.IsTraining || Plugin.ClientState.IsPvP ||
            Plugin.Condition[ConditionFlag.InCombat] || XaiverTimelineObservation.Context().Job != 19 ||
            Plugin.Transitioning || Plugin.ViewingCutscene || owner == 0)
        {
            importStatus = "請用騎士脫戰後再啟用，副本外也可以。";
            return;
        }
        if (!ReferenceEquals(playback.Plan, builtInPlan) || builtInPlan is null)
            LoadBundledUcobPldSt();
        if (!ReferenceEquals(playback.Plan, builtInPlan) || builtInPlan is null || builtInHash is null) return;
        configuration.SavedUcobStConsent = new(owner, builtInHash);
        configuration.Save();
        TryRestoreBundledUcob();
        importStatus = "已儲存這個角色的內建 ST 軸；等進入絕巴哈並開始新一場戰鬥。";
    }

    internal void CancelBundledUcobConsent(bool stopPlayback)
    {
        if (configuration.SavedUcobStConsent.OwnerContentId != 0)
        {
            configuration.SavedUcobStConsent = default;
            configuration.Save();
        }
        if (stopPlayback) playback.Stop("已取消騎士 ST 自動減傷。");
    }

    internal void TryRestoreBundledUcob()
    {
        if (configuration.SavedUcobStConsent.OwnerContentId == 0 || !Plugin.ClientState.IsLoggedIn ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.IsTraining || !ReadBundledUcob())
            return;
        var owner = Plugin.PlayerState.ContentId;
        if (!configuration.SavedUcobStConsent.Matches(owner, builtInHash, builtIn: true)) return;
        if (playback.Plan is null) LoadBundledUcobPldSt();
        var context = XaiverTimelineObservation.Context();
        var inCombat = Plugin.Condition[ConditionFlag.InCombat];
        if (!playback.IsAutoFollowEnabled && configuration.SavedUcobStConsent.CanRestore(owner, builtInHash,
            ReferenceEquals(playback.Plan, builtInPlan) && builtInPlan is not null, context, inCombat, Plugin.IsTraining))
            playback.EnableUcobPldStAutoMitigation(context, inCombat);
    }

    internal void DrawSavedHintOverlay()
    {
        // The separate banner keeps plain text hints visible after closing the
        // configuration panel. Never opens the job HUD or watches another plan.
        if (IsOpen || !playback.IsAutoHintEnabled || !playback.InProgress ||
            !ReferenceEquals(playback.Plan, persistedHintPlan) ||
            playback.LatestCue is not { } cue || playback.Elapsed - cue.At is < 0 or > 4000)
            return;
        ImGui.SetNextWindowSize(new Vector2(380, 0), ImGuiCond.FirstUseEver);
        var visible = ImGui.Begin("時間軸提示###XaiverSavedHint", ImGuiWindowFlags.AlwaysAutoResize |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing);
        try
        {
            if (!visible) return;
            DrawCueText(cue.Label);
            if (ImGui.SmallButton("取消自動提示")) CancelSavedHint(stopPlayback: true);
        }
        finally { ImGui.End(); }
    }

    private void CancelSavedHint(bool stopPlayback)
    {
        if (configuration.SavedHintTimelineOwner == 0) return;
        configuration.SavedHintTimelineOwner = 0;
        configuration.SavedHintTimelineSource = null;
        configuration.Save();
        if (stopPlayback && ReferenceEquals(playback.Plan, persistedHintPlan))
            playback.Stop("已取消保存的自動提示。");
        persistedHintPlan = null;
    }

    private void LoadAndEnableSavedHint(string source, XaiverTimelineFileOrigin origin)
    {
        var plan = XaiverTimelinePlan.Parse(source);
        var owner = Plugin.PlayerState.ContentId;
        var ctx = XaiverTimelineObservation.Context();
        if (!plan.CanAutoFollowHints)
        {
            importStatus = "僅能一鍵啟用指定職業及副本的純提示軸。含技能、起手或設定動作的檔案不會載入。";
            return;
        }
        if (owner == 0 || !ctx.IsValid || ctx.Job != plan.Job || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.Condition[ConditionFlag.InCombat])
        {
            importStatus = "請使用對應職業脫戰後再載入，副本外也可以。";
            return;
        }
        if (!ApplyEditedPlan(plan, source, origin: origin)) return;
        if (!playback.EnableAutoHints(ctx, alreadyInCombat: false)) return;
        persistedHintPlan = plan;
        configuration.SavedHintTimelineOwner = owner;
        configuration.SavedHintTimelineSource = source;
        configuration.Save();
        importStatus = "已載入並保存純提示軸，等待指定副本的新戰鬥。";
    }

    internal void TryRestoreSavedHint()
    {
        if (configuration.SavedHintTimelineOwner == 0 || configuration.SavedHintTimelineOwner != Plugin.PlayerState.ContentId ||
            configuration.SavedHintTimelineSource is not { Length: > 0 } source || !Plugin.ClientState.IsLoggedIn ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.Condition[ConditionFlag.InCombat] ||
            playback.IsArmed || playback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending)
            return;
        var context = XaiverTimelineObservation.Context();
        if (!context.IsValid) return;
        if (playback.Plan is null)
        {
            // Re-run the real importer after restart. Do not run this path for a
            // different character, in combat or against a changed in-memory file.
            if (persistedHintPlan is null)
            {
                try { persistedHintPlan = XaiverTimelinePlan.Parse(source); }
                catch (FormatException) { CancelSavedHint(stopPlayback: false); return; }
            }
            if (!persistedHintPlan.CanAutoFollowHints) { CancelSavedHint(stopPlayback: false); return; }
            if (persistedHintPlan.Job != context.Job) return;
            LoadParsedPlan(persistedHintPlan, source, null, null, restoredHint: true);
        }
        if (ReferenceEquals(playback.Plan, persistedHintPlan))
            playback.EnableAutoHints(context, alreadyInCombat: false);
    }

    private bool LoadPlan(string json, XaiverTimelineFileOrigin? origin = null, bool bundled = false)
    {
        exportStatus = "";
        try
        {
            if (ApplyEditedPlan(XaiverTimelinePlan.Parse(json), json, origin: origin, bundled: bundled)) return true;
            importStatus = "請先停止舊時間軸的執行或預備，再載入。";
        }
        catch (FormatException ex) { importStatus = ex.Message; }
        return false;
    }

    private bool ApplyEditorDraft(XaiverTimelinePlan plan, string source) =>
        plan.IsObservedRaidPreview ? ApplyEditedPlan(plan, source) :
            ApplyEditedPlan(plan, source, editor.RecentDraftId, editor.DraftFileOrigin);

    private bool ApplyEditedPlan(XaiverTimelinePlan plan, string source, Guid? editedRecent = null, XaiverTimelineFileOrigin? origin = null, bool bundled = false)
    {
        // Editing or validating is inert. A validated draft may replace only an inactive
        // plan and loading it never arms the opener or starts the combat rotation.
        if (playback.IsArmed || playback.InProgress || Plugin.TimelineExecutor.RetryPending || Plugin.TimelineExecutor.Active)
            return false;
        LoadParsedPlan(plan, source, editedRecent, origin, bundled);
        return true;
    }

    private void LoadParsedPlan(XaiverTimelinePlan parsed, string source, Guid? editedRecent, XaiverTimelineFileOrigin? origin, bool bundled = false, bool restoredHint = false)
    {
        StopOldOpener();
        referenceStart = 0;
        referenceCues = [];
        useHudSettings = useLiveSkills = useJobOptions = false;
        if (!bundled) CancelBundledUcobConsent(stopPlayback: false);
        if (!restoredHint) CancelSavedHint(stopPlayback: false);
        playback.Load(parsed);
        builtInPlan = bundled ? parsed : null;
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
        useHudSettings = useLiveSkills = useJobOptions = false;
        CancelBundledUcobConsent(stopPlayback: false);
        CancelSavedHint(stopPlayback: false);
        playback.Unload();
        builtInPlan = null;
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

}
