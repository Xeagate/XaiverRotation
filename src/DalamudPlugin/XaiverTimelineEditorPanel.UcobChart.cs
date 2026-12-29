using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private static string UcobChartStatus(XaiverUcobChartCalibration.Spec spec,XaiverTimelinePlayback pb,
        IReadOnlyList<XaiverUcobChartCalibration.Evidence> observed)
    {
        if(!pb.InProgress||pb.Plan?.UcobDrkChartAnchors.Contains(spec)!=true)return "未載入本場對應錨點";
        var e=observed.FirstOrDefault(x=>x.Anchor==spec);
        if(e.Anchor.Guid is null)return "等待真實讀條";
        return e.State==XaiverUcobChartCalibration.EvidenceState.Invalidated
            ?"證據中斷（不校準）":
            $"本場 {e.Readbar.Start/1000d:0.000}s｜已觀察開始";
    }

    private void DrawUcobChartCalibration(JsonArray anchors)
    {
        bool teamPlan=validated?.UcobDrkStAssignments.Any(a=>a.TeamPlan)==true;
        var specs=XaiverUcobChartCalibration.ReadSpecs(anchors,teamPlan);
        var pb=Plugin.TimelinePlayback;
        var observed=pb.UcobChartEvidence;
        ImGui.TextWrapped($"{(teamPlan?"V4 25 個":"原版 8 個")}有來源的王技能錨點；本草稿對應 {specs.Count} 個。顯示本場原生讀條進度推回的開始時刻、角色與輪次及原參考差值。原表及行為組不覆寫，不增加任何送招。");
        if(ImGui.BeginTable("UcobChartCalibration",5,ImGuiTableFlags.RowBg|ImGuiTableFlags.ScrollY,new Vector2(0,190)))
        {
            try
            {
                ImGui.TableSetupScrollFreeze(0,1);
                ImGui.TableSetupColumn("原錨點／條件");ImGui.TableSetupColumn("戰報參考");
                ImGui.TableSetupColumn("本場／狀態");ImGui.TableSetupColumn("差值");ImGui.TableSetupColumn("來源／受擊");
                ImGui.TableHeadersRow();
                foreach(var spec in specs)
                {
                    var row=anchors.OfType<JsonObject>().First(a=>XaiverTimelineDraft.SameGuid(Text(a,"Guid"),spec.Guid));
                    var reference=XaiverTimelineDraft.Seconds(row,"Time");
                    var e=observed.FirstOrDefault(x=>x.Anchor==spec);
                    bool same=pb.InProgress&&pb.Plan?.UcobDrkChartAnchors.Contains(spec)==true&&e.Anchor.Guid is not null;
                    ImGui.TableNextRow();ImGui.TableNextColumn();ImGui.TextWrapped($"{Text(row,"Name")}｜P{spec.Phase} #{spec.Cast} 第{spec.Ordinal}次");
                    ImGui.TableNextColumn();ImGui.TextUnformatted($"{reference:0.000}s");
                    ImGui.TableNextColumn();ImGui.TextWrapped(UcobChartStatus(spec,pb,observed));
                    ImGui.TableNextColumn();ImGui.TextUnformatted(same&&e.State!=XaiverUcobChartCalibration.EvidenceState.Invalidated?
                        $"{e.Readbar.Start/1000d-reference:+0.000;-0.000;0.000}s":"—");
                    ImGui.TableNextColumn();ImGui.TextWrapped(same?
                        $"OID {e.Readbar.BossOid}／實體 {e.Readbar.Boss}；目標 {(XaiverUcobDrkMitigation.HasKnownTarget(e.Readbar.Target)?e.Readbar.Target.ToString():"未指定／範圍")}" :"—");
                }
            }
            finally{ImGui.EndTable();}
        }
        ImGui.TextWrapped("另外的原生階段訊號：不等於原圖表四個「本階段首筆施放」參考錨點，不能拿來計算那四個錨點的差值；結束也不猜測。");
        if(!pb.InProgress||pb.Plan?.UcobDrkChartAnchors.Count is not >0)
            ImGui.TextDisabled("尚無這份原生軸的本場觀察。");
        else foreach(var p in pb.UcobChartPhases)
            ImGui.TextUnformatted($"P{p.Phase} 原生階段觀察 {p.ObservedAt/1000d:0.000}s｜{(p.OrdinalVerified?"進入時輪次連續":"進入時輪次未確認")}");
        ImGui.TextDisabled("讀條開始不等於判定命中。原生減傷仍由原有受擊、輪次、冷卻、資源和授權驗證。");
        if(ImGui.CollapsingHeader("P3 本場輸出窗（唯讀）")) ActionTimelineWindow.DrawUcobOutputWindow(pb);
    }
}
