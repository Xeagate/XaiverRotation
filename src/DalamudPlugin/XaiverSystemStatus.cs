using System;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text.SeStringHandling;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// The native information-bar entry displays state and relays only an explicit left click.
internal sealed class XaiverSystemStatus : IDisposable
{
    private IDtrBarEntry? entry;
    private (string Prefix, string State, BitmapFontIcon Icon)? last;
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

    internal void Update(bool enabled, bool compact, bool loggedIn, XaiverModeIndicator indicator, XaiverFloatingMode selectedMode, uint job)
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
            var prefix = compact ? "X" : "Xaiver";
            var icon = JobIcon(job);
            var current = (prefix, state, icon);
            if (last != current)
            {
                entry.Text = Build(prefix, state, icon);
                entry.Tooltip = (SeString)(allowed ? "左鍵：關閉（OFF）→ 自動（AUTO）→ 手動（MANUAL）→ 關閉。" : "PvP 區域不支援 Xaiver 循環。");
                last = current;
            }
            if (!entry.Shown) entry.Shown = true;
        }
        catch (Exception ex)
        {
            failed = true;
            Plugin.Log.Warning(ex, "無法顯示 Xaiver 伺服器資訊列。");
        }
    }

    private static SeString Build(string prefix, string state, BitmapFontIcon icon)
    {
        var builder = new SeStringBuilder().AddText(prefix);
        if (icon != BitmapFontIcon.None)
            builder.AddText(" ").AddIcon(icon);
        return builder.AddText($": {state}").Build();
    }

    private static BitmapFontIcon JobIcon(uint job) => job switch
    {
        19 => BitmapFontIcon.Paladin,
        20 => BitmapFontIcon.Monk,
        21 => BitmapFontIcon.Warrior,
        22 => BitmapFontIcon.Dragoon,
        23 => BitmapFontIcon.Bard,
        24 => BitmapFontIcon.WhiteMage,
        25 => BitmapFontIcon.BlackMage,
        27 => BitmapFontIcon.Summoner,
        28 => BitmapFontIcon.Scholar,
        30 => BitmapFontIcon.Ninja,
        31 => BitmapFontIcon.Machinist,
        32 => BitmapFontIcon.DarkKnight,
        33 => BitmapFontIcon.Astrologian,
        34 => BitmapFontIcon.Samurai,
        35 => BitmapFontIcon.RedMage,
        37 => BitmapFontIcon.Gunbreaker,
        38 => BitmapFontIcon.Dancer,
        39 => BitmapFontIcon.Reaper,
        40 => BitmapFontIcon.Sage,
        41 => BitmapFontIcon.Viper,
        42 => BitmapFontIcon.Pictomancer,
        _ => BitmapFontIcon.None,
    };

    public void Dispose()
    {
        if (entry is null) return;
        entry.OnClick = null;
        entry.Remove();
        entry = null;
    }
}
