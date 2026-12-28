using System;
using System.Globalization;
using System.Numerics;
using System.Linq;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private int ultimateEncounter, ultimatePhase, highEndEncounter, highEndPhase;

    private void DrawUltimateLibrary()
    {
        ImGui.TextWrapped("每個絕本一條完整時間軸。選絕本與 Phase 就能編輯；存檔保留該絕本的全部 Phase。");
        var encounters = XaiverUltimateTimelines.Encounters;
        var titles = encounters.Select(e => e.Name).ToArray();
        if (ImGui.Combo("絕本", ref ultimateEncounter, titles, titles.Length)) ultimatePhase = 0;
        var encounter = encounters[ultimateEncounter];
        var phases = XaiverUltimateTimelines.EditablePhases(encounter).Select(p => p.Name).ToArray();
        ImGui.Combo("Phase", ref ultimatePhase, phases, phases.Length);
        if (ImGui.Button("編輯所選 Phase"))
            Attempt(() =>
            {
                var selected = XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft, encounter, ultimatePhase);
                if (selected is null)
                {
                    // An older saved draft or manually edited anchor may have lost its Phase marker.
                    // Never regenerate over changes when the selected encounter is already open.
                    var sameEncounter = draft.IsFullUltimateReference &&
                        Text(draft.Root["xaiverUltimateSource"] as JsonObject, "path") == encounter.SourcePath + ".txt";
                    if (!sameEncounter && dirty && draft.ToJson() != openedDraftSnapshot)
                    {
                        status = "目前草稿有未儲存的修改。請先另存新檔，再切換絕本。";
                        return;
                    }
                    if (!sameEncounter)
                        Reset(XaiverUltimateTimelines.CreateFullDraft(encounter));
                    selected = XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft, encounter, ultimatePhase);
                }
                if (selected is { } index) anchorIndex = index;
                focusedBossCue = null;
                resetRegionScroll = true;
                selectedTab = EditorTab;
                status = selected is not null ? "正在編輯完整時間軸。可切換 Phase，修改會留在這份草稿。" :
                    "已回到目前草稿；所選 Phase 錨點已改動，請在左側清單確認。";
            });
        ImGui.SameLine();
        if(ImGui.Button("開啟內建原時間軸"))
            Attempt(()=>
            {
                if(dirty&&draft.ToJson()!=openedDraftSnapshot){status="目前有未儲存的修改。請先另存新檔；不覆蓋現有檔案。";return;}
                Reset(XaiverUltimateTimelines.CreateFullDraft(encounter));
                if(XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft,encounter,ultimatePhase) is { } index)anchorIndex=index;
                focusedBossCue=null;resetRegionScroll=true;selectedTab=EditorTab;
                status="已開啟本版內建原時間軸；已核對團減列預設關閉，原使用者檔未改。";
            });
        ImGui.TextDisabled("原參考秒數不作實戰觸發；已核對的依職業團減可在原事件行單獨開啟。");
        if (ImGui.CollapsingHeader("零式／極本來源參考（6 本）")) DrawHighEndLibrary();
    }
    private void DrawHighEndLibrary()
    {
        ImGui.TextWrapped("沿用原時間軸圖表；來源區段各自計時，合併刻度僅供閱讀。完全不能實戰預備或送技。");
        var all=XaiverHighEndTimelines.Encounters;
        var names=all.Select(e=>e.Title).ToArray();
        if(ImGui.Combo("高難副本", ref highEndEncounter,names,names.Length))highEndPhase=0;
        var encounter=all[highEndEncounter];
        var phases=XaiverHighEndTimelines.Phases(encounter).Select(p=>$"{p.Id} {p.Name}").ToArray();
        ImGui.Combo("來源區段",ref highEndPhase,phases,phases.Length);
        if(ImGui.Button("開啟高難原編輯器時間軸"))
            Attempt(()=>
            {
                var same=XaiverHighEndTimelines.Source(draft)==encounter;
                if(!same&&dirty&&draft.ToJson()!=openedDraftSnapshot)
                { status="目前有未儲存修改；先另存，再切換副本。";return; }
                if(!same)Reset(XaiverHighEndTimelines.CreateFullDraft(encounter));
                if(XaiverHighEndTimelines.PhaseIndex(draft,encounter,highEndPhase) is { } index)anchorIndex=index;
                focusedBossCue=null;resetRegionScroll=true;selectedTab=EditorTab;
                status="已開啟高難來源圖表（參考-only）；不會修改其他草稿或自動觸發。";
            });
        ImGui.TextWrapped(XaiverHighEndTimelines.SourceLink(encounter));
    }

    private void DrawHighEndNativeCalibration()
    {
        if(XaiverHighEndTimelines.Source(draft) is not { } encounter)
        {ImGui.TextDisabled("來源身分無法核對；不顯示本場校準。");return;}
        DrawPhaseEvidenceCapture(encounter.Territory);
        if(XaiverHighEndNativeCalibration.For(encounter.Territory) is not { } spec)
        {
            ImGui.TextWrapped(encounter.Id=="m10s"
                ? "M10S #46520 在開場 #46518 及其他機制之後，尚未核對其前置／階段證據；保留來源參考，不當開場第一筆讀條。"
                : "這本仍只有來源參考；未核對原生首輪。");
            return;
        }
        var model=XaiverHighEndCalibrationObservation.Model;
        ImGui.TextWrapped("本場王讀條校準（唯讀）：核對原王開場讀條；M9S 可另記錄首段後續實際讀條、群組及轉場候選，必須脫戰預備、同一王實例及連續本場觀察；不啟動時間軸或技能，不把來源秒數當觸發。");
        ImGui.TextWrapped($"來源 P1 第1次｜AID #{spec.Aid} OID 0x{spec.BossOid:X}｜CFC {spec.ContentFinder}｜5 秒原生讀條／{(spec.AttackType==3?"來源物理":"來源魔法")}；來源偏移 {spec.ReferenceMs/1000d:0.###}s（參考）");
        if(spec.SyncId is null) ImGui.TextDisabled("來源只有原事件列，沒有同步列；不新增同步錨點。");
        ImGui.BeginDisabled(!XaiverHighEndCalibrationObservation.CanPrepare(encounter.Territory));
        if(ImGui.Button("預備唯讀首輪觀察"))XaiverHighEndCalibrationObservation.Prepare(encounter.Territory);
        ImGui.EndDisabled();
        if(model.Selected is not null)
        {
            ImGui.SameLine();
            if(ImGui.Button("停止唯讀觀察"))XaiverHighEndCalibrationObservation.Reset();
        }
        if(model.Selected==spec)
        {
            ImGui.TextWrapped(model.Note);
            if(model.Evidence is { } e)
            {
                ImGui.TextWrapped($"本場讀條起點：{e.Start/1000d:0.###}s（進戰取樣零點，讀條進度推回）｜與來源參考差 {((e.Start-spec.ReferenceMs)/1000d):+0.###;-0.###;0}s。");
                ImGui.TextWrapped($"原王實例 {e.Boss}｜讀條目標 {e.Target}｜首次／最後核對樣本 {e.FirstSample/1000d:0.###}s／{e.LastSample/1000d:0.###}s。讀條消失不等於效果；未觀察原生 ActionEffect，不聲稱全隊受擊。");
                if(model.ProjectNext(draft) is { } next)
                {
                    ImGui.TextWrapped($"唯讀下一讀條區間｜AID #{next.Spec.Aid}｜從已觀察首讀條加上來源的相對讀條間隔 {(next.Spec.ReferenceMs-spec.ReferenceMs)/1000d:0.###}s。");
                    if(next.State==XaiverHighEndNativeCalibration.NextStatus.Estimated)
                        ImGui.TextWrapped($"估計下一讀條中心 {next.EstimatedStart/1000d:0.###}s，來源參考搜尋範圍 {next.Lower/1000d:0.###}–{next.Upper/1000d:0.###}s（不是實際讀條、倒數或信賴區間）。");
                    if(next.Actual is { } actual)
                        ImGui.TextWrapped($"第二次獨立原生讀條 {actual.Start/1000d:0.###}s；原先估計 {next.EstimatedStart/1000d:0.###}s；本場相對估計偏差 {next.ErrorMs/1000d:+0.###;-0.###;0}s。原王實例 {actual.Boss}，無效果／傷害證據。");
                    ImGui.TextWrapped(next.Note);
                }
                if(spec.Territory==1321&&model.PhaseJournal.Started)
                {
                    var journal=model.PhaseJournal;
                    ImGui.TextWrapped($"P1 唯讀實際讀條記錄：{journal.Note}");
                    if(journal.Third is { } third)ImGui.TextWrapped($"原王 #45898 起點 {third.Start/1000d:0.###}s（定位讀條；非命中）。");
                    if(journal.Cohort.Count>0)ImGui.TextWrapped($"#45941 Vampette 不同實例觀察 {journal.Cohort.Count} 筆（群組候選，不對應來源單列時鐘）。");
                    if(journal.Fifth is { } fifth)ImGui.TextWrapped($"原王 #45875 起點 {fifth.Start/1000d:0.###}s（非全隊受擊或相位完成證據）。");
                    foreach(var edge in journal.BoundaryCandidates)
                        ImGui.TextWrapped($"{edge.Kind}｜AID #{edge.Aid} OID 0x{edge.Oid:X} 實例 {edge.Actor}｜本場取樣 {edge.At/1000d:0.###}s（P2 時計未知）。");
                }
                else if(XaiverHighEndNativeCalibration.ForNext(spec.Territory) is null)
                    ImGui.TextDisabled("本來源沒有可核對的下一讀條同步相對間隔；需新的實際錨點，不作估計。");
            }
        }
        else ImGui.TextDisabled("尚未預備這本的唯讀觀察。");
    }

    private static void DrawPhaseEvidenceCapture(uint territory)
    {
        if(territory is not (1321 or 1323))return;
        var capture=XaiverPhaseEvidenceObservation.Model;
        ImGui.TextWrapped("單場匿名唯讀觀察：M9／M10 原王、指定角色的讀條樣本、同實例可選取邊沿及指定狀態存在；只作本場核對，不執行技能。ACT 有連線時亦收錄同場指定讀條、效果宣告、場地／標記／狀態，不等於實際命中或相位已完成的證明。");
        ImGui.BeginDisabled(!XaiverPhaseEvidenceObservation.CanPrepare(territory));
        if(ImGui.Button("預備新一場匿名觀察"))XaiverPhaseEvidenceObservation.Prepare(territory);
        ImGui.EndDisabled();
        if(capture.Territory==territory&&capture.State!=XaiverPhaseEvidenceCapture.CaptureState.Idle)
        {
            string state=capture.State switch
            {
                XaiverPhaseEvidenceCapture.CaptureState.AwaitPrepull=>"等待安全脫戰原王",
                XaiverPhaseEvidenceCapture.CaptureState.Ready=>"已預備，等待進戰",
                XaiverPhaseEvidenceCapture.CaptureState.Recording=>"本場記錄中",
                _=>"已停止（保留可複製的資料）",
            };
            string reason=capture.StoppedBy switch
            {
                XaiverPhaseEvidenceCapture.StopReason.Roster=>"｜隊伍身分不完整／改變",
                XaiverPhaseEvidenceCapture.StopReason.Scope=>"｜副本／人物狀態改變",
                XaiverPhaseEvidenceCapture.StopReason.Gap=>"｜取樣中斷",
                XaiverPhaseEvidenceCapture.StopReason.Ambiguous=>"｜物件身分歧義",
                XaiverPhaseEvidenceCapture.StopReason.MissingPrepull=>"｜缺少脫戰原王證據",
                XaiverPhaseEvidenceCapture.StopReason.Duration or XaiverPhaseEvidenceCapture.StopReason.Capacity=>"｜達觀察上限",
                XaiverPhaseEvidenceCapture.StopReason.Wipe or XaiverPhaseEvidenceCapture.StopReason.CombatEnded=>"｜本場結束",
                XaiverPhaseEvidenceCapture.StopReason.Exception=>"｜取樣失敗",
                _=>"",
            };
            ImGui.TextWrapped($"{state}{reason}；本場取樣 {capture.Count}/{XaiverPhaseEvidenceCapture.Limit}（最長180秒，停止後留在記憶體；開始新場才清除）。");
            ImGui.TextWrapped($"ACT 選配證據 {capture.ActCount}/{XaiverPhaseEvidenceCapture.ActLimit} 筆；原生+ACT 同王同讀條核對 {capture.ActCorroborated} 筆。未核對的事件只作候選，不改時間軸校準或既有施放條件。");
            if(capture.Active&&ImGui.Button("停止本場匿名觀察"))XaiverPhaseEvidenceObservation.Stop();
            ImGui.BeginDisabled(capture.Count==0);
            if(ImGui.Button("停止並複製本場匿名觀察 JSON"))
            {
                XaiverPhaseEvidenceObservation.Stop();
                ImGui.SetClipboardText(capture.Export());
            }
            ImGui.EndDisabled();
            ImGui.TextDisabled("僅按下才複製；沒有角色姓名、原始物件 ID、聊天、路徑或位置；不存檔、不上傳。");
        }
        ImGui.Separator();
    }

    private void DrawUltimateBossTrack(JsonObject phase)
    {
        var rows = XaiverUltimateTimelines.BossTrack(draft, phase);
        ImGui.TextUnformatted($"此 Phase 的副本技能／機制（{rows.Count}）");
        ImGui.TextDisabled(draft.IsHighEndReference?"圖表各來源區段獨立計時；參考事件、同步列都不是本場讀條／命中。":"選事件只編輯到下一個事件開始的區間。全場與原始秒數僅供校準。");
        if (draft.Root["Entries"] is not JsonArray entries) return;
        if (focusedBossCue is null || entries.IndexOf(focusedBossCue) < 0 ||
            !InRegion(focusedBossCue, (JsonArray)draft.Root["Anchors"]!))
        {
            if (rows.Count != 0)
            {
                entryIndex = rows[0].EntryIndex;
                focusedBossCue = At(entries, entryIndex);
            }
            else focusedBossCue = null;
                resetRegionScroll = true;
        }
        if (rows.Count == 0)
        {
            ImGui.TextDisabled("此 Phase 沒有內建的副本事件。");
            return;
        }

        ImGui.PushID(Text(phase, "Guid"));
        try
        {
            var width = ImGui.GetContentRegionAvail().X;
            var em = ImGui.GetFontSize();
            var showOriginal = width >= 29 * em;
            var height = MathF.Min((rows.Count + 1) * (em + 7), 10 * em);
            if (!ImGui.BeginTable("##UltimateBossTrack", showOriginal ? 4 : 3,
                    ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY,
                    new Vector2(0, height))) return;
            try
            {
                ImGui.TableSetupScrollFreeze(0, 1);
                ImGui.TableSetupColumn(draft.IsHighEndReference?"拼接刻度":"全場秒數", ImGuiTableColumnFlags.WidthFixed, 5.7f * em);
                ImGui.TableSetupColumn("Phase 內", ImGuiTableColumnFlags.WidthFixed, 5.4f * em);
                if (showOriginal) ImGui.TableSetupColumn(draft.IsHighEndReference?"來源偏移":"原始秒數", ImGuiTableColumnFlags.WidthFixed, 5.7f * em);
                ImGui.TableSetupColumn("副本技能／機制", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableHeadersRow();
                foreach (var row in rows)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(BossClock(row.TimelineSeconds));
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted($"+{BossClock(row.PhaseSeconds)}");
                    var original = row.SourceSeconds.ToString("0.##", CultureInfo.InvariantCulture);
                    if (showOriginal)
                    {
                        ImGui.TableNextColumn();
                        ImGui.TextDisabled(original);
                    }
                    ImGui.TableNextColumn();
                    var kind = row.Kind switch
                    {
                        XaiverUltimateBossCueKind.CastStart => "讀條",
                        XaiverUltimateBossCueKind.ActionEffect => "施放／命中",
                        XaiverUltimateBossCueKind.Dialogue => "台詞",
                        _ => "機制",
                    };
                    var highEnd= draft.IsHighEndReference && At(entries,row.EntryIndex) is { } highEndEntry
                        ? XaiverHighEndTimelines.Describe(draft,phase,highEndEntry):null;
                    if(highEnd is { } highEndDetail)kind=highEndDetail.Kind;
                    var prefix = row.Enabled ? "" : "（停用）";
                    var tags = BossTagLabel(row.Tags);
                    var typed=(At(entries,row.EntryIndex)?["EntryGroup"]?["Actions"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob");
                    var uwuSource = XaiverUltimateTimelines.UwuSourceEvidence(draft,row);
                    var uwuLive = uwuSource.HasValue ?
                        XaiverUltimateTimelines.UwuObservedReadbar(draft,row,Plugin.TimelinePlayback) : null;
                    var highEndObserved=highEnd is { } highEndWitness
                        ? XaiverHighEndCalibrationObservation.Model.Project(draft,highEndWitness):null;
                    var evidenceLabel = highEndObserved??(uwuLive is { } witnessed ? $"【本場讀條 {witnessed.PlannedAt/1000d:0.###}s】" :
                        uwuSource.HasValue ? "【AID "+uwuSource.Value.Aid+"・來源參考】" : "");
                    var typedLabel=typed is null?"":XaiverTimelineDraft.Flag(typed,"Enabled")?"【依職團減：開】":"【依職團減：關】";
                    if (ImGui.Selectable($"{prefix}{tags}{typedLabel}[{kind}] {row.Name}{evidenceLabel}###BossTrackRow{row.EntryIndex}", ReferenceEquals(focusedBossCue, At(entries, row.EntryIndex))))
                    {
                        entryIndex = row.EntryIndex;
                        focusedBossCue = At(entries, row.EntryIndex);
                        resetRegionScroll = true;
                    }
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.BeginTooltip();
                        ImGui.TextUnformatted(tags + row.Name);
                        ImGui.TextUnformatted($"英文原名：{row.OriginalName}");
                        ImGui.TextUnformatted(draft.IsHighEndReference?$"來源相對偏移 {original} 秒（名義）":$"原始 {original} 秒｜來源第 {row.SourceLine} 行");
                        if(highEnd is { } evidence)
                        {
                            ImGui.TextWrapped($"來源 {evidence.PhaseId}／{evidence.SourceClock}｜{evidence.SourceId}");
                            ImGui.TextWrapped(evidence.Description);
                            if(highEndObserved is not null)
                                ImGui.TextWrapped(highEndObserved+"（本場進戰取樣零點；估計與實際讀條均不是 ActionEffect 命中或全隊受擊證明）");
                        }
                        if (row.SourceLabel.Length != 0) ImGui.TextUnformatted($"來源分支：{row.SourceLabel}");
                        if (uwuSource is { } source)
                        {
                            ImGui.TextUnformatted($"來源 AID {source.Aid}｜{source.Actor} OID 0x{source.Oid:X}（不是 NameId）");
                            var sourceKind = source.SourceKind switch
                            {
                                "readbar-sync-reference" => "歷史讀條同步",
                                "effect-reference" => "歷史效果",
                                "same-event-forcejump-reference" => "歷史同事件跳轉",
                                _ => "未分類",
                            };
                            ImGui.TextWrapped($"來源事件：{sourceKind}（僅參考）｜{source.SourceStatus}；來源區段輪次 {source.SourceOrdinal?.ToString() ?? "未定"}，不是本場輪次。");
                            if (source.CastMs>0) ImGui.TextUnformatted($"已核對來源讀條長度：{source.CastMs/1000d:0.###} 秒（非本場觀察）");
                            ImGui.TextWrapped(source.Recipient);
                            if(source.Witness.Length != 0) ImGui.TextWrapped($"FFLogs 見證：{source.Witness}（來源時間，非本場觸發）");
                            if(uwuLive is { } live)
                                ImGui.TextWrapped($"本場原生讀條起點：{live.PlannedAt/1000d:0.###} 秒；核對樣本：{live.ObservedAt/1000d:0.###} 秒。這不是歷史效果列的命中時間，也不是實際送技證明。");
                            else ImGui.TextWrapped("未有此列本場原生讀條證據；來源資料不自行同步或送技。");
                        }
                        ImGui.EndTooltip();
                    }
                }
            }
            finally { ImGui.EndTable(); }
        }
        finally { ImGui.PopID(); }
    }

    private static string BossTagLabel(XaiverUltimateMechanicTags tags) =>
        (tags.HasFlag(XaiverUltimateMechanicTags.Tankbuster) ? "【坦克死刑】" : "") +
        (tags.HasFlag(XaiverUltimateMechanicTags.Raidwide) ? "【全體傷害】" : "") +
        (tags.HasFlag(XaiverUltimateMechanicTags.Area) ? "【範圍 AOE】" : "") +
        (tags.HasFlag(XaiverUltimateMechanicTags.Enrage) ? "【狂暴】" : "");

    private static string BossClock(double seconds) =>
        double.IsFinite(seconds) ? seconds.ToString("0.##", CultureInfo.InvariantCulture) + "s" : "未設定";

}
