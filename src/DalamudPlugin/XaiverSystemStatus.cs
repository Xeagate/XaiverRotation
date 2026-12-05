using System;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text.SeStringHandling;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// The native information-bar entry displays state and relays only an explicit left click.
internal sealed class XaiverSystemStatus : IDisposable
{
    private IDtrBarEntry? entry;
    private string? last;
    private bool failed;
    private readonly Action<DtrInteractionEvent> relayClick;

    internal XaiverSystemStatus(Action requestModeCycle)
    {
        relayClick = interaction =>
        {
            if (entry?.Shown == true && interaction.ClickType == MouseClickType.Left &&
                interaction.ScrollDirection == MouseScrollDirection.None)
                requestModeCycle();
        };
    }

    internal void Update(bool enabled, bool compact, bool loggedIn, XaiverModeIndicator indicator, XaiverFloatingMode selectedMode)
    {
        if (failed) return;
        try
        {
            if (!enabled || !loggedIn)
            {
                if (entry is not null)
                {
                    if (entry.OnClick is not null) entry.OnClick = null;
                    if (entry.Shown) entry.Shown = false;
                }
                return;
            }
            entry ??= Plugin.DtrBar.Get("XaiverRotation");
            var allowed = indicator != XaiverModeIndicator.PvpOff;
            var handler = allowed ? relayClick : null;
            if (entry.OnClick != handler) entry.OnClick = handler;
            var state = indicator switch
            {
                XaiverModeIndicator.PvpOff => "PvP OFF",
                XaiverModeIndicator.Auto => "AUTO",
                XaiverModeIndicator.Manual => "MANUAL",
                XaiverModeIndicator.Practice => selectedMode == XaiverFloatingMode.Auto ? "AUTO (PRACTICE)" : "MANUAL (PRACTICE)",
                _ => "OFF",
            };
            var text = compact ? $"X: {state}" : $"Xaiver: {state}";
            if (text != last)
            {
                entry.Text = (SeString)text;
                entry.Tooltip = (SeString)(allowed ? "左鍵：關閉（OFF）→ 自動（AUTO）→ 手動（MANUAL）→ 關閉。" : "PvP 區域不支援 Xaiver 循環。");
                last = text;
            }
            if (!entry.Shown) entry.Shown = true;
        }
        catch (Exception ex)
        {
            failed = true;
            Plugin.Log.Warning(ex, "無法顯示 Xaiver 伺服器資訊列。");
        }
    }

    public void Dispose()
    {
        if (entry is null) return;
        entry.OnClick = null;
        entry.Remove();
        entry = null;
    }
}
