using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private static readonly string[] SyncTypes = ["None", "InCombat", "CastStart", "ActionEffect", "Weather", "ChatLog",
        "Countdown", "ActorControl", "AddedCombatant", "NpcYell", "Lua", "Manual"];
    private static readonly string[] NodeTypes = ["action", "serial", "parallel", "condition", "delay"];
    private static readonly string[] ActionTypes = ["showhint", "skillhint", "joboptions", "queueskill", "forceskill", "queueaction", "forceaction", "partyMitigationByJob", "bursthold", "burstrelease"];
    private static readonly string[] Templates = ["減傷提示", "爆發藥提示", "GCD 雙插提示", "短 GCD 單插提示"];
    private XaiverTimelineDraft draft = XaiverTimelineDraft.NewPtl();
    private int anchorIndex, entryIndex;
    private bool jsonEdited, dirty = true;
    private readonly XaiverTimelineEditHistory editHistory = new();
    private string? savedSnapshot, openedDraftSnapshot;
    internal Action? DraftMutated;
    internal Func<bool>? CanReleaseOpening;
    internal Func<bool>? ReleaseOpening;
    internal Guid? RecentDraftId { get; private set; }
    internal XaiverTimelineFileOrigin? DraftFileOrigin { get; private set; }

    internal bool TryEditRecent(Guid id, string source)
    {
        if (jsonEdited)
        {
            status = "進階 JSON 尚未套用或捨棄。請先處理原草稿，再編輯清單項目。";
            selectedTab = "進階 JSON";
            return false;
        }
        return Attempt(() =>
        {
            if (!historyInitialized)
            {
                editHistory.Record(openedDraftSnapshot = draft.ToJson());
                historyInitialized = true;
            }
            Reset(XaiverTimelineDraft.Open(source), recentId: id);
            status = "正在編輯清單項目的草稿。驗證並套用後更新這一列；不改寫原始檔。";
        });
    }
    private const string EditorTab = "區間編輯器";
    private string selectedTab = EditorTab;
    private bool requestOuterOpener;
    internal bool ConsumeOpenerRequest() { var requested = requestOuterOpener; requestOuterOpener = false; return requested; }
    private float rulerZoom = 1f;
    private static readonly string[] RegionSteps = ["0.1 秒", "0.25 秒", "0.5 秒", "1 秒", "2 秒", "5 秒", "10 秒"];
    private static readonly int[] StepMilliseconds = [100, 250, 500, 1000, 2000, 5000, 10000];
    private static readonly string[] RegionPrecisions = ["1 位", "2 位", "3 位"];
    private int regionStep = 2, regionPrecision = 1;
    private bool regionLines = true, showTechnical, resetRegionScroll = true;
    private string? overviewPhaseGuid;
    private string anchorNote = "", displayedRegion = "";
    private bool scrollAnchorListToSelection;
    private JsonObject? selectedNode, selectedNodeGroup, focusedBossCue;
    private string staticImport = "", staticImportStatus = "";
    private static readonly string[] Tabs = ["基本設定", "絕對錨點校準", EditorTab, "FF Logs 戰鬥紀錄", ActLiveTab, "進階 JSON"];
    private string json = "", status = "", validationStatus = "";
    private XaiverTimelinePlan? validated;
    private bool validationPending = true, historyInitialized;
    private long validateAfter;

    private static string Text(JsonObject? row, string key) => XaiverTimelineDraft.Text(row, key);

    internal void Draw(FileDialogManager dialogs, string? loadedSource, Func<XaiverTimelinePlan,string,bool> apply)
    {
        if (!ImGui.IsAnyItemActive()) editHistory.EndGroup();
        if (!historyInitialized)
        {
            editHistory.Record(openedDraftSnapshot = draft.ToJson());
            historyInitialized = true;
        }
        if (!jsonEdited && validationPending && Environment.TickCount64 >= validateAfter) Check();
        if (!ImGui.BeginTabBar("XaiverTimelineEditorWorkspaceCalibrationV3", ImGuiTabBarFlags.FittingPolicyScroll)) return;
        try
        {
            string? requested = selectedTab.Length == 0 ? null : selectedTab;
            selectedTab = "";
            foreach (var tab in Tabs)
            {
                var flags = requested == tab ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
                if (!BeginReadableEditorTab(tab, flags)) continue;
                try
                {
                    DrawEditorCommands(dialogs, loadedSource, apply);
                    DrawTab(tab, dialogs);
                }
                finally { ImGui.EndTabItem(); }
            }
        }
        finally { ImGui.EndTabBar(); }
    }

    private void DrawEditorCommands(FileDialogManager dialogs, string? loadedSource, Func<XaiverTimelinePlan,string,bool> apply)
    {
        DrawDocumentToolbar(dialogs, loadedSource);
        if (draft.IsHighEndReference)
            ImGui.TextWrapped("高難來源圖表｜只供編輯、查看及離線演練。沒有原生命中／讀條校準，不按固定秒數送技。");
        else if (draft.IsFullUltimateReference)
            ImGui.TextWrapped(draft.HasEnabledBuiltInPartyMitigation
                ? "原內建絕本時間軸：已開啟的依職業團減只跟實際王讀條，其他原參考事件不按固定秒數播放。可以直接驗證並套用；不會覆寫使用者檔案。"
                : "完整絕本參考軸：點 Phase 可獨立編輯。合併刻度不代表實戰時鐘；內建已核對的團減列預設關閉，開啟後可直接套用。");
        DrawEditHistory();
        ImGui.SameLine();
        ImGui.BeginDisabled(jsonEdited);
        ImGui.BeginDisabled(!draft.CanApplyWithoutSave(DraftFileOrigin is not null,dirty));
        if(XaiverTimelinePlayback.SupportsDrkContinuous(validated)) ImGui.TextWrapped("完整黑騎 V3：驗證並套用即允許本次副本連續執行；開啟草稿、檢查與預覽不啟用。");
        if (ImGui.Button("驗證並套用") && Check() && validated is { } plan)
            status = apply(plan, draft.ToJson()) ? (XaiverTimelinePlayback.SupportsDrkContinuous(plan)
                ? ActionTimelineWindow.DrkActivationStatus(Plugin.TimelinePlayback,plan)
                : plan.IsUcobDrkStMitigation
                ? "已套用原生事件草稿，尚未啟用。請到時間軸規劃確認減傷並預備。"
                : plan.UcobPldStMitigationVersion == 4 ? "已套用，尚未啟用。請到時間軸規劃確認騎士 ST 自動減傷；跨次使用請另存新檔。"
                : plan.ReferenceOnly ? "已載入另存的時間軸。請在時間軸規劃選擇離線演練。" : "已套用。請在「時間軸規劃」確認後再預備。") :
                "請先脫戰並取消自動跟隨、停止執行或預備，再套用。原時間軸未變。";
        ImGui.EndDisabled();
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("複製草稿 JSON")) ImGui.SetClipboardText(jsonEdited ? json : draft.ToJson());
        DrawRaidObservation(apply);
        if (status.Length != 0) ActionTimelineWindow.DrawCueText(status);
        if (!jsonEdited && !validationPending && validationStatus.Length != 0)
            ActionTimelineWindow.DrawCueText(validationStatus);
        DrawValidationWarnings();
        if (jsonEdited) ImGui.TextDisabled("先將 JSON 更新到草稿，才能驗證、套用或儲存。");
        else if (!draft.CanApplyWithoutSave(DraftFileOrigin is not null,dirty))
            ImGui.TextWrapped("純參考軸仍可另存並離線演練。若此為支援的原內建時間軸，逐列啟用團傷減傷後即可直接驗證並套用；原始時間軸不會被覆寫。");
    }

    private void DrawRaidObservation(Func<XaiverTimelinePlan,string,bool> apply)
    {
        if (!draft.IsFullUltimateReference) return;
        var path = Text(draft.Root["xaiverUltimateSource"] as JsonObject, "path");
        var territory = Text(draft.Root["Meta"] as JsonObject, "TerritoryId");
        var encounter = XaiverUltimateTimelines.Encounters.FirstOrDefault(x =>
            x.Territory.ToString(CultureInfo.InvariantCulture) == territory && path == x.SourcePath + ".txt");
        if (encounter is null) return;
        Func<string>? sourceFactory = encounter.Territory switch
        {
            XaiverUcobRaidPreview.Territory => XaiverTimelinePlan.UcobRaidPreviewSource,
            XaiverUwuRaidPreview.Territory => XaiverTimelinePlan.UwuRaidPreviewSource,
            XaiverTeaRaidPreview.Territory => XaiverTimelinePlan.TeaRaidPreviewSource,
            XaiverDsrRaidPreview.Territory => XaiverTimelinePlan.DsrRaidPreviewSource,
            XaiverFruRaidObserver.Territory => XaiverTimelinePlan.FruRaidPreviewSource,
            XaiverTopRaidPreview.Territory => XaiverTimelinePlan.TopRaidPreviewSource,
            _ => null
        };
        ImGui.SameLine();
        ImGui.BeginDisabled(jsonEdited || sourceFactory is null);
        if (ImGui.Button("實戰觀察測試") && sourceFactory is { } make)
            Attempt(() =>
            {
                var source = make();
                status = apply(XaiverTimelinePlan.Parse(source), source)
                    ? $"已載入{encounter.Name}唯讀實戰觀察。請在副本內脫戰時預備；原參考軸未變。"
                    : "先停止原時間軸再載入；原參考軸未變。";
            });
        ImGui.EndDisabled();
        if (sourceFactory is null) ImGui.TextDisabled("此預設尚無實戰觀察軸。");
    }

    internal XaiverAppearance TabAppearance { private get; set; } = new();

    internal bool BeginReadableEditorTab(string tab, ImGuiTabItemFlags flags)
    {
        var look = TabAppearance.Look;
        var normal = ImGui.ColorConvertU32ToFloat4(look.SecondaryBackground.ToAbgr());
        var accent = ImGui.ColorConvertU32ToFloat4(look.Accent.ToAbgr());
        var ink = look.IsLight ? new Vector4(0, 0, 0, 1) : Vector4.One;
        var idle = TabSurface(normal, look.IsLight);
        var hover = TabSurface(Vector4.Lerp(normal, accent, .30f), look.IsLight);
        var active = TabSurface(Vector4.Lerp(normal, accent, .65f), look.IsLight);
        ImGui.PushStyleColor(ImGuiCol.Tab, idle);
        ImGui.PushStyleColor(ImGuiCol.TabHovered, hover);
        ImGui.PushStyleColor(ImGuiCol.TabActive, active);
        ImGui.PushStyleColor(ImGuiCol.TabUnfocused, idle);
        ImGui.PushStyleColor(ImGuiCol.TabUnfocusedActive, active);
        ImGui.PushStyleColor(ImGuiCol.Text, ink);
        try
        {
            var selected = ImGui.BeginTabItem(tab, flags);
            if (selected)
            {
                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                ImGui.GetWindowDrawList().AddRectFilled(new Vector2(min.X + 4, max.Y - 3),
                    new Vector2(max.X - 4, max.Y - 1), ImGui.GetColorU32(ImGuiCol.Text));
            }
            return selected;
        }
        finally { ImGui.PopStyleColor(6); }
    }

    private void DrawDocumentToolbar(FileDialogManager dialogs, string? loadedSource)
    {
        var title = Text(draft.Root["Meta"] as JsonObject, "Name");
        if (string.IsNullOrWhiteSpace(title)) title = Text(draft.Root, "title");
        if (string.IsNullOrWhiteSpace(title)) title = "Xaiver 時間軸草稿";
        var fileState = dirty || jsonEdited ? "● 未儲存" : "已儲存";
        var style = ImGui.GetStyle();
        var frame = ImGui.GetFrameHeight();
        var gap = style.ItemSpacing.X;
        var verticalGap = style.ItemSpacing.Y;
        var leftInset = Math.Max(4, style.FramePadding.X);
        const float padY = 4;
        var x = ImGui.GetCursorPosX();
        var y = ImGui.GetCursorPosY();
        var width = ImGui.GetContentRegionAvail().X;
        float ButtonWidth(string label) => ImGui.CalcTextSize(label).X + Math.Max(20, style.FramePadding.X * 4);
        var newWidth = ButtonWidth("新建");
        var loadWidth = ButtonWidth("載入");
        var saveWidth = ButtonWidth("另存新檔");
        var actionsWidth = newWidth + loadWidth + saveWidth + 2 * gap;
        var stateWidth = ImGui.CalcTextSize(fileState).X;
        var stack = width < actionsWidth + stateWidth + 3 * leftInset + 8 * ImGui.GetFontSize();
        var height = 2 * padY + frame + (stack ? frame + verticalGap : 0);
        var origin = ImGui.GetCursorScreenPos();
        var background = ImGui.GetStyle().Colors[(int)ImGuiCol.FrameBg];
        background.W = Math.Max(.7f, background.W);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(origin, origin + new Vector2(width, height), ImGui.GetColorU32(background), 5);
        draw.AddRect(origin, origin + new Vector2(width, height), ImGui.GetColorU32(ImGuiCol.Border), 5);

        ImGui.SetCursorPos(new Vector2(x + leftInset, y + padY));
        ImGui.AlignTextToFramePadding();
        var availableTitleWidth = width - 2 * leftInset - stateWidth - gap - (stack ? 0 : actionsWidth + gap);
        var displayTitle = FitDocumentTitle(title.Replace('\r', ' ').Replace('\n', ' '), availableTitleWidth);
        ImGui.TextUnformatted(displayTitle);
        if (displayTitle != title && ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(title);
            ImGui.EndTooltip();
        }
        ImGui.SameLine();
        ImGui.TextDisabled(fileState);
        if (!stack) ImGui.SameLine();
        ImGui.SetCursorPos(new Vector2(Math.Max(x + leftInset, x + width - leftInset - actionsWidth),
            y + padY + (stack ? frame + verticalGap : 0)));

        ImGui.BeginDisabled(jsonEdited);
        try
        {
            if (ImGui.Button("新建", new Vector2(newWidth, frame))) ImGui.OpenPopup("##NewTimelineDraft");
            if (ImGui.BeginPopup("##NewTimelineDraft"))
            {
                if (ImGui.MenuItem("錨點／行為組")) Reset(XaiverTimelineDraft.NewPtl());
                if (ImGui.MenuItem("原生王技能事件｜黑騎 ST")) Reset(XaiverObservedEventDraft.NewDrk());
                if (ImGui.MenuItem("機工 P5 尾段節錄（僅提示）"))
                {
                    Reset(XaiverTimelineOverview.MachinistReplay());
                    anchorIndex = 1;
                    selectedTab = EditorTab;
                }
                if (ImGui.MenuItem("倒數／GCD 起手")) Reset(XaiverTimelineDraft.NewOpener());
                ImGui.EndPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("載入", new Vector2(loadWidth, frame))) ImGui.OpenPopup("##LoadTimelineDraft");
            if (ImGui.BeginPopup("##LoadTimelineDraft"))
            {
                if (ImGui.MenuItem("開啟草稿檔")) OpenEditorDraftFile(dialogs);
                if (ImGui.MenuItem("從剪貼簿開啟草稿")) Attempt(() => Reset(XaiverTimelineDraft.Open(ImGui.GetClipboardText())));
                if (loadedSource is not null && ImGui.MenuItem("編輯已載入的時間軸"))
                    Attempt(() => Reset(XaiverTimelineDraft.Open(loadedSource)));
                ImGui.EndPopup();
            }
            ImGui.SameLine();
            ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.HeaderActive));
            try
            {
                if (ImGui.Button("另存新檔", new Vector2(saveWidth, frame)) && Check())
                    SaveEditorDraftCopy(dialogs);
            }
            finally { ImGui.PopStyleColor(); }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("驗證並儲存新檔；不覆寫原始檔，也不會套用。");
        }
        finally { ImGui.EndDisabled(); }
        ImGui.SetCursorPos(new Vector2(x, y + height + verticalGap));
    }

    private static string FitDocumentTitle(string title, float available)
    {
        if (ImGui.CalcTextSize(title).X <= available) return title;
        var elements = new StringInfo(title);
        var lo = 0;
        var hi = elements.LengthInTextElements;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (ImGui.CalcTextSize(elements.SubstringByTextElements(0, mid) + "…").X <= available) lo = mid;
            else hi = mid - 1;
        }
        return elements.SubstringByTextElements(0, lo) + "…";
    }

    private void OpenEditorDraftFile(FileDialogManager dialogs) =>
        dialogs.OpenFileDialog("開啟時間軸草稿", ".json,.ptl", (accepted, path) =>
        {
            if (accepted) Attempt(() =>
            {
                if (jsonEdited) throw new FormatException("請先套用或捨棄進階 JSON 的修改，再開啟另一份草稿。");
                var (opened, origin) = ReadDraftFile(path);
                Reset(opened, fileOrigin: origin);
                savedSnapshot = draft.ToJson();
                dirty = false;
            });
        });

    private void SaveEditorDraftCopy(FileDialogManager dialogs)
    {
        var snapshot = draft.ToJson();
        var document = draft;
        dialogs.SaveFileDialog("儲存 Xaiver 時間軸", ".json", "Xaiver-Timeline", "json",
            (accepted, path) => { if (accepted) Attempt(() =>
            {
                WriteNewDraftFile(path, snapshot);
                if (ReferenceEquals(document, draft) && !jsonEdited && draft.ToJson() == snapshot)
                {
                    // Resolve the new file origin before changing any editor state.
                    var saved = XaiverTimelineFileOrigin.Capture(path, EncodeDraft(snapshot));
                    savedSnapshot = snapshot;
                    dirty = false;
                    RecentDraftId = null;
                    DraftFileOrigin = saved;
                    editHistory.Record(snapshot, recentId: RecentDraftId, fileOrigin: DraftFileOrigin);
                }
                status = "已另存新檔；可按「驗證並套用」載入，原始檔不變。";
            }); });
    }

    private void DrawEditHistory()
    {
        ImGui.BeginDisabled(jsonEdited || !editHistory.CanUndo);
        try
        {
            if (ImGui.Button("復原")) RestoreSnapshot(editHistory.Undo());
        }
        finally { ImGui.EndDisabled(); }
        ImGui.SameLine();
        ImGui.BeginDisabled(jsonEdited || !editHistory.CanRedo);
        try
        {
            if (ImGui.Button("重做")) RestoreSnapshot(editHistory.Redo());
        }
        finally { ImGui.EndDisabled(); }
    }

    private void RestoreSnapshot(string? snapshot)
    {
        if (snapshot is null) return;
        Attempt(() =>
        {
            var next = XaiverTimelineDraft.Open(snapshot);
            Reset(next, recordHistory: false, switchTab: next.Format != draft.Format || XaiverObservedEventDraft.Handles(next) != XaiverObservedEventDraft.Handles(draft), recentId: editHistory.CurrentRecentId, fileOrigin: editHistory.CurrentFileOrigin);
        });
    }

    private void DrawTab(string tab, FileDialogManager dialogs)
    {
        if (tab == "進階 JSON") { DrawJson(); return; }
        if (jsonEdited)
        {
            ImGui.TextWrapped("請先到「進階 JSON」更新草稿或捨棄修改。");
            return;
        }
        if (XaiverObservedEventDraft.Handles(draft))
        {
            // Full DRK documents retain the normal PTL chart, anchors, intervals and
            // behavior groups. Legacy assignment-only files keep their old table.
            bool fullLayout = XaiverObservedEventDraft.HasReferenceLayout(draft);
            if (!fullLayout && (tab == EditorTab || tab == "絕對錨點校準"))
            {
                DrawObservedEventEditor(referenceOnly: tab == "絕對錨點校準");
                return;
            }
            if (tab == "基本設定")
            {
                ImGui.TextUnformatted(fullLayout ? "格式：相容 PTL 完整圖表＋原生王技能事件" : "格式：原生王技能事件");
                ImGui.TextWrapped("區域與職業固定為絕巴哈 733／暗黑騎士 32／有效等級 70。");
                if (Object(draft.Root, "Meta") is { } meta)
                {
                    ImGui.BeginDisabled(UcobEditBlocked());
                    EditText(meta, "Name", "名稱");
                    ImGui.EndDisabled();
                }
                if (fullLayout)
                    ImGui.TextWrapped("錨點與行為組保存原戰報參考；只有區間編輯器中的原生減傷安排具備實戰執行權。");
                if (ImGui.Button("前往原生事件編輯")) selectedTab = EditorTab;
                return;
            }
        }
        if (tab == EditorTab && XaiverUcobDefenseEditor.Handles(draft)) { DrawUcobDefenseEditor(); return; }

        if (tab == ActLiveTab) { DrawActLive(); return; }
        if (tab == "FF Logs 戰鬥紀錄")
        {
            if (ImGui.CollapsingHeader("固定時間文字匯入")) DrawStaticImport();
            if (selectedTab == EditorTab) return;
            DrawFfLogsImport(dialogs);
            return;
        }
        if (tab == "基本設定")
        {
            if (ImGui.CollapsingHeader("預設時間軸", ImGuiTreeNodeFlags.DefaultOpen)) DrawUltimateLibrary();
            ImGui.TextWrapped("草稿編輯與驗證不會啟動循環；載入後須到「時間軸規劃」預備。");
            ImGui.TextUnformatted($"格式：{(draft.Format == XaiverTimelineDraftFormat.Ptl ? "相容 PTL" : draft.Format == XaiverTimelineDraftFormat.Opener ? "Xaiver 起手" : "傳統觸發軸")}");
            if (draft.Format == XaiverTimelineDraftFormat.Ptl && Object(draft.Root, "Meta") is { } meta)
            {
                EditText(meta, "Name", "名稱");
                DrawScopeChoices(meta);
            }
            else ImGui.TextDisabled("請在「自訂起手」或「進階 JSON」修改此格式。");
            return;
        }
        if (tab == EditorTab && draft.Format != XaiverTimelineDraftFormat.Ptl) { DrawJobRows(); return; }
        if (draft.Format != XaiverTimelineDraftFormat.Ptl)
        {
            ImGui.TextWrapped("區間及錨點視圖適用於 PTL 草稿。此草稿可在「自訂起手」或「進階 JSON」修改。");
            return;
        }
        var anchors = (JsonArray)draft.Root["Anchors"]!;
        var entries = (JsonArray)draft.Root["Entries"]!;
        anchorIndex = Math.Clamp(anchorIndex, 0, Math.Max(0, anchors.Count - 1));
        if (tab == "絕對錨點校準")
        {
            if(draft.IsHighEndReference) DrawHighEndNativeCalibration();
            if (XaiverObservedEventDraft.HasReferenceLayout(draft))
            {
                ImGui.TextWrapped("黑騎原版校準圖表保留戰報座標；原生減傷不依全場秒數或這裡的錨點觸發。");
                if (ImGui.CollapsingHeader("本場王讀條校準（唯讀）")) DrawUcobChartCalibration(anchors);
                if (ImGui.CollapsingHeader("原生事件參考秒數（不執行）")) DrawObservedEventEditor(referenceOnly: true);
            }
            ImGui.TextWrapped("全場秒數以進戰為零點。調整錨點會移動同區間行為，保留相對偏移。");
            ImGui.SetNextItemWidth(150);
            ImGui.SliderFloat("縮放", ref rulerZoom, 1f, 6f, "%.1fx");
            DrawRuler(anchors);
            Region("全場定位", 180, () => DrawAnchorList(anchors));
            DrawAnchorProperties(anchors, entries);
            if (ImGui.Button("前往區間行為")) selectedTab = EditorTab;
        }
        if (tab == EditorTab && XaiverObservedEventDraft.HasReferenceLayout(draft))
        {
            ImGui.TextWrapped(XaiverObservedEventDraft.UsesNodeActions(draft)
                ? "V5 原生減傷及爆發藥直接寫在時間軸行為組動作內；下方表格為同一批節點的檢視／編輯，沒有獨立全域技能表。"
                : "原版戰報行為組只供來源參考。下方原生減傷安排是實戰技能設定，依王技能、輪次、受擊及合法窗口執行。");
            if(validated is { } nativePlan && XaiverTimelinePlayback.SupportsDrkContinuous(nativePlan))
                ImGui.TextWrapped($"原生 {nativePlan.UcobDrkStAssignments.Count} 條減傷：{ActionTimelineWindow.DrkActivationStatus(Plugin.TimelinePlayback,Plugin.TimelinePlayback.Plan is { } active && active.UcobDrkStAssignments.SequenceEqual(nativePlan.UcobDrkStAssignments) && active.UcobDrkChartAnchors.SequenceEqual(nativePlan.UcobDrkChartAnchors) ? active : nativePlan)}");
            if(validated?.UcobDrkStAssignments.Any(a=>a.TeamPlan)==true)
            {
                var activePlan=Plugin.TimelinePlayback.Plan;
                var same=activePlan?.UcobDrkStAssignments.SequenceEqual(validated.UcobDrkStAssignments)==true &&
                    activePlan.UcobDrkChartAnchors.SequenceEqual(validated.UcobDrkChartAnchors) &&
                    activePlan.DrkOpeningNodes==validated.DrkOpeningNodes;
                ImGui.TextWrapped("V4 P1 延後爆發：開戰暫時關閉已選的 60／120爆發，等待兩種實際團輔，最晚 41.5 秒解除覆寫。普通 GCD、減傷不受限制；原戰技懸浮窗的開關反映目前有效選項。");
                ImGui.TextWrapped(same?XaiverUcobDrkOpeningControl.Label(Plugin.TimelinePlayback.DrkOpeningState):"此草稿尚未套用，沒有本場延後狀態。");
                if(!validated.DrkOpeningNodes.Explicit)
                    ImGui.TextDisabled("舊版 V4 保留原延後規則；新版已有兩個可編輯的爆發控制行為組。");
                else if(!validated.DrkOpeningNodes.Enabled)
                    ImGui.TextDisabled("本草稿爆發控制已關閉，不延後爆發；原生減傷照常。");
                if(same&&Plugin.TimelinePlayback.DrkOpeningState==XaiverUcobDrkOpeningState.WaitingForTeam)
                {
                    ImGui.BeginDisabled(CanReleaseOpening?.Invoke()!=true);
                    if(ImGui.Button("手動放行本場爆發（還原原設定）"))ReleaseOpening?.Invoke();
                    ImGui.EndDisabled();
                }
            }
            if (ImGui.CollapsingHeader("本場王讀條校準（唯讀）")) DrawUcobChartCalibration(anchors);
            if (ImGui.CollapsingHeader("原生王技能／減傷安排（實戰設定）",ImGuiTreeNodeFlags.DefaultOpen))
                DrawObservedEventEditor();
        }
        if (tab == EditorTab) DrawTimelineWorkspace(anchors, entries);
    }

    private void DrawJson()
    {
        if (!jsonEdited && json.Length == 0) json = draft.ToJson();
        if (ImGui.InputTextMultiline("##XaiverTimelineJson", ref json, XaiverTimelinePlan.MaxJsonChars + 1,
            new Vector2(-1, Math.Max(210, ImGui.GetContentRegionAvail().Y - 48))))
        { jsonEdited = true; DraftMutated?.Invoke(); }
        if (ImGui.Button("用 JSON 更新草稿")) Attempt(() => Reset(XaiverTimelineDraft.Open(json), keepJson: true));
        ImGui.SameLine();
        if (ImGui.Button("捨棄 JSON 修改")) { json = draft.ToJson(); jsonEdited = false; status = ""; }
    }

    // Existing file/text draft editing is surfaced only in the outer 自訂起手 page.
    // Job-profile drafts remain owned by the shared job opener workspace.
    internal bool DrawImportedOpenerWorkspace(FileDialogManager dialogs, string? loadedSource, Func<XaiverTimelinePlan,string,bool> apply)
    {
        bool openerDraft = draft.Format == XaiverTimelineDraftFormat.Opener;
        if (!ImGui.CollapsingHeader("起手檔案與文字匯入", openerDraft ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None))
            return false;
        if (!ImGui.IsAnyItemActive()) editHistory.EndGroup();
        if (!historyInitialized)
        {
            editHistory.Record(openedDraftSnapshot = draft.ToJson());
            historyInitialized = true;
        }
        if (jsonEdited)
        {
            ImGui.TextDisabled("請先到時間軸編輯器的進階 JSON 更新或捨棄目前修改。");
            return false;
        }
        if (validationPending && Environment.TickCount64 >= validateAfter) Check();
        ImGui.PushID("XaiverImportedOpener");
        try
        {
            if (openerDraft)
            {
                DrawEditorCommands(dialogs, loadedSource, apply);
                DrawPrOpenerImport();
                if (draft.Format == XaiverTimelineDraftFormat.Opener) DrawOpener();
            }
            else
            {
                ImGui.TextWrapped("匯入文字或開啟既有起手檔案，明確取代草稿才會轉換，原檔不變。");
                if (ImGui.Button("開啟起手草稿檔"))
                    dialogs.OpenFileDialog("選擇起手草稿", ".json", (accepted, path) =>
                    {
                        if (!accepted) return;
                        Attempt(() =>
                        {
                            var (next, origin) = XaiverTimelineEditorData.ReadDraftFile(path);
                            if (next.Format != XaiverTimelineDraftFormat.Opener) throw new FormatException("這份檔案不是起手草稿。");
                            Reset(next, fileOrigin: origin);
                        });
                    });
                ImGui.SameLine();
                if (ImGui.Button("從剪貼簿開啟起手草稿")) Attempt(() =>
                {
                    var next = XaiverTimelineDraft.Open(ImGui.GetClipboardText());
                    if (next.Format != XaiverTimelineDraftFormat.Opener) throw new FormatException("剪貼簿不是起手草稿。");
                    Reset(next);
                });
                DrawPrOpenerImport();
                if (status.Length > 0) ActionTimelineWindow.DrawCueText(status);
            }
        }
        finally { ImGui.PopID(); }
        return draft.Format == XaiverTimelineDraftFormat.Opener;
    }

    private void DrawStaticImport()
    {
        ImGui.TextWrapped("僅擷取固定時間提示：秒數＋雙引號名稱。含同步、跳轉、持續時間、觸發器或其他指令的整行會略過，不會執行程式碼。");
        ImGui.InputTextMultiline("##XaiverStaticTimelineImport", ref staticImport, XaiverTimelinePlan.MaxJsonChars + 1,
            new Vector2(-1, Math.Clamp(ImGui.GetContentRegionAvail().Y * .32f, 100, 210)));
        if (ImGui.Button("匯入並取代目前草稿"))
        {
            try
            {
                var result = XaiverStaticTimelineImport.Parse(staticImport);
                Reset(result.Draft);
                staticImportStatus = $"已匯入 {result.Imported} 筆固定時間提示；略過 {result.Skipped} 行非支援語法。";
                status = staticImportStatus;
                selectedTab = EditorTab;
            }
            catch (FormatException ex) { staticImportStatus = ex.Message; }
        }
        if (staticImportStatus.Length > 0) ActionTimelineWindow.DrawCueText(staticImportStatus);
    }

    private void DrawValidationWarnings()
    {
        if (jsonEdited || validationPending || validated is not { } result || result.Warnings.Count == 0) return;
        if (ImGui.CollapsingHeader($"驗證提醒（{result.Warnings.Count}）"))
            foreach (var warning in result.Warnings) ActionTimelineWindow.DrawCueText(warning);
    }

    private void DrawAnchorList(JsonArray anchors, bool filterTechnical = false, JsonArray? entries = null)
    {
        var calibrated = XaiverObservedEventDraft.HasReferenceLayout(draft)
            ? XaiverUcobChartCalibration.ReadSpecs(anchors) : [];
        var playback = Plugin.TimelinePlayback;
        var observed = playback.UcobChartEvidence;
        for (var i = 0; i < Math.Min(anchors.Count, 300); i++)
        {
            var item = At(anchors, i);
            var technical = item is not null && XaiverTimelineDraft.Flag(item, "IsTechnicalAnchor");
            var note = item is not null && XaiverTimelineDraft.Flag(item, "IsCommentAnchor");
            if (technical && filterTechnical && !showTechnical) continue;
            var label = Text(item, "Name");
            var phase = item is not null && (XaiverTimelineDraft.Flag(item, "IsPhaseAnchor") || item["xaiverFfLogsPhaseId"] is not null);
            label = (technical ? "技術・" : note ? "備註・" : phase && !label.StartsWith("Phase｜", StringComparison.Ordinal) ? "Phase｜" : "") + label;
            var time = XaiverTimelineDraft.Seconds(item, "Time");
            var band = Text(item, "DisplayBand");
            if (band is "60 秒爆發" or "120 秒爆發" or "不可輸出") label = $"[{band}] {label}";
            var stamp = double.IsFinite(time) ? $"{time:0.###} 秒" : "未設定";
            var calibration = calibrated.FirstOrDefault(a => XaiverTimelineDraft.SameGuid(Text(item,"Guid"),a.Guid));
            if(calibration.Guid is not null)
                label += "｜"+UcobChartStatus(calibration,playback,observed);
            if (ImGui.Selectable($"{stamp}　{label}###XaiverAnchor{i}", anchorIndex == i))
            { anchorIndex = i; overviewPhaseGuid = null; focusedBossCue = null; resetRegionScroll = true; }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{stamp}　{label}");
            if (entries is not null && scrollAnchorListToSelection && anchorIndex == i)
            { ImGui.SetScrollHereY(.15f); scrollAnchorListToSelection = false; }
        }
        if (ImGui.Button("新增錨點") && anchors.Count < 300)
            Attempt(() =>
            {
                var added = draft.InsertFunctionalAnchor("新錨點");
                anchorIndex = anchors.IndexOf(added);
                Changed();
            });
        ImGui.SameLine();
        if (ImGui.Button("依時間排序"))
        {
            var selected = At(anchors, anchorIndex);
            var ordered = anchors.OrderBy(a =>
            {
                var seconds = XaiverTimelineDraft.Seconds(a as JsonObject, "Time");
                return double.IsFinite(seconds) ? seconds : double.PositiveInfinity;
            }).ToArray();
            anchors.Clear();
            foreach (var anchor in ordered) anchors.Add(anchor);
            anchorIndex = selected is not null ? Math.Max(0, anchors.IndexOf(selected)) : 0;
            Changed();
        }
    }

    private void DrawAnchorProperties(JsonArray anchors, JsonArray entries)
    {
        if (At(anchors, anchorIndex) is { } anchor)
        {
            ImGui.PushID("anchorFields");
            var id = Text(anchor, "Guid");
            EditText(anchor, "Name", "錨點名稱");
            Choice(anchor, "DisplayBand", "區間標記（僅顯示）", ["一般", "60 秒爆發", "120 秒爆發", "不可輸出"]);
            var first = ReferenceEquals(anchor, anchors.OfType<JsonObject>().FirstOrDefault(a =>
                !XaiverTimelineDraft.Flag(a, "IsTechnicalAnchor") && !XaiverTimelineDraft.Flag(a, "IsCommentAnchor")));
            var fixedStart = first && XaiverTimelineDraft.Seconds(anchor, "Time") == 0 &&
                Text(anchor["Sync"] as JsonObject, "Type").Equals("InCombat", StringComparison.OrdinalIgnoreCase) &&
                XaiverTimelineDraft.Enabled(anchor) && !XaiverTimelineDraft.Flag(anchor, "IsEndAnchor");
            ImGui.BeginDisabled(fixedStart);
            Number(anchor, "Time", "時間（秒）", 0);
            EnabledCheckbox(anchor, "啟用錨點");
            Boolean(anchor, "IsPhaseAnchor", "階段錨點");
            Boolean(anchor, "IsEndAnchor", "結束錨點");
            if (Object(anchor, "Sync") is { } sync)
            {
                Choice(sync, "Type", "同步規則", SyncTypes);
                var syncType = Text(sync, "Type").ToLowerInvariant();
                var reportIds=XaiverTimelineDraft.ReportMechanicIds(anchor);
                if(reportIds.Length>0)
                {
                    ImGui.TextWrapped($"FF Logs 王讀條 ID（參考）：{string.Join(" / ", reportIds)}");
                    if(syncType is "" or "none")
                        foreach(var aid in reportIds.Take(8))
                            if(ImGui.SmallButton($"建立讀條同步：{aid}"))
                                Attempt(() => { XaiverTimelineDraft.PrepareReportCastAnchor(anchor,aid); Changed(); });
                    ImGui.TextDisabled("戰報僅提供技能 ID；請另外核對本場王 NPC 名稱 ID、輪次及實際校準。");
                }
                if (syncType == "caststart")
                {
                    CastFields(sync);
                    Boolean(sync, "FollowActualCast", "實際讀條校準（不受戰報秒數限制）");
                    if (XaiverTimelineDraft.Flag(sync, "FollowActualCast"))
                    {
                        var occurrence = int.TryParse(Text(sync, "CastOccurrence"), out var number) ? Math.Clamp(number, 1, 12) : 1;
                        if (ImGui.SliderInt("前一錨點後第幾次符合的讀條", ref occurrence, 1, 12))
                        { sync["CastOccurrence"] = occurrence; Changed(); }
                        ImGui.TextWrapped("必須選明確 NPC 名稱 ID、單一技能 ID，且上一錨點也須實際同步。等待王的真實讀條，再校準本段；未觀測到不補放。下一個已確認的實際讀條會清除上一段未送出的安排。");
                    }
                    else
                    {
                        Number(sync, "WindowBefore", "同步窗前（秒）", 0);
                        Number(sync, "WindowAfter", "同步窗後（秒）", 0);
                    }
                }
                else if (syncType is not ("" or "none" or "incombat"))
                    ImGui.TextDisabled("此規則可保留為相容資料，但不會播放該段。參數請在進階 JSON 編輯。");
            }
            ImGui.BeginDisabled(draft.IsHighEndReference);
            if (ImGui.Button("複製共用王讀條錨點草稿"))
                Attempt(() =>
                {
                    ImGui.SetClipboardText(draft.SharedAnchorDraft().ToJson());
                    status = "已複製共用錨點草稿；原時間軸不變。由「載入 → 從剪貼簿開啟草稿」選職業並配置技能。";
                });
            ImGui.EndDisabled();
            ImGui.TextDisabled(draft.IsHighEndReference?"此來源只有參考校準，不可複製成實戰草稿。":"只保留王讀條、錨點時間與副本，清除原職業送招。");
            if (ImGui.Button("移除此錨點"))
            {
                if (entries.OfType<JsonObject>().Any(e => XaiverTimelineDraft.SameGuid(Text(e, "StartAnchorGuid"), id)))
                    status = "此錨點仍有行為組，請先改綁或移除行為組。";
                else { anchors.RemoveAt(anchorIndex); anchorIndex = Math.Max(0, anchorIndex - 1); Changed(); }
            }
            ImGui.EndDisabled();
            if (fixedStart) ImGui.TextDisabled("首錨點固定為 0 秒／進入戰鬥。");
            ImGui.BeginDisabled(!CanBindEntry(anchors, anchor) || entries.Count >= draft.EntryLimit);
            if (ImGui.Button("在此新增行為組")) Attempt(() => AddEntry(entries, id));
            if (ImGui.BeginCombo("##TimelineHintTemplate", "在此加入提示範本"))
            {
                foreach (var name in Templates)
                    if (ImGui.Selectable(name))
                        Attempt(() =>
                        {
                            var group = XaiverTimelineDraft.NewNode("action");
                            ((JsonObject)((JsonArray)group["Actions"]!)[0]!)["Message"] = name switch
                            {
                                "減傷提示" => "準備團隊減傷，確認施放時機。",
                                "爆發藥提示" => "確認爆發藥與隊伍增益。",
                                "GCD 雙插提示" => "此 GCD 保留兩個安全插技位置。",
                                _ => "短 GCD 只安排一個安全插技。"
                            };
                            AddEntry(entries, id, name, group);
                        });
                ImGui.EndCombo();
            }
            ImGui.EndDisabled();
            ImGui.PopID();
        }
    }

    private void DrawEntryProperties(JsonArray anchors, JsonArray entries)
    {
        if (At(entries, entryIndex) is not { } entry || !InRegion(entry, anchors))
        { ImGui.TextDisabled("請先從時間軸刻度選取行為組。"); return; }
        ImGui.PushID("entryFields");
        if(draft.IsHighEndReference&&At(anchors,anchorIndex) is { } sourceAnchor&&
            XaiverHighEndTimelines.Describe(draft,sourceAnchor,entry) is { } evidence)
        {
            ImGui.TextWrapped($"來源 {evidence.PhaseId}／{evidence.SourceClock}｜{evidence.SourceId}");
            ImGui.TextWrapped(evidence.Description);
        }
        else if (entry["xaiverUltimateCue"] is JsonObject source)
        {
            var label = Text(source, "sourceLabel");
            ImGui.TextWrapped($"來源：{Text(source, "sourcePhase")}｜原始 {Text(source, "sourceSeconds")} 秒｜第 {Text(source, "line")} 行");
            if (label.Length != 0) ImGui.TextWrapped($"來源分支／標籤：{label}");
        }
        EditText(entry, "Name", "行為組名稱");
        Number(entry, "Offset", "相對錨點偏移（秒）", 0);
        EnabledCheckbox(entry, "啟用行為組");
        var link = Text(entry, "StartAnchorGuid");
        var current = anchors.OfType<JsonObject>().FirstOrDefault(a => XaiverTimelineDraft.SameGuid(Text(a, "Guid"), link));
        if (ImGui.BeginCombo("起始錨點", current is null ? "請選擇錨點" : Text(current, "Name")))
        {
            var moved = false;
            foreach (var anchorChoice in anchors.OfType<JsonObject>())
            {
                if (!CanBindEntry(anchors, anchorChoice)) continue;
                var key = Text(anchorChoice, "Guid");
                var isCurrent = XaiverTimelineDraft.SameGuid(key, link);
                if (!ImGui.Selectable($"{Text(anchorChoice, "Name")}##{key}", isCurrent) || isCurrent) continue;
                entry["StartAnchorGuid"] = key;
                anchorIndex = anchors.IndexOf(anchorChoice);
                Changed();
                moved = true;
                break;
            }
            ImGui.EndCombo();
            if (moved) { ImGui.PopID(); return; }
        }
        var group = (entry["EntryGroup"] ?? entry["EntryGroupDef"]) as JsonObject;
        if (group is not null && ImGui.Button("複製節點群組")) ImGui.SetClipboardText(group.ToJsonString());
        if (group is not null) ImGui.SameLine();
        if (ImGui.Button("貼上為新的行為組") && Attempt(() =>
        {
            var paste = ReadClipboardGroup(ImGui.GetClipboardText());
            AddEntry(entries, link, "貼上的行為組", paste);
        }))
        { ImGui.PopID(); return; }
        ImGui.SameLine();
        if (ImGui.Button("移除此行為組"))
        {
            entries.RemoveAt(entryIndex); entryIndex = Math.Max(0, entryIndex - 1); Changed();
        }
        else if (group is not null)
        {
            ImGui.Separator();
            ImGui.TextUnformatted("節點樹");
            if (!ReferenceEquals(selectedNodeGroup, group))
            {
                selectedNodeGroup = group;
                selectedNode = group;
            }
            var visited = 0;
            DrawNodePicker(group, 0, ref visited);
        }
        ImGui.PopID();
    }

    private void DrawNodePicker(JsonObject node, int depth, ref int visited)
    {
        if (depth >= 12 || visited >= 100) return;
        ImGui.PushID(++visited);
        if (ImGui.Selectable($"{Text(node, "Name")} [{KindLabel(Text(node, "Type"))}]###XaiverNodePicker", ReferenceEquals(selectedNode, node)))
            selectedNode = node;
        ImGui.PopID();
        if (node["Children"] is not JsonArray children || children.Count == 0) return;
        ImGui.Indent();
        try
        {
            foreach (var child in children.OfType<JsonObject>())
            {
                if (visited >= 100) break;
                DrawNodePicker(child, depth + 1, ref visited);
            }
        }
        finally { ImGui.Unindent(); }
    }

    private bool InRegion(JsonObject entry, JsonArray anchors) =>
        XaiverTimelineDraft.SameGuid(Text(entry, "StartAnchorGuid"), Text(At(anchors, anchorIndex), "Guid"));

    private void DrawRegionRuler(JsonArray anchors, JsonArray entries)
    {
        var phaseIndex = overviewPhaseGuid is null ? -1 :
            Enumerable.Range(0, anchors.Count).FirstOrDefault(i =>
                XaiverTimelineDraft.SameGuid(Text(At(anchors, i), "Guid"), overviewPhaseGuid), -1);
        var rulerIndex = phaseIndex >= 0 ? phaseIndex : anchorIndex;
        var current = At(anchors, rulerIndex);
        if (current is null) { ImGui.TextDisabled("請選取錨點。"); return; }
        var id = Text(current, "Guid");
        if (XaiverTimelineDraft.Flag(current, "IsTechnicalAnchor") || XaiverTimelineDraft.Flag(current, "IsCommentAnchor"))
        { ImGui.TextDisabled("技術或備註錨點不建立可播放區間。"); return; }
        var phaseView = overviewPhaseGuid == id && current["xaiverFfLogsPhaseId"] is not null;
        var next = phaseView
            ? anchors.Skip(rulerIndex + 1).OfType<JsonObject>().FirstOrDefault(a => a["xaiverFfLogsPhaseId"] is not null) ?? anchors.OfType<JsonObject>().Last()
            : anchors.Skip(rulerIndex + 1).OfType<JsonObject>().FirstOrDefault(a =>
                !XaiverTimelineDraft.Flag(a, "IsTechnicalAnchor") && !XaiverTimelineDraft.Flag(a, "IsCommentAnchor"));
        var start = XaiverTimelineDraft.Seconds(current, "Time");
        var end = XaiverTimelineDraft.Seconds(next, "Time");
        var from = 0d;
        var until = end - start;
        if (!phaseView && focusedBossCue is { } cue && entries.IndexOf(cue) >= 0 && InRegion(cue, anchors))
        {
            var offset = XaiverTimelineDraft.Seconds(cue, "Offset");
            if (offset >= 0 && offset < until)
            {
                from = offset;
                var nextEvent = entries.OfType<JsonObject>()
                    .Where(row => InRegion(row, anchors) && row["xaiverUltimateCue"] is JsonObject)
                    .Select(row => XaiverTimelineDraft.Seconds(row, "Offset"))
                    .Where(t => t > from && t < until).DefaultIfEmpty(until).Min();
                until = nextEvent;
                ImGui.TextWrapped(XaiverUltimateTimelines.DisplayEntryName(draft, cue));
            }
        }
        ImGui.TextUnformatted(double.IsFinite(until) && until > from ? $"區間 0 → {until - from:0.###} 秒" : "無後續區間");
        var canAdd = !phaseView && CanBindEntry(anchors, current) && entries.Count < draft.EntryLimit;
        ImGui.BeginDisabled(!canAdd);
        if (ImGui.Button("新增行為組")) Attempt(() => AddEntry(entries, id, offsetSeconds: from));
        ImGui.EndDisabled();
        DrawRelativeMarks(entries, anchors, start + from, start + until, canAdd, from, until, phaseView);
    }

    private string DisplayOffset(double offset) => offset.ToString($"0.{new string('0', regionPrecision + 1)}",
        CultureInfo.InvariantCulture);

    private void DrawRelativeMarks(JsonArray entries, JsonArray anchors, double start, double end, bool canAdd, double from, double until, bool phaseView = false)
    {
        var span = XaiverTimelineRuler.SpanMs(start, end);
        var anchorId = phaseView ? overviewPhaseGuid! : Text(At(anchors, anchorIndex), "Guid");
        var regionKey = $"{anchorId}:{from:R}:{until:R}:{phaseView}";
        if (displayedRegion != regionKey || resetRegionScroll)
        {
            ImGui.SetScrollY(0);
            displayedRegion = regionKey;
            resetRegionScroll = false;
        }
        var focused = focusedBossCue is { } cue && entries.IndexOf(cue) >= 0 && InRegion(cue, anchors);
        var absolute = XaiverTimelineDraft.AbsoluteEntries(anchors, entries);
        var groups = phaseView
            ? absolute.Where(x => x.Time >= start && x.Time < end)
                .Select(x => (x.Index, Offset: XaiverTimelineRuler.ExactOffsetMs(x.Time - start))).ToArray()
            : entries.Select((node, index) => (Node: node as JsonObject, Index: index))
                .Where(x => x.Node is not null && InRegion(x.Node, anchors)).Take(draft.EntryLimit)
                .Select(x => (x.Index, Offset: XaiverTimelineDraft.Seconds(x.Node, "Offset")))
                .Where(x => !focused || (x.Offset >= from && x.Offset < until))
                .Select(x => (x.Index, Offset: XaiverTimelineRuler.ExactOffsetMs(x.Offset - from))).ToArray();
        var phaseOffsets = phaseView ? groups.ToDictionary(x => x.Index, x => x.Offset / 1000d) : null;
        if (span < 1)
        {
            ImGui.TextDisabled("請展開「錨點屬性」，確認起始與下一個錨點的秒數。");
        }
        else
        {
            var ruler = new XaiverTimelineRuler(span, StepMilliseconds[regionStep], groups);
            var spacing = ImGui.GetStyle().ItemSpacing;
            var rowHeight = ImGui.GetTextLineHeight() + 5f;
            var scrolled = ImGui.GetScrollY() - ImGui.GetCursorPosY();
            var first = Math.Clamp((int)Math.Floor(scrolled / rowHeight) - 2, 0, ruler.RowCount);
            var last = Math.Min(ruler.RowCount, first + (int)Math.Ceiling(ImGui.GetWindowHeight() / rowHeight) + 5);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(spacing.X, 0));
            try
            {
                if (first > 0) ImGui.Dummy(new Vector2(1, first * rowHeight));
                for (var i = first; i < last; i++)
                {
                    var (tickMs, entry) = ruler.At(i);
                    if (entry is { } id) DrawEntryMark(entries, id, rowHeight, from, phaseOffsets is not null ? phaseOffsets[id] : null, phaseView ? anchors : null);
                    else
                    {
                        var major = tickMs % 1000 == 0;
                        var marker = major ? "─" : "·";
                        var look = TabAppearance.Look;
                        var surface = TabSurface(ImGui.ColorConvertU32ToFloat4(look.SecondaryBackground.ToAbgr()), look.IsLight);
                        var ink = look.IsLight ? new Vector4(0, 0, 0, 1) : Vector4.One;
                        var tickInk = major ? ink : Vector4.Lerp(ink, surface, .18f);
                        // Contrast the text and tick, not the entire row; only selected
                        // action rows should look like an active selection.
                        ImGui.PushStyleColor(ImGuiCol.Text, tickInk);
                        ImGui.Selectable($"{marker} +{DisplayOffset(tickMs / 1000d)} 秒###XaiverTick{tickMs}", false,
                            ImGuiSelectableFlags.None, new Vector2(0, rowHeight));
                        ImGui.PopStyleColor();
                        if (canAdd && ImGui.IsItemClicked(ImGuiMouseButton.Right))
                            Attempt(() => AddEntry(entries, anchorId, offsetSeconds: from + tickMs / 1000d));
                        if (regionLines && ImGui.IsItemVisible())
                        {
                            var min = ImGui.GetItemRectMin();
                            var max = ImGui.GetItemRectMax();
                            var color = ImGui.ColorConvertFloat4ToU32(Vector4.Lerp(ink, surface, major ? .58f : .82f));
                            ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), max, color);
                        }
                    }
                }
                if (last < ruler.RowCount) ImGui.Dummy(new Vector2(1, (ruler.RowCount - last) * rowHeight));
            }
            finally { ImGui.PopStyleVar(); }
        }

        foreach (var (index, offset) in groups)
        {
            if (offset >= 0 && offset < span) continue;
            ImGui.TextDisabled("偏移超出區間，請修正：");
            DrawEntryMark(entries, index, 0, from);
        }
    }

    private void DrawEntryMark(JsonArray entries, int index, float height, double from, double? displayOffset = null, JsonArray? phaseAnchors = null)
    {
        var node = At(entries, index);
        var offset = XaiverTimelineDraft.Seconds(node, "Offset");
        var label = double.IsFinite(offset) ? $"{DisplayOffset(displayOffset ?? offset - from)} 秒" : "未設定偏移";
        var piece = node?["xaiverUltimateCue"] as JsonObject;
        var actionGroup = node?["EntryGroup"] as JsonObject;
        var skillNames = (actionGroup?["Actions"] as JsonArray)?.OfType<JsonObject>()
            .Where(action => XaiverTimelineDraft.Enabled(action) &&
                Text(action, "Type").ToLowerInvariant() is ("enqueueskill" or "forceskill" or "queueskill" or "queueaction" or "forceaction" or "skillhint"))
            .Select(action => Text(action, "Name")).Where(name => name.Length != 0).Take(2).ToArray();
        var scheduled = skillNames is { Length: > 0 } ? $"　[{string.Join("、", skillNames)}]" : "";
        var prefix = Text(piece, "sourceLabel").Length != 0 ? "分支・" : "";
        var row = $"{label}　{prefix}{XaiverUltimateTimelines.DisplayEntryName(draft, node)}{scheduled}";
        if (ImGui.Selectable($"{row}###XaiverEntry{index}", entryIndex == index,
            ImGuiSelectableFlags.None, new Vector2(0, height)))
        {
            entryIndex = index;
            if (phaseAnchors is not null) SelectScheduledEntry(phaseAnchors, entries, index, keepPhase: true);
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(row);
    }

    private void DrawRegionNodes(JsonArray anchors, JsonArray entries)
    {
        if (At(entries, entryIndex) is not { } entry || !InRegion(entry, anchors))
        { ImGui.TextDisabled("請先從刻度欄選取行為組。"); return; }
        if ((entry["EntryGroup"] ?? entry["EntryGroupDef"]) is JsonObject group)
        {
            ImGui.PushID(entryIndex);
            var node = ReferenceEquals(selectedNodeGroup, group) && selectedNode is { } selection &&
                XaiverTimelineDraft.ContainsNode(group, selection) ? selection : group;
            selectedNode = node;
            DrawNodeProperties(node);
            ImGui.PopID();
        }
        else ImGui.TextDisabled("此行為組沒有節點。");
    }

    private void DrawRegionTools(JsonArray anchors, JsonArray entries)
    {
        var wide = ImGui.GetContentRegionAvail().X >= ImGui.GetFontSize() * 43f;
        ImGui.SetNextItemWidth(ImGui.GetFontSize() * 6.7f);
        if (ImGui.Combo("刻度", ref regionStep, RegionSteps, RegionSteps.Length))
            resetRegionScroll = true;
        if (wide) ImGui.SameLine();
        ImGui.SetNextItemWidth(ImGui.GetFontSize() * 4.5f);
        ImGui.Combo("精度", ref regionPrecision, RegionPrecisions, RegionPrecisions.Length);
        if (wide) ImGui.SameLine();
        ImGui.Checkbox("刻度分隔線", ref regionLines);
        if (wide) ImGui.SameLine();
        if (ImGui.Checkbox("顯示技術錨點", ref showTechnical) && !showTechnical &&
            At(anchors, anchorIndex) is { } current && XaiverTimelineDraft.Flag(current, "IsTechnicalAnchor"))
            anchorIndex = Math.Max(0, Enumerable.Range(0, anchors.Count).FirstOrDefault(i =>
                At(anchors, i) is { } a && !XaiverTimelineDraft.Flag(a, "IsTechnicalAnchor"), -1));
        var group = At(entries, entryIndex);
        ImGui.TextDisabled(group is not null && InRegion(group, anchors)
            ? $"目前行為組：{XaiverUltimateTimelines.DisplayEntryName(draft, group)}　｜　左鍵選取，右鍵點刻度新增"
            : "左鍵選取行為組；右鍵點刻度，在該秒數新增行為組。");
        ImGui.SetNextItemWidth(ImGui.GetFontSize() * 12f);
        ImGui.InputTextWithHint("##XaiverNewAnchorNote", "在所選時間加入錨點備註", ref anchorNote, 140);
        ImGui.SameLine();
        var selected = At(anchors, anchorIndex);
        var time = XaiverTimelineDraft.Seconds(selected, "Time");
        ImGui.BeginDisabled(anchors.Count >= 300 || XaiverTimelineRuler.ExactOffsetMs(time) < 0 || string.IsNullOrWhiteSpace(anchorNote));
        if (ImGui.Button("新增備註"))
        {
            var note = XaiverTimelineDraft.NewAnchor(anchorNote.Trim(), time, "None");
            note["IsCommentAnchor"] = true;
            anchors.Insert(anchorIndex + 1, note);
            anchorNote = "";
            Changed();
        }
        ImGui.EndDisabled();
        ImGui.Separator();
    }

    private void DrawPhaseOverview(JsonArray anchors)
    {
        var phases = Enumerable.Range(0, anchors.Count).Where(i => At(anchors, i) is { } a &&
            (XaiverTimelineDraft.Flag(a, "IsPhaseAnchor") || a["xaiverFfLogsPhaseId"] is not null)).ToArray();
        if (phases.Length == 0) { ImGui.TextDisabled("這份時間軸沒有明確的階段錨點。"); return; }
        ImGui.TextUnformatted($"共 {phases.Length} 個階段｜點選可定位");
        // All observed phases are visible together; selection only changes the editing region.
        foreach (var i in phases)
        {
            var anchor = At(anchors, i);
            var at = XaiverTimelineDraft.Seconds(anchor, "Time");
            var label = Text(anchor, "Name");
            if (ImGui.Selectable($"{label}　{at:0.###} 秒###XaiverOverviewPhase{i}", overviewPhaseGuid is not null ? overviewPhaseGuid == Text(anchor, "Guid") : anchorIndex == i))
            {
                anchorIndex = i;
                overviewPhaseGuid = anchor?["xaiverFfLogsPhaseId"] is not null ? Text(anchor, "Guid") : null;
                focusedBossCue = null;
                resetRegionScroll = true;
                scrollAnchorListToSelection = true;
            }
        }
    }

    private void DrawTimelineWorkspace(JsonArray anchors, JsonArray entries)
    {
        DrawRegionTools(anchors, entries);
        // PR-style four permanent side-by-side regions. Narrow windows scroll horizontally
        // rather than compressing controls or changing the familiar order.
        var em = ImGui.GetFontSize();
        var available = Math.Max(0, ImGui.GetContentRegionAvail().X - 40);
        var height = Math.Max(220, ImGui.GetContentRegionAvail().Y - 18);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(em * .28f, em * .3f));
        try
        {
            if (!ImGui.BeginTable("XaiverTimelineRegionColumnsV5", 4, ImGuiTableFlags.NoSavedSettings |
                ImGuiTableFlags.ScrollX | ImGuiTableFlags.SizingFixedFit, new Vector2(0, height + 12))) return;
            try
            {
                ImGui.TableSetupColumn("錨點／區間／技能", ImGuiTableColumnFlags.WidthFixed, Math.Max(em * 19, available * .235f));
                ImGui.TableSetupColumn("時間軸刻度", ImGuiTableColumnFlags.WidthFixed, Math.Max(em * 18, available * .222f));
                ImGui.TableSetupColumn("行為組屬性", ImGuiTableColumnFlags.WidthFixed, Math.Max(em * 22, available * .271f));
                ImGui.TableSetupColumn("節點屬性", ImGuiTableColumnFlags.WidthFixed, Math.Max(em * 22, available * .272f));
                ImGui.TableNextRow();
                if (ImGui.TableNextColumn()) Region("錨點／區間／技能", height, () => DrawRegionAnchorWorkspace(anchors, entries));
                if (ImGui.TableNextColumn()) Region("時間軸刻度", height, () => DrawRegionRuler(anchors, entries));
                if (ImGui.TableNextColumn()) Region("行為組屬性", height, () => DrawEntryProperties(anchors, entries));
                if (ImGui.TableNextColumn()) Region("節點屬性", height, () => DrawRegionNodes(anchors, entries));
            }
            finally { ImGui.EndTable(); }
        }
        finally { ImGui.PopStyleVar(); }
    }

    private void DrawRegionAnchorWorkspace(JsonArray anchors, JsonArray entries)
    {
        // Distinct independent scroll areas: phase selection never merges with the full anchor list.
        var em = ImGui.GetFontSize();
        var total = Math.Max(em * 14, ImGui.GetContentRegionAvail().Y);
        var phaseHeight = Math.Clamp(total * .34f, em * 6, em * 16);
        Region("全場階段", phaseHeight, () => DrawPhaseWorkspace(anchors));
        ImGui.Dummy(new Vector2(0, em * .35f));
        var anchorHeight = Math.Max(em * 7, (total - phaseHeight - em * 2) * .5f);
        Region("全場錨點", anchorHeight, () => DrawAnchorList(anchors, filterTechnical: true, entries: entries));
        ImGui.Dummy(new Vector2(0, em * .35f));
        Region("已安排技能", Math.Max(em * 7, total - phaseHeight - anchorHeight - em * 2),
            () => DrawScheduledEntries(anchors, entries));
    }

    private void SelectScheduledEntry(JsonArray anchors, JsonArray entries, int index, bool keepPhase = false)
    {
        var guid = Text(At(entries, index), "StartAnchorGuid");
        var owner = Enumerable.Range(0, anchors.Count).FirstOrDefault(i => XaiverTimelineDraft.SameGuid(Text(At(anchors, i), "Guid"), guid), -1);
        if (owner < 0) return;
        anchorIndex = owner;
        entryIndex = index;
        if (!keepPhase)
        {
            overviewPhaseGuid = null;
            resetRegionScroll = true;
        }
        focusedBossCue = null;
        scrollAnchorListToSelection = true;
    }

    private void DrawScheduledEntries(JsonArray anchors, JsonArray entries)
    {
        var rows = XaiverTimelineDraft.AbsoluteEntries(anchors, entries)
            .Where(x => At(entries, x.Index)?["xaiverUltimateCue"] is null)
            .OrderBy(x => x.Time).ToArray();
        ImGui.TextUnformatted($"共 {rows.Length} 筆");
        foreach (var row in rows)
        {
            var entry = At(entries, row.Index);
            var name = XaiverUltimateTimelines.DisplayEntryName(draft, entry);
            if (ImGui.Selectable($"{row.Time:0.###} 秒　{name}###XaiverScheduled{row.Index}", entryIndex == row.Index))
                SelectScheduledEntry(anchors, entries, row.Index);
        }
    }

    private void DrawPhaseWorkspace(JsonArray anchors)
    {
        DrawPhaseOverview(anchors);
        if (draft.IsFullUltimateReference && At(anchors, anchorIndex) is { } phase &&
            XaiverTimelineDraft.Flag(phase, "IsPhaseAnchor") && ImGui.CollapsingHeader("本階段技能與觀察測試"))
        {
            DrawUltimateBossTrack(phase);
            if(draft.IsHighEndReference)
            {
                if(ImGui.TreeNode("來源分支／轉場、窗口、未收斂紀錄"))
                {
                    foreach(var note in XaiverHighEndTimelines.PhaseNotes(draft,phase)) ImGui.TextWrapped(note);
                    ImGui.TreePop();
                }
                return;
            }
            ImGui.TextWrapped("實戰提示測試：先另存目前完整時間軸，確認 Phase 技能偏移。非開場 Phase 須在「絕對錨點校準」指定實際開始讀條的技能 ID；僅複製目前職業已安排的技能，不播放整套副本參考刻度。");
            var testJob = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
            ImGui.BeginDisabled(dirty || DraftFileOrigin is null || testJob == 0);
            var makeTest = ImGui.Button("建立此 Phase 實戰提示測試副本");
            ImGui.EndDisabled();
            if (makeTest)
            {
                Attempt(() =>
                {
                    Reset(XaiverUltimateTimelines.CreatePhaseSyncTest(draft, anchorIndex, testJob));
                    status = "已建立獨立提示測試草稿；原時間軸仍保留。驗證並套用後，到時間軸規劃預備下一場戰鬥，不會自動施放技能。";
                });
                return;
            }
        }
    }

    private void Region(string title, float height, Action draw)
    {
        var em = ImGui.GetFontSize();
        var look = TabAppearance.Look;
        var normal = ImGui.ColorConvertU32ToFloat4(look.SecondaryBackground.ToAbgr());
        var accent = ImGui.ColorConvertU32ToFloat4(look.Accent.ToAbgr());
        var surface = TabSurface(normal, look.IsLight);
        var ink = look.IsLight ? new Vector4(0, 0, 0, 1) : Vector4.One;
        var border = Vector4.Lerp(surface, ink, .40f);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, surface);
        ImGui.PushStyleColor(ImGuiCol.Border, border);
        ImGui.PushStyleColor(ImGuiCol.Text, ink);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, Vector4.Lerp(ink, surface, .20f));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, TabSurface(Vector4.Lerp(normal, accent, .12f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.Header, TabSurface(Vector4.Lerp(normal, accent, .48f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, TabSurface(Vector4.Lerp(normal, accent, .64f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, TabSurface(Vector4.Lerp(normal, accent, .72f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.Button, TabSurface(Vector4.Lerp(normal, accent, .24f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, TabSurface(Vector4.Lerp(normal, accent, .58f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, TabSurface(Vector4.Lerp(normal, accent, .75f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, TabSurface(Vector4.Lerp(normal, accent, .28f), look.IsLight));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, TabSurface(Vector4.Lerp(normal, accent, .42f), look.IsLight));
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, Math.Clamp(em * .38f, 4, 9));
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1.5f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(em * .65f, em * .55f));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(em * .45f, em * .35f));
        var visible = ImGui.BeginChild($"##XaiverEditor{title}", new Vector2(0, height), true);
        try
        {
            if (!visible) return;
            // The first two regions need strong, distinct solid title bands.
            // Keep normal text readable for both day and night themes.
            if (title is "錨點／區間／技能" or "時間軸刻度" or "行為組屬性" or "節點屬性" or "全場階段" or "全場錨點" or "已安排技能")
            {
                var heading = title switch
                {
                    "錨點／區間／技能" => $"01  {title}",
                    "時間軸刻度" => $"02  {title}",
                    "行為組屬性" => $"03  {title}",
                    "節點屬性" => $"04  {title}",
                    _ => title
                };
                var band = TabSurface(Vector4.Lerp(normal, accent, .42f), look.IsLight);
                var start = ImGui.GetCursorScreenPos();
                var end = start + new Vector2(ImGui.GetContentRegionAvail().X, em * 1.75f);
                var list = ImGui.GetWindowDrawList();
                list.AddRectFilled(start, end, ImGui.ColorConvertFloat4ToU32(band), 4);
                list.AddRectFilled(start, new Vector2(start.X + 3, end.Y), ImGui.ColorConvertFloat4ToU32(border), 2);
                list.AddText(start + new Vector2(em * .48f, em * .32f), ImGui.ColorConvertFloat4ToU32(ink), heading);
                ImGui.Dummy(new Vector2(0, em * 1.75f));
            }
            else ImGui.TextUnformatted(title);
            ImGui.Separator();
            ImGui.Dummy(new Vector2(0, em * .25f));
            draw();
        }
        finally
        {
            ImGui.EndChild();
            ImGui.PopStyleVar(4);
            ImGui.PopStyleColor(13);
        }
    }

    private void DrawRuler(JsonArray anchors)
    {
        var times = anchors.OfType<JsonObject>().Select(a => XaiverTimelineDraft.Seconds(a, "Time"))
            .Where(t => double.IsFinite(t) && t >= 0 && t <= 3600);
        var duration = Math.Max(5d, times.DefaultIfEmpty(5d).Max());
        var frameWidth = Math.Max(120, ImGui.GetContentRegionAvail().X);
        var width = Math.Max(80, frameWidth - 40);
        var visibleSpan = duration / rulerZoom;
        var selected = XaiverTimelineDraft.Seconds(At(anchors, anchorIndex), "Time");
        if (!double.IsFinite(selected)) selected = 0;
        var start = Math.Clamp(selected - visibleSpan / 2, 0, duration - visibleSpan);
        var origin = ImGui.GetCursorScreenPos();
        var left = origin.X + 16;
        var y = origin.Y + 40;
        var draw = ImGui.GetWindowDrawList();
        var ink = ImGui.GetColorU32(ImGuiCol.Text);
        var accent = ImGui.GetColorU32(ImGuiCol.CheckMark);
        ImGui.InvisibleButton("##XaiverAnchorRuler", new Vector2(frameWidth, 72));
        var clicked = ImGui.IsItemClicked(ImGuiMouseButton.Left);
        var mouse = ImGui.GetMousePos();
        var nearest = -1;
        var minDistance = 10f;
        draw.AddLine(new Vector2(left, y), new Vector2(left + width, y), ink);
        float X(double t) => left + width * (float)((t - start) / visibleSpan);
        var step = Math.Max(.5, Math.Ceiling(visibleSpan / Math.Max(2, width / 70) * 2) / 2);
        for (var t = Math.Ceiling(start / step) * step; t <= start + visibleSpan; t += step)
        {
            var x = X(t);
            draw.AddLine(new Vector2(x, y - 4), new Vector2(x, y + 4), ink);
            if (x < left + width - 30) draw.AddText(new Vector2(x, y + 8), ink, $"{t:0.###}s");
        }
        for (var i = 0; i < Math.Min(anchors.Count, 300); i++)
        {
            var anchor = At(anchors, i);
            if (!showTechnical && anchor is not null && XaiverTimelineDraft.Flag(anchor, "IsTechnicalAnchor"))
                continue;
            var t = XaiverTimelineDraft.Seconds(anchor, "Time");
            if (!double.IsFinite(t) || t < start || t > start + visibleSpan) continue;
            var x = X(t);
            draw.AddCircleFilled(new Vector2(x, y - 13), i == anchorIndex ? 5 : 3, i == anchorIndex ? accent : ink);
            draw.AddLine(new Vector2(x, y - 11), new Vector2(x, y), i == anchorIndex ? accent : ink);
            var distance = Math.Abs(mouse.X - x);
            if (clicked && distance < minDistance) { nearest = i; minDistance = distance; }
        }
        if (nearest >= 0) { anchorIndex = nearest; focusedBossCue = null; }
        ImGui.TextUnformatted($"選取：{Text(At(anchors, anchorIndex), "Name")}");
    }

    private void AddEntry(JsonArray entries, string id, string name = "新行為組", JsonObject? node = null, double offsetSeconds = 0)
    {
        var anchors = (JsonArray)draft.Root["Anchors"]!;
        var anchor = anchors.OfType<JsonObject>().FirstOrDefault(a => XaiverTimelineDraft.SameGuid(Text(a, "Guid"), id));
        if (anchor is null || !CanBindEntry(anchors, anchor))
            throw new FormatException("請先選擇有有效播放區間的起始錨點。");
        draft.AddEntry(id, name, node);
        entryIndex = entries.Count - 1;
        ((JsonObject)entries[entryIndex]!)["Offset"] = offsetSeconds;
        Changed();
    }

    private void DrawNodeProperties(JsonObject node)
    {
        var kind = Text(node, "Type").ToLowerInvariant();
        ImGui.TextUnformatted($"{Text(node, "Name")} [{KindLabel(kind)}]");
        EditText(node, "Name", "節點名稱");
        EnabledCheckbox(node, "啟用節點");
        switch (kind)
        {
            case "delay": Number(node, "DelayMs", "延遲（毫秒）", 1000); break;
            case "condition":
                if (SingleCondition(node) is { } rule)
                {
                    Choice(rule, "Type", "等待條件", ["InCombat", "CastStart"]);
                    if (Text(rule, "Type").Equals("CastStart", StringComparison.OrdinalIgnoreCase)) CastFields(rule);
                }
                else ImGui.TextDisabled("多條或相容條件請用進階 JSON。");
                break;
            case "action":
                var skillJob = DrawTimelineSkillJob();
                if (Rows(node, "Actions", create: node["Action"] is null) is { } actions)
                {
                    DrawNewBehavior(node, actions, skillJob);
                    DrawRows(actions, "動作", 50, () => new JsonObject { ["Type"] = "queueskill", ["ActionId"] = 0 },
                        action => DrawAction(action, skillJob, node), row =>
                            Text(row, "Type").Equals("joboptions", StringComparison.OrdinalIgnoreCase)
                                ? XaiverTimelineOverview.OptionSummary(row) : $"{KindLabel(Text(row, "Type"))} {Text(row, "Name")}", expandOptions: true);
                }
                else if (SingleAction(node) is { } single)
                    DrawAction(single, skillJob, node);
                else ImGui.TextDisabled("未設定或不相容的動作，可在進階 JSON 修正。");
                break;
            case "serial": case "parallel": case "folder": case "":
                if (Rows(node, "Children", true) is not { } children) break;
                if (ImGui.BeginCombo("##NewChildNode", "新增子節點"))
                {
                    foreach (var type in NodeTypes)
                        if (ImGui.Selectable(KindLabel(type)) && children.Count < 100)
                            Attempt(() => { children.Add(draft.FreshNodeIds(XaiverTimelineDraft.NewNode(type))); Changed(); });
                    ImGui.EndCombo();
                }
                for (var i = 0; i < Math.Min(children.Count, 100); i++)
                {
                    if (children[i] is not JsonObject child) continue;
                    ImGui.PushID(i);
                    if (RowOrder(children, i)) { ImGui.PopID(); break; }
                    ImGui.TextUnformatted(Text(child, "Name"));
                    ImGui.PopID();
                }
                break;
            default: ImGui.TextDisabled("這個相容節點原樣保留；用進階 JSON 編輯，並參考驗證提醒。"); break;
        }
    }


    private uint ScopedMitigationTerritory() => uint.TryParse(Text(draft.Root["Meta"] as JsonObject,"TerritoryId"),out var territory)
        && XaiverPartyRaidwideSpec.For(territory).HasValue ? territory : 733;
    private void DrawAction(JsonObject action, uint skillJob, JsonObject node)
    {
        var previousType = Text(action, "Type").ToLowerInvariant();
        if (XaiverObservedEventDraft.UsesNodeActions(draft))
            Choice(action, "Type", "節點動作", [..ActionTypes,XaiverObservedEventDraft.MitigationActionType,XaiverObservedEventDraft.MedicineActionType]);
        else Choice(action, "Type", "節點動作", ActionTypes);
        var nextType = Text(action,"Type").ToLowerInvariant();
        if (previousType != nextType)
        {
            if (nextType is XaiverObservedEventDraft.MitigationActionType or XaiverObservedEventDraft.MedicineActionType)
            {
                action.Clear(); action["Type"]=nextType; action["Enabled"]=false; action["JobId"]=32;
                if(nextType==XaiverObservedEventDraft.MitigationActionType)
                {
                    if(At((JsonArray)draft.Root["Entries"]!,entryIndex) is JsonObject current)
                    {
                        var spec=XaiverUcobChartCalibration.ReadSpecs(draft.Root["Anchors"]!.AsArray(),true)
                            .SingleOrDefault(s=>XaiverTimelineDraft.SameGuid(s.Guid,Text(current,"StartAnchorGuid")));
                        if(spec.Guid is not null)
                        {
                            var mechanic=XaiverObservedEventDraft.ForProfile(true)
                                .FirstOrDefault(m=>m.Phase==spec.Phase&&m.Cast==spec.Cast&&XaiverObservedEventDraft.Ordinals(m).Contains(spec.Ordinal));
                            if(mechanic.Cast!=0)
                            {
                                action["Phase"]=spec.Phase;action["Cast"]=spec.Cast;action["Ordinal"]=spec.Ordinal;
                                action["Recipient"]=mechanic.Recipient.ToString();
                                var first=XaiverObservedEventDraft.Actions(mechanic,spec.Ordinal).First();
                                action["ActionId"]=first;action["Name"]=XaiverObservedEventDraft.ActionName(first);
                            }
                        }
                    }
                }
                else { action["Window"]="P1Opening";action["Recipient"]="Self";action["ItemId"]=0; }
                Changed();
            }
            else if (nextType == "partymitigationbyjob")
            { XaiverTimelineDraft.ConfigurePartyMitigation(action,territory: ScopedMitigationTerritory()); Changed(); }
            else if(nextType is XaiverTimelineBurstControls.HoldType or XaiverTimelineBurstControls.ReleaseType)
            {
                action.Clear();action["Type"]=nextType;action["JobId"]=skillJob;
                action["Lanes"]=(int)XaiverTimelineBurstControls.Supported(skillJob);
                bool v4=validated?.UcobDrkStAssignments.Any(a=>a.TeamPlan)==true ||
                    Text(draft.Root,"xaiverUcobDrkStMitigation") is "2" or "3";
                if(v4)draft.Root["xaiverUcobDrkBurstControls"]=1;
                action["Trigger"]=v4?(nextType==XaiverTimelineBurstControls.HoldType?"PullStart":"TeamOrFallback"):"Timeline";
                if(v4&&nextType==XaiverTimelineBurstControls.ReleaseType)action["MaxSeconds"]=41.5;
                else if(!v4&&nextType==XaiverTimelineBurstControls.HoldType)action["MaxSeconds"]=45;
                Changed();
            }
            else if (previousType == "partymitigationbyjob" ||
                previousType is XaiverTimelineBurstControls.HoldType or XaiverTimelineBurstControls.ReleaseType or
                    XaiverObservedEventDraft.MitigationActionType or XaiverObservedEventDraft.MedicineActionType)
            { action.Clear(); action["Type"]=nextType; Changed(); }
        }
        switch (nextType)
        {
            case XaiverTimelineBurstControls.HoldType:
            case XaiverTimelineBurstControls.ReleaseType:
                DrawTimelineBurstControl(action,skillJob,nextType==XaiverTimelineBurstControls.HoldType);
                break;
            case XaiverObservedEventDraft.MitigationActionType:
                ImGui.TextWrapped("本節點是實際送技動作。王技能、階段、輪次及受擊類型必須與已核對錨點相符，不依固定秒數送技。");
                Boolean(action,"Enabled","啟用本節點自動減傷",false);
                Number(action,"Phase","階段",1);
                Id(action,"Cast","王讀條技能 ID",false,false);
                Number(action,"Ordinal","實際讀條輪次",1);
                Choice(action,"Recipient","受擊類型",["Self","Party","SharedTank","CoTank"]);
                DrawTimelineSkillAction(action,32,"要送出的黑騎減傷技能");
                break;
            case XaiverObservedEventDraft.MedicineActionType:
                ImGui.TextWrapped("本節點是實際物品動作：真實團輔與血亂可用、合法插技且背包物品有效時才送出。P3 主／備援共用一次；減傷優先。");
                Boolean(action,"Enabled","啟用本節點自動爆發藥",false);
                Choice(action,"Window","實戰候選窗口",["P1Opening","P3First","P3Backup","P5"]);
                Id(action,"ItemId","力量爆發藥物品 ID",false,false);
                ImGui.TextDisabled("受擊：本人；物品選擇寫在時間軸中，不取用全域自動用藥欄位。");
                break;
            case "showhint": case "hint":
                var (hint, key) = ResolveHintText(action);
                EditText(hint, key, "提示文字", 500);
                break;
            case "forceskill": case "queueskill":
                ImGui.TextDisabled(Text(action, "Type").Equals("forceskill", StringComparison.OrdinalIgnoreCase)
                    ? "演練中，同一時間優先提示此技能；不會略過冷卻或自動施放。"
                    : "演練中，依時間軸順序提示；不會自動施放。");
                DrawTimelineSkillAction(action, skillJob, "已安排技能");
                break;
            case "partymitigationbyjob":
                ImGui.TextWrapped($"共用王讀條／依職業團減：{XaiverUltimateTimelines.BuiltInPartyGuidance()}。其他事件僅供參考；參考秒數不觸發。");
                ImGui.TextWrapped("只能放在 PTL 直接行為組，且同檔不可有其他實際送技能或戰技切換。預設關閉，另需本場允許送招與該職團減開關。");
                if (action["Event"] is not JsonObject evt)
                { ImGui.TextDisabled("缺少原生事件資料；請重新選取動作。"); break; }
                if (!uint.TryParse(Text(evt,"TerritoryId"),out var eventArea) || XaiverPartyRaidwideSpec.For(eventArea) is not { } spec)
                { ImGui.TextDisabled("缺少已核對的副本事件。"); break; }
                int ordinal = int.TryParse(Text(evt,"Ordinal"),out var order) && order>=1&&order<=spec.MaxOrdinal ? order-1 : 0;
                string[] rounds = Enumerable.Range(1,spec.MaxOrdinal).Select(i=>$"第 {i} 次").ToArray();
                if(draft.IsFullUltimateReference)
                    ImGui.TextDisabled($"原內建事件：第 {ordinal+1} 次實際王讀條（不依參考秒數）");
                else if (ImGui.Combo("實際讀條輪次",ref ordinal,rounds,rounds.Length))
                { evt["Ordinal"]=ordinal+1; Changed(); }
                Boolean(action,"Enabled","啟用此輪依職業團減",false);
                ImGui.TextDisabled($"同步 {spec.SyncLevel} 級；未核對可用技能、原生位置或資源時，不送技能。沒有合法候選的職業只提示。");
                break;
            case "queueaction": case "forceaction":
                ImGui.TextWrapped("預備時需允許本場送招並啟動循環。佇列等合法時機；強制只提高優先順序，不略過限制。");
                ImGui.TextWrapped("戰報時間僅供參考。使用「開始讀條」錨點時，本場觀察到相符讀條後才按偏移計時；入列超過 3 秒不補放。");
                DrawTimelineSkillAction(action, skillJob, "要送出的技能");
                if(uint.TryParse(Text(action,"ActionId"),out var provokeRow) &&
                    provokeRow==XaiverTimelineProvokeTarget.Action)
                {
                    Id(action,"TargetNpcNameId","挑釁目標 NPC 名稱 ID（必填）",false,false);
                    if(uint.TryParse(Text(action,"TargetNpcNameId"),out var requestedNpc) && requestedNpc!=0 &&
                        Plugin.DataManager.GetExcelSheet<global::Lumina.Excel.Sheets.BNpcName>().TryGetRow(requestedNpc,out var namedNpc))
                        ImGui.TextUnformatted($"指定挑釁目標：{namedNpc.Singular}｜NPC 名稱 ID {requestedNpc}");
                    else ImGui.TextDisabled("挑釁目標尚未指定或名稱 ID 無法核對；不送技。");
                    ImGui.TextWrapped("挑釁目標獨立於王讀條同步來源。須是本場唯一、可攻擊且已交戰的指定 NPC，當前選取不符就跳過；不自動切目標。舊版未填目標不送招。");
                    if(Plugin.TargetManager.Target is global::Dalamud.Game.ClientState.Objects.Types.IBattleNpc npc &&
                        npc.NameId!=0)
                    {
                        ImGui.TextDisabled($"目前選取：{npc.Name}｜NPC 名稱 ID {npc.NameId}");
                        if(ImGui.Button("將目前選取 NPC 設為挑釁目標"))
                        {action["TargetNpcNameId"]=npc.NameId;Changed();}
                    }
                }
                var actionJob = ReadTimelineActionJob(action, skillJob);
                if (actionJob == XaiverMachinistTimelineGaugePreview.Job &&
                    uint.TryParse(Text(action, "JobId"), out var explicitJob) && explicitJob == actionJob &&
                    uint.TryParse(Text(action, "ActionId"), out var currentRow) && currentRow is > 0 and < 1_000_000)
                    XaiverTimelineMachinistGaugePanel.Draw(currentRow);
                break;
            case "joboptions":
                DrawTimelineJobOptions(action, skillJob);
                if (ReadTimelineActionJob(action, skillJob) == XaiverMachinistTimelineGaugePreview.Job)
                    XaiverTimelineMachinistGaugePanel.Draw(XaiverMachinistTimelineGaugePreview.SingleLiveAction(node));
                break;
            case "hudvisible":
                Boolean(action, "Visible", "既有視窗顯示設定（相容）", true);
                ImGui.TextDisabled("預備時要另外勾選允許。結束或團滅時還原，不更動永久設定。");
                break;
            case "skillhint": case "enqueueskill": case "action":
                DrawTimelineSkillAction(action, skillJob, "已安排技能");
                break;
            case "enqueueskillgroup":
                ImGui.TextWrapped("技能組依清單順序提示，不會送出技能。");
                if (Rows(action, "Skills", true) is { } skills)
                {
                    if (skills.Count < 50 && PickTimelineSkill(skillJob, 0, "加入技能提示", "選擇下一個提示") is { } next)
                    {
                        var addedHint = XaiverTimelineDraft.NewSkillHint(skillJob, next.Id, next.Label);
                        addedHint["Type"] = "skillhint";
                        skills.Add(addedHint);
                        Changed();
                    }
                    DrawRows(skills, "技能提示", 50, () => new JsonObject { ["ActionId"] = 0 },
                        r => DrawTimelineSkillAction(r, skillJob, "技能"), r => Text(r, "Name"));
                }
                break;
            case "bardsongduration":
                if (Object(action, "Params") is { } p)
                {
                    Number(p, "wanderer", "小步舞曲（秒）", 43);
                    Number(p, "mage", "敘事謠（秒）", 43);
                    Number(p, "army", "讚美歌（秒）", 34);
                }
                break;
            default: ImGui.TextDisabled("未支援動作保留為資料，不會執行。"); break;
        }
    }

    private static uint ReadTimelineActionJob(JsonObject action, uint fallback) =>
        uint.TryParse(Text(action, "JobId"), out var saved) && saved != 0 ? saved : fallback;

    private bool timelineOptionBatch;
    private JsonObject? behaviorOwner;
    private string pendingBehavior = "";
    private JsonObject? expandBehavior;

    private void DrawNewBehavior(JsonObject node, JsonArray actions, uint job)
    {
        if (!ReferenceEquals(behaviorOwner, node))
        {
            behaviorOwner = node;
            pendingBehavior = "";
        }
        if (actions.Count >= 50) { ImGui.TextDisabled("動作已達 50 筆上限。"); return; }

        if (ImGui.BeginCombo("##NewBehavior", "新增行為"))
        {
            try
            {
                if (ImGui.Selectable("新增文字提示")) pendingBehavior = "showhint";
                if (ImGui.Selectable("新增空白動作")) pendingBehavior = "blank";
                if (ImGui.Selectable("團傷減傷（依職業）")) pendingBehavior = "partyMitigationByJob";
                if (ImGui.Selectable("批量設定戰技懸浮窗")) pendingBehavior = "joboptions";
                if (ImGui.Selectable("延後爆發（關閉開關）")) pendingBehavior = XaiverTimelineBurstControls.HoldType;
                if (ImGui.Selectable("開啟爆發（解除暫時覆寫）")) pendingBehavior = XaiverTimelineBurstControls.ReleaseType;
                if (ImGui.Selectable("加入技能佇列")) pendingBehavior = "queueaction";
                if (ImGui.Selectable("加入技能組（只提示）")) pendingBehavior = "enqueueskillgroup";
                if (ImGui.Selectable("強制使用技能")) pendingBehavior = "forceaction";
                if (ImGui.Selectable("新增單一技能提示")) pendingBehavior = "queueskill";
            }
            finally { ImGui.EndCombo(); }
        }
        if (pendingBehavior.Length == 0) return;
        if (pendingBehavior == "blank")
        {
            Add(new JsonObject { ["Type"] = "queueskill", ["ActionId"] = 0 });
            return;
        }
        if (pendingBehavior == "showhint")
        {
            Add(new JsonObject { ["Type"] = "showhint", ["Message"] = "確認下一步。" });
            return;
        }
        if (pendingBehavior == "partyMitigationByJob")
        {
            var row = new JsonObject();
            XaiverTimelineDraft.ConfigurePartyMitigation(row,territory: ScopedMitigationTerritory());
            Add(row);
            return;
        }
        if (XaiverRoleLab.Find(job).Row == 0) { ImGui.TextDisabled("請先選擇戰鬥職業。"); return; }
        if (pendingBehavior == "joboptions")
        {
            timelineOptionBatch = true;
            Add(XaiverTimelineOverview.NewBehavior(pendingBehavior, job));
            return;
        }
        if(pendingBehavior is XaiverTimelineBurstControls.HoldType or XaiverTimelineBurstControls.ReleaseType)
        {
            var lanes=XaiverTimelineBurstControls.Supported(job);
            if(lanes==0){ImGui.TextDisabled("此職業沒有支援的爆發開關。");pendingBehavior="";return;}
            var v4=Text(draft.Root,"xaiverUcobDrkStMitigation") is "2" or "3";
            if(v4&&actions.Count!=0)
            {ImGui.TextDisabled("V4 爆發控制須放在獨立行為組；請新增空的行為組。");pendingBehavior="";return;}
            var kind=pendingBehavior;
            var burstNode=new JsonObject{["Type"]=kind,["JobId"]=job,["Lanes"]=(int)lanes,
                ["Trigger"]=v4?(kind==XaiverTimelineBurstControls.HoldType?"PullStart":"TeamOrFallback"):"Timeline"};
            if(v4)
            {
                draft.Root["xaiverUcobDrkBurstControls"]=1;
                if(kind==XaiverTimelineBurstControls.ReleaseType)burstNode["MaxSeconds"]=41.5;
            }
            else if(kind==XaiverTimelineBurstControls.HoldType)burstNode["MaxSeconds"]=45;
            Add(burstNode);
            return;
        }
        if (ImGui.SmallButton("取消新增")) { pendingBehavior = ""; return; }
        ImGui.TextWrapped(KindLabel(pendingBehavior));
        if (PickTimelineSkill(job, 0, "安排技能", "選擇技能並加入行為組") is { } planned)
            Add(XaiverTimelineOverview.NewBehavior(pendingBehavior, job, planned.Id, planned.Label));

        void Add(JsonObject row)
        {
            pendingBehavior = "";
            actions.Add(row);
            expandBehavior = row;
            Changed();
        }
    }

    private void DrawTimelineBurstControl(JsonObject action,uint defaultJob,bool hold)
    {
        uint.TryParse(Text(action,"JobId"),out var job);
        if(job==0)job=defaultJob;
        var supported=XaiverTimelineBurstControls.Supported(job);
        if(supported==0){ImGui.TextDisabled("此職業沒有支援的爆發開關。");return;}
        int.TryParse(Text(action,"Lanes"),out var mask);
        var lanes=(XaiverTimelineBurstLane)mask;
        ImGui.TextUnformatted($"套用職業：{UiZhTw.Label(XaiverRoleLab.Find(job).Code)}");
        // Display and edit the actual existing registry controls. Release removes the
        // temporary override; it does not force either switch or skill ON.
        foreach(var lane in new[]{XaiverTimelineBurstLane.Sixty,XaiverTimelineBurstLane.OneTwenty})
        {
            if(!supported.HasFlag(lane))continue;
            bool selected=lanes.HasFlag(lane);
            if(ImGui.Checkbox($"{(hold?"暫時關閉":"放行／還原")} {XaiverTimelineBurstControls.Label(lane)}",ref selected))
            {
                lanes=selected?lanes|lane:lanes&~lane;
                action["Lanes"]=(int)lanes;action["JobId"]=job;Changed();
            }
        }
        var trigger=Text(action,"Trigger");
        if(trigger is "PullStart" or "TeamOrFallback")
        {
            ImGui.TextWrapped(hold?"觸發：本場開戰／原生證實 P1 王。":"觸發：本場實際兩種團輔，最遲 41.5 秒。圖表偏移僅作參考，不按固定秒數強制送招。");
            ImGui.TextDisabled("V4 延後與放行兩節點都需啟用，且控制的開關一致；普通 GCD、減傷不受限制。");
        }
        else if(hold)Number(action,"MaxSeconds","最長暫停秒數（1–120）",45);
        ImGui.TextWrapped(hold?"時間軸暫時控制原有戰技懸浮窗；普通循環與減傷仍能運作。":"解除同名暫時關閉；保存的原設定若本來是關，不會被強制開啟。");
        EnabledCheckbox(action,"啟用爆發控制");
    }

    private void DrawTimelineJobOptions(JsonObject action, uint defaultJob)
    {
        uint.TryParse(Text(action, "JobId"), out var savedJob);
        var job = savedJob == 0 ? defaultJob : savedJob;
        var role = XaiverRoleLab.Find(job);
        if (role.Row == 0)
        {
            ImGui.TextDisabled("登入並切換至戰鬥職業即可設定。");
            return;
        }
        ImGui.TextDisabled($"套用職業：{UiZhTw.Label(role.Code)}");
        var optionList = action["Options"] as JsonArray;
        bool batch = timelineOptionBatch || optionList is { Count: > 1 };
        if (ImGui.RadioButton("單一選項", !batch))
        {
            timelineOptionBatch = false;
            if (optionList is { Count: > 1 })
                ImGui.OpenPopup("保留一項##TimelineSingleOption");
        }
        ImGui.SameLine();
        if (ImGui.RadioButton("批次選項", batch)) timelineOptionBatch = batch = true;
        if (ImGui.BeginPopup("保留一項##TimelineSingleOption"))
        {
            try
            {
                ImGui.TextUnformatted("請選擇唯一要保留的選項；其他選項不再變更。");
                foreach (var row in optionList?.OfType<JsonObject>().ToArray() ?? [])
                {
                    var key = Text(row, "Key");
                    var name = XaiverTimelineJobControls.ForJob(job).FirstOrDefault(d => d.Key == key)?.Label ?? key;
                    if (!ImGui.Selectable(name + "##KeepTimelineOption" + key)) continue;
                    action["Options"] = optionList = new JsonArray(row.DeepClone());
                    batch = false;
                    Changed();
                    ImGui.CloseCurrentPopup();
                    break;
                }
            }
            finally { ImGui.EndPopup(); }
        }
        ImGui.TextUnformatted(XaiverTimelineOverview.OptionSummary(action));
        ImGui.TextWrapped("亮是開，暗是關。＊代表本節點指定，右鍵可改回沿用。");
        JsonObject? Find(string key) => optionList?.OfType<JsonObject>().FirstOrDefault(x => Text(x, "Key") == key);
        XaiverTimelineJobControls.DrawOptionGrid(job, batch, key => Find(key) is { } item
            ? XaiverTimelineDraft.Flag(item, "Enabled") : null, (key, value) =>
        {
            var existing = Find(key);
            if (value is null)
            {
                if (existing is not null) optionList!.Remove(existing);
            }
            else if (existing is not null) existing["Enabled"] = value.Value;
            else
            {
                if (batch && optionList is { Count: >= 24 }) return;
                if (optionList is null || !batch) action["Options"] = optionList = new JsonArray();
                optionList.Add(new JsonObject { ["Key"] = key, ["Enabled"] = value.Value });
            }
            action["JobId"] = job;
            Changed();
        });
    }

    private void DrawOpener(uint fixedJob = 0)
    {
        var doc = draft.Root;
        if (Object(doc, "Meta") is { } meta)
        {
            if (!string.IsNullOrWhiteSpace(Text(meta, "Name"))) EditText(meta, "Name", "名稱");
            else EditText(doc, "title", "名稱");
            if (fixedJob == 0) DrawScopeChoices(meta);
            else DrawTerritoryChoices(meta);
        }
        else EditText(doc, "title", "名稱");
        Number(doc, "durationSeconds", "總長度（秒）", 45);
        if (fixedJob == 0)
        {
            Boolean(doc, "executeOpener", "允許之後預備自動起手");
            ImGui.TextDisabled("只有在「時間軸規劃」另行預備才可能執行；技能及物品以 ID 為準。");
        }
        if (Rows(doc, "countdown", true) is { } countdown && ImGui.TreeNode("倒數（技能／物品）"))
        {
            DrawRows(countdown, "倒數項目", 20, () => new JsonObject { ["name"] = "新倒數", ["secondsRemaining"] = 4 },
                row =>
                {
                    EditText(row, "name", "倒數名稱"); Number(row, "secondsRemaining", "剩餘秒數", 4);
                    if (fixedJob == 0) Id(row, "actionId", "技能 ID（選填）", true, true);
                    else DrawOpenerSkill(row, fixedJob, XaiverOpenerSkillSlot.Countdown, "倒數技能");
                    Id(row, "itemId", "物品 ID（選填）", true, false,
                        fixedJob == 0 ? null : () =>
                        {
                            if (row["itemId"] is not null)
                            {
                                row.Remove("actionId");
                                row.Remove("precast");
                            }
                        });
                    Boolean(row, "hq", "HQ 物品"); Boolean(row, "precast", "對敵預讀技能");
                });
            ImGui.TreePop();
        }
        var zero = doc["zeroGcd"] as JsonObject;
        var zeroEnabled = zero is not null && XaiverTimelineDraft.Flag(zero, "enabled");
        if (ImGui.Checkbox("0GCD 爆發（進戰後、第一個 GCD 前）", ref zeroEnabled))
        {
            if (zero is null)
                doc["zeroGcd"] = zero = new JsonObject { ["name"] = "未指定爆發能力技", ["leadSeconds"] = .9, ["self"] = true };
            zero["enabled"] = zeroEnabled;
            Changed();
        }
        if (zeroEnabled && zero is not null)
        {
            ImGui.PushID("XaiverZeroGcd");
            try
            {
                if (fixedJob == 0)
                {
                    EditText(zero, "name", "爆發能力技名稱");
                    Id(zero, "actionId", "爆發能力技 ID", true, true);
                }
                else DrawOpenerSkill(zero, fixedJob, XaiverOpenerSkillSlot.Weave, "爆發能力技");
                Number(zero, "leadSeconds", "第一個 GCD 前預留秒數（0.8–1.5）", .9);
                Boolean(zero, "self", "爆發能力技對自身");
                ImGui.TextDisabled("只安排一個能力技；實際進戰才可使用，已開 GCD 或逾時就略過。不與倒數預讀共用。");
            }
            finally { ImGui.PopID(); }
        }
        if (Rows(doc, "opener", true) is { } opener && ImGui.TreeNodeEx("起手 GCD／插技",
                fixedJob == 0 ? ImGuiTreeNodeFlags.None : ImGuiTreeNodeFlags.DefaultOpen))
        {
            DrawRows(opener, "GCD", 100, () => new JsonObject { ["gcd"] = "新 GCD", ["gcdSeconds"] = 2.5 },
                row =>
                {
                    if (fixedJob == 0)
                    {
                        EditText(row, "gcd", "GCD 名稱");
                        Id(row, "actionId", "GCD 技能 ID", true, true);
                    }
                    else DrawOpenerSkill(row, fixedJob, XaiverOpenerSkillSlot.Gcd, "GCD 技能");
                    Number(row, "gcdSeconds", "公冷秒數", 2.5);
                    Boolean(row, "self", "GCD 對自身");
                    if (Rows(row, "weaves", true) is { } weaves)
                    {
                        var len = XaiverTimelineDraft.Seconds(row, "gcdSeconds");
                        var limit = XaiverWeaveBudget.IsShortCycle((float)len) ? 1 : 2;
                        DrawRows(weaves, "插技", limit,
                            () => new JsonObject { ["name"] = "新插技", ["offsetSeconds"] = weaves.Count == 0 ? .7 : 1.4 },
                            w =>
                            {
                                if (fixedJob == 0)
                                {
                                    EditText(w, "name", "插技名稱");
                                    Id(w, "actionId", "插技技能 ID", true, true);
                                }
                                else DrawOpenerSkill(w, fixedJob, XaiverOpenerSkillSlot.Weave, "插技技能");
                                Number(w, "offsetSeconds", "當格偏移秒數", .7);
                                Boolean(w, "self", "插技對自身");
                            });
                    }
                });
            ImGui.TreePop();
        }
        if (Rows(doc, "events", true) is { } events && ImGui.TreeNode("時間提示"))
        {
            DrawRows(events, "提示", 150, () => new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "新提示",
                ["category"] = "manual", ["startSeconds"] = 0, ["durationSeconds"] = 1 },
                row => { EditText(row, "name", "提示名稱"); Number(row, "startSeconds", "開始秒數", 0); Number(row, "durationSeconds", "持續秒數", 1); });
            ImGui.TreePop();
        }
    }

    private void CastFields(JsonObject rule)
    {
        var param = rule["Params"] as JsonObject;
        var ids = new[] { Text(param, "ActionId"), Text(param, "Regex"), Text(rule, "ActionId"), Text(rule, "Regex") }
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && x != "0") ?? "";
        if (ImGui.InputText("讀條技能 ID（以 | 分隔）", ref ids, 384))
        {
            param?.Remove("ActionId"); param?.Remove("Regex");
            rule.Remove("Regex"); rule["ActionId"] = ids; Changed(EditGroup("讀條技能 ID（以 | 分隔）"));
        }
        foreach (var value in ids.Split('|').Take(4))
            if (uint.TryParse(value.Trim(), out var id)) ShowAction(id);
        var npc = rule["NpcNameId"] is null && param?["NpcNameId"] is not null ? param! : rule;
        Id(npc, "NpcNameId", "NPC 名稱 ID（0＝目前目標）", true, false, () =>
        {
            if (ReferenceEquals(npc, rule)) param?.Remove("NpcNameId"); else rule.Remove("NpcNameId");
        });
    }

    private void DrawScopeChoices(JsonObject obj)
    {
        ScopeDropdown(obj, "JobId", "職業", XaiverRoleLab.Jobs.Select(x => (x.Row, JobDisplayName(x.Row, x.Code))));
        DrawTerritoryChoices(obj);
    }

    private void DrawTerritoryChoices(JsonObject obj)
    {
        ScopeDropdown(obj, "TerritoryId", "區域／副本",
            XaiverUltimateTimelines.Encounters.Select(x => (x.Territory, x.Name)));
    }

    private static string JobDisplayName(uint id, string fallback) =>
        Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>().TryGetRow(id, out var job) &&
        !string.IsNullOrWhiteSpace(job.Name.ToString()) ? job.Name.ToString() : fallback;

    private void ScopeDropdown(JsonObject obj, string key, string label,
        System.Collections.Generic.IEnumerable<(uint Id, string Name)> items)
    {
        uint.TryParse(Text(obj, key), out var current);
        var choices = items.Prepend((Id: 0u, Name: "不限")).ToArray();
        var title = choices.FirstOrDefault(x => x.Id == current).Name ?? $"自訂 #{current}";
        if (!ImGui.BeginCombo(label, title, ImGuiComboFlags.HeightLarge)) return;
        try
        {
            foreach (var (id, name) in choices)
                if (ImGui.Selectable($"{name}###scope-{key}-{id}", current == id))
                {
                    obj[key] = id;
                    Changed();
                    break;
                }
        }
        finally { ImGui.EndCombo(); }
    }

    private void DrawRows(JsonArray list, string label, int capacity, Func<JsonObject> create, Action<JsonObject> draw,
        Func<JsonObject, string>? rowTitle = null, bool expandOptions = false)
    {
        ImGui.PushID(label);
        if (!expandOptions && list.Count < capacity && ImGui.Button("新增" + label)) { list.Add(create()); Changed(); }
        for (var i = 0; i < Math.Min(list.Count, 150); i++)
        {
            if (list[i] is not JsonObject row) { ImGui.TextDisabled("不相容的列請用進階 JSON 修正。"); continue; }
            ImGui.PushID(i);
            var name = rowTitle?.Invoke(row);
            var title = string.IsNullOrWhiteSpace(name) ? $"{label} {i + 1}" : $"{label} {i + 1}｜{name}";
            if (expandOptions && ReferenceEquals(expandBehavior, row))
            {
                ImGui.SetNextItemOpen(true);
                expandBehavior = null;
            }
            var options = expandOptions && Text(row, "Type").Equals("joboptions", StringComparison.OrdinalIgnoreCase);
            var open = options
                ? ImGui.TreeNodeEx($"{title}###DraftRow", ImGuiTreeNodeFlags.DefaultOpen)
                : ImGui.TreeNode($"{title}###DraftRow");
            var modified = false;
            if (open)
            {
                modified = RowOrder(list, i);
                if (!modified) draw(row);
                ImGui.TreePop();
            }
            ImGui.PopID();
            if (modified) break;
        }
        ImGui.PopID();
    }

    private bool RowOrder(JsonArray list, int index)
    {
        var move = index;
        if (index > 0 && ImGui.SmallButton("上移")) move--;
        if (index > 0) ImGui.SameLine();
        if (index + 1 < list.Count && ImGui.SmallButton("下移")) move++;
        if (index + 1 < list.Count) ImGui.SameLine();
        if (ImGui.SmallButton("移除")) { list.RemoveAt(index); Changed(); return true; }
        if (move == index) return false;
        var row = list[index];
        list.RemoveAt(index); list.Insert(move, row); Changed(); return true;
    }

    private static JsonObject? At(JsonArray array, int index) => index >= 0 && index < array.Count ? array[index] as JsonObject : null;

    private JsonArray? Rows(JsonObject row, string key, bool create)
    {
        if (create && !row.ContainsKey(key) && ImGui.SmallButton($"新增{FieldLabel(key)}##field-{key}Title"))
        { row[key] = new JsonArray(); Changed(); }
        return row[key] as JsonArray;
    }
    private JsonObject? Object(JsonObject row, string key)
    {
        if (!row.ContainsKey(key) && ImGui.SmallButton($"新增{FieldLabel(key)}##field-{key}Title"))
        { row[key] = new JsonObject(); Changed(); }
        return row[key] as JsonObject;
    }
    private static string FieldLabel(string key) => key switch
    {
        "Meta" => "基本設定", "Sync" => "同步規則", "Params" => "參數", "Actions" => "動作欄位",
        "Children" => "子節點欄位", "Skills" => "技能欄位", "countdown" => "倒數欄位",
        "opener" => "GCD 欄位", "weaves" => "插技欄位", "events" => "提示欄位", _ => "欄位"
    };

    private void Choice(JsonObject obj, string key, string label, string[] items)
    {
        var current = Text(obj, key);
        if (!ImGui.BeginCombo(label, current.Length == 0 ? "未設定" : KindLabel(current))) return;
        foreach (var option in items)
            if (ImGui.Selectable(KindLabel(option), current.Equals(option, StringComparison.OrdinalIgnoreCase)))
            { obj[key] = option; Changed(); }
        ImGui.EndCombo();
    }
    private static string KindLabel(string kind) => kind.ToLowerInvariant() switch
    {
        "none" => "無同步", "incombat" => "進入戰鬥", "caststart" => "開始讀條",
        "actioneffect" => "技能判定（相容）", "weather" => "天氣（相容）", "chatlog" => "聊天紀錄（相容）",
        "countdown" => "倒數（相容）", "actorcontrol" => "角色事件（相容）", "addedcombatant" => "新增戰鬥成員（相容）",
        "npcyell" => "NPC 喊話（相容）", "lua" => "Lua 事件（相容）", "manual" => "手動同步（相容）",
        "action" => "動作", "serial" => "依序", "parallel" => "並行",
        "condition" => "等待條件", "delay" => "延遲", "showhint" => "顯示提示",
        "bursthold" => "延後爆發（關閉開關）", "burstrelease" => "開啟爆發（解除暫時覆寫）",
        "skillhint" => "職業技能提示", "hudvisible" => "既有視窗開關（相容）", "joboptions" => "戰技選項（單一／批次）",
        "forceskill" => "優先技能提示", "queueskill" => "依序技能提示",
        "queueaction" => "加入佇列", "forceaction" => "強制使用", "partymitigationbyjob" => "團傷減傷（依職業）",
        XaiverObservedEventDraft.MitigationActionType => "原生減傷（實際送技）",
        XaiverObservedEventDraft.MedicineActionType => "爆發藥（實際物品）",
        "enqueueskill" => "單一技能提示（舊版）", "enqueueskillgroup" => "技能組（只提示）", "bardsongduration" => "詩人歌長",
        _ => kind,
    };
    private void EditText(JsonObject row, string key, string label, int max = 140)
    {
        var value = Text(row, key);
        if (ImGui.InputText(label, ref value, max)) { row[key] = value; Changed(EditGroup(label)); }
    }
    private void Number(JsonObject row, string key, string label, double fallback)
    {
        var value = XaiverTimelineDraft.Seconds(row, key);
        if (!double.IsFinite(value)) value = fallback;
        if (ImGui.InputDouble(label, ref value) && double.IsFinite(value)) { row[key] = value; Changed(EditGroup(label)); }
    }
    private void EnabledCheckbox(JsonObject row, string label)
    {
        var enabled = XaiverTimelineDraft.Enabled(row);
        if (!ImGui.Checkbox(label, ref enabled)) return;
        XaiverTimelineDraft.SetEnabled(row, enabled);
        Changed();
    }

    private void Boolean(JsonObject row, string key, string label, bool fallback = false)
    {
        var value = row[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;
        if (ImGui.Checkbox(label, ref value)) { row[key] = value; Changed(); }
    }
    private bool Id(JsonObject row, string key, string label, bool optional, bool skill, Action? onEdit = null)
    {
        var original = uint.TryParse(Text(row, key), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
        // A double represents every UInt32 exactly; signed InputInt silently showed valid IDs as zero.
        var input = (double)original;
        var edited = ImGui.InputDouble(label, ref input, 0, 0, "%.0f");
        if (edited && TryRowId(input, out var id))
        {
            if (optional && id == 0) row.Remove(key); else row[key] = id;
            onEdit?.Invoke();
            Changed(EditGroup(label));
            original = id;
        }
        else if (edited) ImGui.TextDisabled("ID 須為 0 至 4294967295 的整數。");
        if (skill && original > 0) ShowAction(original);
        return edited;
    }
    private static void ShowAction(uint id)
    {
        if (Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(id, out var row) && !row.IsPvP)
            ImGui.TextDisabled(XaiverLocalActionRows.DisplayName(row));
        else ImGui.TextDisabled($"無法查到 PvE 技能 #{id}");
    }
    private static uint? EditGroup(string label) => ImGui.IsItemActive() ? ImGui.GetID(label) : null;

    private void Changed(uint? editGroup = null)
    {
        DraftMutated?.Invoke();
        var snapshot = draft.ToJson();
        editHistory.Record(snapshot, editGroup, RecentDraftId, DraftFileOrigin);
        RefreshDraft(snapshot);
    }

    private void RefreshDraft(string snapshot)
    {
        dirty = snapshot != savedSnapshot;
        if (!jsonEdited) json = "";
        validated = null;
        validationPending = true;
        validateAfter = Environment.TickCount64 + 250;
    }

    private void Reset(XaiverTimelineDraft next, bool keepJson = false, bool recordHistory = true, bool switchTab = true, Guid? recentId = null, XaiverTimelineFileOrigin? fileOrigin = null)
    {
        DraftMutated?.Invoke();
        jobRowIndex = 0;
        defenseSelection = 0;
        observedSelection = 0;
        observedFormDraft = null;
        draft = next; overviewPhaseGuid = null; anchorIndex = entryIndex = 0; focusedBossCue = null; status = "";
        resetRegionScroll = true; anchorNote = ""; selectedNode = selectedNodeGroup = null;
        jsonEdited = false;
        if (!keepJson)
        {
            RecentDraftId = recentId;
            DraftFileOrigin = fileOrigin;
        }
        var snapshot = draft.ToJson();
        editHistory.EndGroup();
        if (recordHistory)
        {
            openedDraftSnapshot = snapshot;
            editHistory.Record(snapshot, recentId: RecentDraftId, fileOrigin: DraftFileOrigin);
        }
        RefreshDraft(snapshot);
        if (keepJson) json = snapshot;
        else if (switchTab && draft.Format == XaiverTimelineDraftFormat.Opener) { requestOuterOpener = true; selectedTab = EditorTab; }
        else if (switchTab) selectedTab = XaiverUcobDefenseEditor.Handles(draft) || XaiverObservedEventDraft.Handles(draft) ? EditorTab :
            draft.Format == XaiverTimelineDraftFormat.Legacy && (draft.Root["Root"] is JsonObject || draft.Root["xaiverRaidBindings"] is JsonArray)
                ? "職業技能" : draft.Format == XaiverTimelineDraftFormat.Legacy ? "進階 JSON" : EditorTab;
    }
    private bool Check()
    {
        validationPending = false;
        validated = null;
        try
        {
            validated = draft.Validate();
            validationStatus = validated.Warnings.Count == 0
                ? "結構驗證通過。"
                : $"結構驗證通過，有 {validated.Warnings.Count} 項相容性提醒。";
            return true;
        }
        catch (FormatException ex)
        {
            validationStatus = ex.Message;
            return false;
        }
        catch (InvalidOperationException)
        {
            validationStatus = "草稿的節點結構無法驗證，請用進階 JSON 修正。";
            return false;
        }
    }

    private bool Attempt(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException or FormatException or InvalidOperationException)
        {
            status = ex is FormatException ? ex.Message : "無法完成編輯或檔案操作，原草稿未替換。";
            return false;
        }
    }
}
