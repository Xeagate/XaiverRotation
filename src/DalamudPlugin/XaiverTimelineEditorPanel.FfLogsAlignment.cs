using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private XaiverFfLogsSegmentAlignment.Result? ffLogsAxisAlignment;
    private string? ffLogsAlignedDraftJson;
    private readonly Dictionary<string,XaiverFfLogsTimelineImport.BossEvent> ffLogsAnchorPins = new(StringComparer.OrdinalIgnoreCase);

    private void ClearExistingAxisAlignment()
    {
        ffLogsAxisAlignment=null;
        ffLogsAlignedDraftJson=null;
        ffLogsAnchorPins.Clear();
    }

    private void DrawFfLogsExistingAxisAlignment(XaiverFfLogsTimelineImport.Report report,
        XaiverFfLogsTimelineImport.Fight fight, XaiverFfLogsTimelineImport.Actor actor)
    {
        ImGui.BeginDisabled(jsonEdited || ffLogsSelectedSkills.Count==0);
        if(ImGui.Button("與目前原時間軸分段對照（唯讀）"))
        {
            ClearExistingAxisAlignment();
            Refresh();
        }
        ImGui.EndDisabled();
        if(ffLogsAxisAlignment is not { } alignment) return;
        if(jsonEdited || draft.ToJson()!=ffLogsAlignedDraftJson)
        {
            ClearExistingAxisAlignment();
            ImGui.TextDisabled("原草稿已修改；請重新建立分段對照。");
            return;
        }
        ImGui.TextWrapped("沿用目前開啟的原錨點與行為組。實際戰報讀條開始與命中資料分開；同技能多次可人工改選。估算與所有對照均不改草稿、不新增行為、不改變實戰權限。");
        bool changed=false;
        if(ImGui.BeginTable("XaiverFFLogsExistingAnchorAlignment",5,ImGuiTableFlags.RowBg|ImGuiTableFlags.ScrollY,new Vector2(0,220)))
        {
            try
            {
                ImGui.TableSetupScrollFreeze(0,1);
                ImGui.TableSetupColumn("原錨點／同步");
                ImGui.TableSetupColumn("原秒數");
                ImGui.TableSetupColumn("戰報秒數");
                ImGui.TableSetupColumn("依據／輪次");
                ImGui.TableSetupColumn("候選事件");
                ImGui.TableHeadersRow();
                foreach(var row in alignment.Anchors)
                {
                    ImGui.PushID(row.Guid);
                    try
                    {
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn(); ImGui.TextWrapped($"{row.Name}｜{row.SyncKind}");
                        ImGui.TableNextColumn(); ImGui.TextUnformatted($"{row.NominalSeconds:0.000}");
                        ImGui.TableNextColumn(); ImGui.TextUnformatted(row.LogMs is long t?$"{t/1000d:0.000}":"—");
                        ImGui.TableNextColumn();
                        ImGui.TextWrapped($"{KindName(row.Kind)}｜原P{(row.Phase==0?"?":row.Phase.ToString())}／第{(row.Occurrence==0?"?":row.Occurrence.ToString())}次");
                        if(row.NpcNameId>0) ImGui.TextDisabled($"原 NPC 名稱 ID {row.NpcNameId}");
                        if(ImGui.IsItemHovered()) ImGui.SetTooltip(row.Detail);
                        ImGui.TableNextColumn();
                        if(row.Candidates.Count>0)
                        {
                            string Label(XaiverFfLogsTimelineImport.BossEvent e)=>
                                $"{(e.ReportTimeMs-fight.StartMs)/1000d:0.000}s｜#{e.ActionId}｜來源 {(e.SourceId==0?"未知":$"{e.SourceId}:{e.SourceInstance}")}｜目標 {(e.TargetId==0?"未知":e.TargetId.ToString())}｜{e.Kind}";
                            if(ImGui.BeginCombo("##PinEvent",ffLogsAnchorPins.TryGetValue(row.Guid,out var pin)?Label(pin):"選擇核對事件"))
                            {
                                try
                                {
                                    if(ImGui.Selectable("清除人工選擇",!ffLogsAnchorPins.ContainsKey(row.Guid)))
                                    { ffLogsAnchorPins.Remove(row.Guid); changed=true; }
                                    int n=0;
                                    foreach(var candidate in row.Candidates)
                                        if(ImGui.Selectable(Label(candidate)+$"##{n++}",ffLogsAnchorPins.TryGetValue(row.Guid,out var chosen)&&chosen==candidate))
                                        { ffLogsAnchorPins[row.Guid]=candidate; changed=true; }
                                }
                                finally{ImGui.EndCombo();}
                            }
                        }
                        else ImGui.TextDisabled("無可核對事件");
                    }
                    finally{ImGui.PopID();}
                }
            }
            finally{ImGui.EndTable();}
        }
        if(changed){ Refresh(); return; }
        ImGui.TextWrapped($"選定玩家技能 {alignment.Placements.Count} 筆；其中 {alignment.Placements.Count(p=>p.Estimated)} 筆估算／未定位。區間偏移只供人工編輯參考。");
        if(ImGui.BeginTable("XaiverFFLogsExistingSkillPlacement",4,ImGuiTableFlags.RowBg|ImGuiTableFlags.ScrollY,new Vector2(0,170)))
        {
            try
            {
                ImGui.TableSetupScrollFreeze(0,1);
                ImGui.TableSetupColumn("戰報技能");
                ImGui.TableSetupColumn("戰報秒數");
                ImGui.TableSetupColumn("原錨點");
                ImGui.TableSetupColumn("區間偏移（參考）");
                ImGui.TableHeadersRow();
                var names=alignment.Anchors.ToDictionary(a=>a.Guid,a=>a.Name);
                foreach(var row in alignment.Placements)
                {
                    ImGui.TableNextRow(); ImGui.TableNextColumn(); ImGui.TextWrapped($"{row.Skill.Name} #{row.Skill.ActionId}");
                    ImGui.TableNextColumn(); ImGui.TextUnformatted($"{row.Skill.OffsetMs/1000d:0.000}");
                    ImGui.TableNextColumn(); ImGui.TextWrapped(names.GetValueOrDefault(row.AnchorGuid,"未定位"));
                    ImGui.TableNextColumn(); ImGui.TextWrapped(row.AnchorGuid.Length==0?row.Detail:$"+{row.OffsetSeconds:0.000}s｜{(row.Estimated?"估算":"對照")}");
                    if(ImGui.IsItemHovered()) ImGui.SetTooltip(row.Detail);
                }
            }
            finally{ImGui.EndTable();}
        }

        void Refresh()
        {
            try
            {
                ffLogsAxisAlignment=XaiverFfLogsSegmentAlignment.Compare(draft,report,fight.Id,actor.Id,
                    new HashSet<uint>(ffLogsSelectedSkills),ffLogsAnchorPins,FfLogsLocalActionName);
                // Upstream pin changes can invalidate downstream candidates. Drop stale
                // labels, but do not silently promote another event to a confirmed match.
                foreach(var row in ffLogsAxisAlignment.Anchors)
                    if(ffLogsAnchorPins.TryGetValue(row.Guid,out var pin)&&!row.Candidates.Contains(pin))
                        ffLogsAnchorPins.Remove(row.Guid);
                ffLogsAlignedDraftJson=draft.ToJson();
                ffLogsError=null;
            }
            catch(FormatException ex){ClearExistingAxisAlignment();ffLogsError=ex.Message;}
        }
    }
    private static string KindName(XaiverFfLogsSegmentAlignment.MatchKind kind)=>kind switch
    {
        XaiverFfLogsSegmentAlignment.MatchKind.Boundary=>"戰報邊界",
        XaiverFfLogsSegmentAlignment.MatchKind.ReportCandidate=>"單一候選",
        XaiverFfLogsSegmentAlignment.MatchKind.UserMapped=>"人工對照",
        XaiverFfLogsSegmentAlignment.MatchKind.Derived=>"推算／估算",
        XaiverFfLogsSegmentAlignment.MatchKind.Ambiguous=>"多候選／估算",
        _=>"未確認／估算"
    };
}
