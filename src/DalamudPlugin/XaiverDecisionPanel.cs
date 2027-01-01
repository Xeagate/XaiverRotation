using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverDecisionPanel
{
    private static long exportNoticeUntil;
    private static bool exportSucceeded;
    internal static void Draw(CombatAutoRotation rotation)
    {
        ImGui.TextUnformatted("循環判定・即時快照");
        var reason = CombatAutoRotation.StartBlockedReason();
        ImGui.TextWrapped(rotation.IsEnabled ? rotation.Status :
            reason ?? "環境條件已通過，等待手動啟動。");
        if (!rotation.IsEnabled && rotation.Status != "關閉" && rotation.Status != reason)
            ImGui.TextWrapped($"上次執行結果：{rotation.Status}");
        ImGui.Separator();
        var columns = ImGui.GetContentRegionAvail().X >= 555 ? 2 : 1;
        if (!ImGui.BeginTable("XaiverDecisionCards", columns, ImGuiTableFlags.SizingStretchSame))
            return;
        try
        {
            ImGui.TableNextColumn();
            using (var card = new DecisionCard("判定鏈", 224))
            {
                if (card.Visible)
                {
                    ControlWidgets.Header(rotation);
                    BulletWrapped($"模式已選擇：{UiZhTw.YesNo(rotation.IsEnabled)}；正在執行：{UiZhTw.YesNo(rotation.IsRunning)}");
                    ImGui.BulletText($"戰鬥中：{UiZhTw.YesNo(Plugin.Condition[ConditionFlag.InCombat])}");
                    var job = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
                    ImGui.BulletText($"已設定 PvE 預設：{UiZhTw.YesNo(Plugin.RotationEnabledFor(job))}");
                    BulletWrapped(reason is null ? "環境條件：通過" : $"環境條件：{reason}");
                    if (Plugin.IsTraining) ImGui.TextWrapped("練習模式：只顯示建議，不會施放技能。");
                    else if (Plugin.TimelineExecutor.Active && Plugin.TimelinePlayback.InProgress)
                        ImGui.TextWrapped("時間軸起手執行中，職業循環暫時等待。");
                }
            }
            ImGui.TableNextColumn();
            using (var card = new DecisionCard("技能佇列與施放時機", 188))
            {
                if (card.Visible) DrawTiming();
            }
        }
        finally { ImGui.EndTable(); }
        ImGui.Spacing();
        if (ImGui.CollapsingHeader("不出招診斷", ImGuiTreeNodeFlags.DefaultOpen))
            DrawObservedDecisions();
        if (ImGui.CollapsingHeader("下一招與預計目標", ImGuiTreeNodeFlags.DefaultOpen))
            ControlWidgets.DrawNextAction(rotation);
        if (ImGui.CollapsingHeader("最近送出的技能", ImGuiTreeNodeFlags.DefaultOpen))
            ControlWidgets.DrawTrace(compact: false);
    }

    private static void BulletWrapped(string text)
    {
        ImGui.Bullet(); // Positions the cursor on the same line for the accompanying text.
        ImGui.TextWrapped(text);
    }

    internal static void DrawAnonymousExport(uint job)
    {
        var entries = XaiverLiveDiagnostics.Recent.Snapshot(job);
        ImGui.TextWrapped("匿名診斷僅含本職業最近最多 96 筆、120 秒內的取樣；不包含名稱、角色或敵方物件 ID、聊天、路徑及自由文字。");
        if (ImGui.Button("複製匿名診斷 JSON"))
        {
            try
            {
                ImGui.SetClipboardText(XaiverAnonymousDiagnosticExport.Serialize(job, entries,
                    typeof(Plugin).Assembly.GetName().Version, Environment.TickCount64, DateTimeOffset.UtcNow));
                exportSucceeded = true;
            }
            catch (Exception) { exportSucceeded = false; }
            exportNoticeUntil = Environment.TickCount64 + 5000;
        }
        if (Environment.TickCount64 < exportNoticeUntil)
            ImGui.TextWrapped(exportSucceeded ? "已複製至剪貼簿，請自行檢視或分享；未寫檔或上傳。" : "未能複製診斷。");
    }

    private static void DrawObservedDecisions()
    {
        var job = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        var entries = XaiverLiveDiagnostics.Recent.Snapshot(job);
        DrawAnonymousExport(job);
        ImGui.TextWrapped("進階診斷開啟時，另保留本職業最近最多四次 8 秒未接受插件技能的匿名快照（也可能是正常機制），以及最多四次非一般結束的停止事件。僅在本次程式記憶體，未寫檔、未上傳。");
        void CopyRetained(string label, bool stopped)
        {
            var snapshot = XaiverLiveDiagnostics.Retained.Latest(job, stopped);
            if (snapshot is null)
            {
                ImGui.TextDisabled(label + "：尚無資料");
                return;
            }
            if (!ImGui.Button(label)) return;
            try { ImGui.SetClipboardText(snapshot); exportSucceeded = true; }
            catch (Exception) { exportSucceeded = false; }
            exportNoticeUntil = Environment.TickCount64 + 5000;
        }
        CopyRetained("複製上次長暫停快照", false);
        CopyRetained("複製上次停止原因快照", true);
        var pastPauses = XaiverLiveDiagnostics.Retained.History(job);
        var pastStops = XaiverLiveDiagnostics.Retained.History(job, stopped: true);
        if ((pastPauses.Count > 1 || pastStops.Count > 1) && ImGui.Button("複製近期停手快照合集"))
        {
            try
            {
                ImGui.SetClipboardText("{\"format\":\"xaiver-anonymous-stall-history\",\"pauses\":["+
                    string.Join(",",pastPauses)+"],\"stops\":["+string.Join(",",pastStops)+"]}");
                exportSucceeded = true;
            }
            catch (Exception) { exportSucceeded = false; }
            exportNoticeUntil = Environment.TickCount64 + 5000;
        }
        if (ImGui.Button("清除保留的匿名快照")) XaiverLiveDiagnostics.Retained.Clear();
        if (Environment.TickCount64 < exportNoticeUntil)
            ImGui.TextWrapped(exportSucceeded ? "已複製至剪貼簿，請自行檢視或分享；未寫檔或上傳。" : "未能複製診斷。");

        if (entries.Count == 0)
        {
            ImGui.TextWrapped("尚未記錄此職業的判定。請選擇模式並進入 PvE 戰鬥；未能啟動時可先看上方的環境條件。");
            return;
        }

        ImGui.TextWrapped("依來源分列近期判定。單一候選的停用或未就緒，不代表整個循環失敗。");
        if (!ImGui.BeginTable("##RotationDiagnosticEvents", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable |
            ImGuiTableFlags.ScrollY, new Vector2(0, 156))) return;
        try
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("來源");
            ImGui.TableSetupColumn("判定");
            ImGui.TableSetupColumn("說明");
            ImGui.TableHeadersRow();
            var visible = 0;
            foreach (var e in entries)
            {
                if (++visible > 24) break;
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(e.Stage switch
                {
                    XaiverDecisionStage.Activation => "啟動",
                    XaiverDecisionStage.RotationGate => "當下狀態",
                    XaiverDecisionStage.Candidate => "候選檢查",
                    _ => "送出",
                });
                ImGui.TableNextColumn();
                ImGui.TextWrapped(ReasonLabel(e.Reason));
                ImGui.TableNextColumn();
                var age = Math.Max(0, Environment.TickCount64 - e.Tick) / 1000d;
                var row = e.Row == 0 ? "" : $"技能 #{e.Row}　";
                var native = e.NativeStatus == 0 ? "" : $"遊戲狀態碼 {e.NativeStatus}　";
                ImGui.TextWrapped($"{row}{native}{e.Detail}{(string.IsNullOrEmpty(e.Detail) ? "" : "　")}{age:F1} 秒前");
            }
        }
        finally { ImGui.EndTable(); }
    }

    private static string ReasonLabel(XaiverDecisionReason reason) => reason switch
    {
        XaiverDecisionReason.RuntimeCheckpoint => "共通執行檢查點",
        XaiverDecisionReason.RotationStopped => "循環已停止",
        XaiverDecisionReason.HostUnavailable => "環境或角色資料未就緒",
        XaiverDecisionReason.JobDisabled => "職業循環未啟用",
        XaiverDecisionReason.SkillData => "循環或技能資料檢查失敗",
        XaiverDecisionReason.TargetUnavailable => "缺少符合條件的攻擊目標",
        XaiverDecisionReason.WaitingForCombat => "尚未進入戰鬥",
        XaiverDecisionReason.Recovery => "倒下，等待戰鬥續接",
        XaiverDecisionReason.ClientBusy => "詠唱或原生佇列忙碌",
        XaiverDecisionReason.AnimationLock => "等待動畫鎖",
        XaiverDecisionReason.Recast => "觀察到公共冷卻",
        XaiverDecisionReason.SkillDisabled => "候選技能未啟用",
        XaiverDecisionReason.BurstHeldByJob => "依職業設定保留爆發技",
        XaiverDecisionReason.NativeNotReady => "遊戲回報候選未就緒",
        XaiverDecisionReason.Training => "練習模式，只提示",
        XaiverDecisionReason.NativeRejected => "遊戲未接受送出",
        XaiverDecisionReason.Accepted => "已送出，不等於命中",
        _ => XaiverLiveDiagnostics.ExtendedReasonLabel(reason) ?? "本幀未送出，未確定單一原因",
    };

    private static unsafe void DrawTiming()
    {
        var player = Plugin.ObjectTable.LocalPlayer;
        var manager = ActionManager.Instance();
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || player is null ||
            manager == null)
        {
            ImGui.TextDisabled("目前沒有可讀取的 PvE 戰鬥資料。");
            return;
        }
        ControlWidgets.GcdBar();
        ImGui.BulletText($"遊戲技能佇列：{(manager->ActionQueued ? "有待執行技能" : "空")}");
        ImGui.BulletText($"詠唱中：{UiZhTw.YesNo((player.StatusFlags & StatusFlags.IsCasting) != 0)}");
        var animation = manager->AnimationLock;
        ImGui.BulletText(float.IsFinite(animation) ? $"動畫鎖：{MathF.Max(0, animation):F2} 秒" : "動畫鎖：—");
        ImGui.TextWrapped("佇列是遊戲讀值，不等於 Xaiver 的下一個動作。");
    }

    private readonly struct DecisionCard : IDisposable
    {
        internal DecisionCard(string label, float height)
        {
            ImGui.PushID(label);
            Visible = XaiverWindowSurface.BeginRegion("##Card", new Vector2(0, height), true, 0.48f);
            if (Visible)
            {
                ImGui.TextUnformatted(label);
                ImGui.Separator();
            }
        }

        internal bool Visible { get; }
        public void Dispose()
        {
            ImGui.EndChild();
            ImGui.PopID();
        }
    }
}
