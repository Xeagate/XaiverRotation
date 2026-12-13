using System;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private const string ActLiveTab = "ACT 即時提示";
    private XaiverActLiveSession? actLive;
    private long actRetryAt;

    internal void StopActLive()
    {
        actLive?.Dispose();
        actLive = null;
    }

    private void DrawActLive()
    {
        ImGui.TextWrapped("先開啟 ACT 與 OverlayPlugin 的本機 WebSocket（127.0.0.1:10501）。此處預設關閉；只接收即時進區及事件，沒有讀檔、技能或移動控制。關閉時間軸視窗即中止連線。");
        var now = DateTimeOffset.UtcNow;
        var snapshot = actLive?.Current(now);
        var canStart = actLive is null || snapshot?.Link == XaiverActLiveSession.LinkState.Disconnected;
        ImGui.BeginDisabled(!canStart || Environment.TickCount64 < actRetryAt);
        if (ImGui.Button("連線到本機 ACT"))
        {
            StopActLive();
            actRetryAt = Environment.TickCount64 + 3000;
            actLive = new XaiverActLiveSession();
        }
        ImGui.EndDisabled();
        if (actLive is null) return;
        ImGui.SameLine();
        if (ImGui.Button("中止 ACT 連線"))
        {
            StopActLive();
            return;
        }
        snapshot = actLive.Current(now);
        ActionTimelineWindow.DrawCueText(snapshot.Link switch
        {
            XaiverActLiveSession.LinkState.Connecting => "連線中…",
            XaiverActLiveSession.LinkState.WaitingForLiveLog => "已連線，尚未收到即時 ACT 事件。",
            XaiverActLiveSession.LinkState.Receiving when !snapshot.HasZone => "收到 ACT 事件，尚未取得區域；請等待區域更新。",
            XaiverActLiveSession.LinkState.Receiving => "已收到即時 ACT 事件。",
            XaiverActLiveSession.LinkState.Stale => "超過 20 秒未收到即時事件，暫停顯示提示。",
            _ => "ACT 未連線或已斷線；請確認已啟動本機 OverlayPlugin，再按連線。",
        });
        ImGui.TextUnformatted("目前只支援 O4S 艾克斯迪司的火、冰、雷三項提示。");
        if (snapshot.Hint is { } hint) ActionTimelineWindow.DrawCueText(hint.Label);
    }
}
