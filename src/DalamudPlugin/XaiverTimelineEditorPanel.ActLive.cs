using System;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private const string ActLiveTab = "ACT 即時提示";
    private readonly XaiverActConnectionController actLive = new(() => new XaiverActLiveSession());
    private Configuration? actLiveConfiguration;

    internal void InitializeActLive(Configuration configuration)
    {
        actLiveConfiguration = configuration;
        actLive.SetAutoConnect(configuration.ActAutoConnectOnStartup, Environment.TickCount64);
    }

    internal void TickActLive(long now, uint entity, uint territory) => actLive.Tick(now, DateTimeOffset.UtcNow, entity, territory);
    internal XaiverActLiveSession.Snapshot? ActSnapshot() => actLive.Current(DateTimeOffset.UtcNow);
    internal void StopActLive() => actLive.Dispose();
    internal void OnActLiveWindowClosed() => actLive.OnWindowClosed();

    private void DrawActLive()
    {
        ImGui.TextWrapped("先開啟 ACT 與 OverlayPlugin 的本機 WebSocket（127.0.0.1:10501）。只接收即時進區及事件，沒有讀檔、技能或移動控制。");
        var now = Environment.TickCount64;
        if (actLiveConfiguration is { } configuration)
        {
            var auto = configuration.ActAutoConnectOnStartup;
            if (ImGui.Checkbox("啟動時自動連線", ref auto))
            {
                actLive.SetAutoConnect(auto, now);
                configuration.ActAutoConnectOnStartup = auto;
                configuration.Save();
            }
        }
        ImGui.TextWrapped("勾選後，即使沒有開啟編輯器，插件也會在背景接上本機 ACT；取消勾選會立即中止連線。也可只中止本次，不改下次啟動設定。");

        ImGui.BeginDisabled(!actLive.CanConnectManually(now));
        if (ImGui.Button("連線到本機 ACT")) actLive.ConnectManually(now);
        ImGui.EndDisabled();
        var utcNow = DateTimeOffset.UtcNow;
        var snapshot = actLive.Current(utcNow);
        if (snapshot is not null || actLive.NextAttemptAt is not null)
        {
            ImGui.SameLine();
            if (ImGui.Button("中止本次 ACT 連線"))
            {
                actLive.DisconnectForSession();
                return;
            }
        }
        if (actLive.NextAttemptAt is { } next)
        {
            var seconds = Math.Max(0, (next - now + 999) / 1000);
            ActionTimelineWindow.DrawCueText($"等待本機 ACT，{seconds} 秒後重試。");
        }
        else if (actLive.DisconnectedForSession)
            ActionTimelineWindow.DrawCueText("本次已中止，不會再自動連線。");
        else
        {
            ActionTimelineWindow.DrawCueText(snapshot?.Link switch
            {
                XaiverActLiveSession.LinkState.Connecting => "連線中…",
                XaiverActLiveSession.LinkState.WaitingForLiveLog => "已連線，尚未收到即時 ACT 事件。",
                XaiverActLiveSession.LinkState.Receiving when snapshot is { HasZone: false } => "收到 ACT 事件，尚未取得區域；請等待區域更新。",
                XaiverActLiveSession.LinkState.Receiving => "已收到即時 ACT 事件。",
                XaiverActLiveSession.LinkState.Stale => "超過 20 秒未收到即時事件，暫停顯示提示。",
                _ => "ACT 未連線或已斷線；請確認已啟動本機 OverlayPlugin，再按連線。",
            });
        }
        ImGui.TextUnformatted("O4S 艾克斯迪司火、冰、雷提示；M9S／M10S 可在原時間軸的匿名觀察加入 ACT 交叉證據。");
        if (snapshot?.Hint is { } hint) ActionTimelineWindow.DrawCueText(hint.Label);
        ImGui.TextWrapped("高難雙來源：ACT 非必要，與遊戲角色及副本一致後，才接收指定事件；僅核對，未查證的事件不會移動時鐘或施放技能。");
        ImGui.TextUnformatted("ACT 本人狀態｜O4S／絕妖星：加速度炸彈");
        ActionTimelineWindow.DrawCueText(snapshot?.SelfStatus switch
        {
            { Kind: XaiverActSelfStatus.ConfirmedKind.Removed } => "已收到 ACT 本人狀態移除事件；不代表機制判定成功。",
            { EstimatedEnd: { } ends } when ends > utcNow => $"已收到 ACT 本人狀態取得事件；估計剩餘 {(ends - utcNow).TotalSeconds:0.0} 秒。",
            { Kind: XaiverActSelfStatus.ConfirmedKind.Gained } => "估計倒數已到，ACT 尚未確認移除。",
            _ when snapshot?.StatusScope is null => "目前無法以 ACT 和遊戲同時確認本人與副本。",
            _ => "尚未收到可核實的本人狀態事件；不代表狀態已移除。",
        });
    }
}
