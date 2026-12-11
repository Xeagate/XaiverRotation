using System.Collections.Generic;

namespace Xaiver.Dalamud;

// Opt-in, local, render-only diagnostic. Deliberately no names or player inputs.
internal static class XaiverTeachingFrameTrace
{
    private static long frame, until;
    private static int records, paintedCount;
    private static string? last;
    private static Lane hud, hotbar;
    private static readonly List<string> slots = new(8);
    private readonly record struct Lane(uint Job, ulong Target, uint Row, string? Source)
    {
        public override string ToString() => Source == null ? "not-drawn" :
            $"{Source},job={Job},target=0x{Target:X},row={Row}";
    }

    internal static bool Recording { get; private set; }

    internal static void Start(long now)
    {
        until = now + 60_000;
        records = 0;
        last = null;
        Plugin.Log.Information("[TeachingFrame] Started: up to 60s or 180 changed frames.");
    }

    internal static void Stop()
    {
        if (until != 0) Plugin.Log.Information("[TeachingFrame] Stopped.");
        until = 0;
        Recording = false;
    }

    internal static bool Begin(long now)
    {
        if (until == 0) return false;
        if (now >= until || records >= 180) { Stop(); return false; }
        frame++;
        slots.Clear();
        paintedCount = 0;
        hud = hotbar = default;
        return Recording = true;
    }

    internal static void Hud(uint job, ulong target, uint row, string source) => hud = new(job, target, row, source);
    internal static void Hotbar(uint job, ulong target, uint row, string source) => hotbar = new(job, target, row, source);

    internal static void Slot(string bar, int page, int slot, uint command, uint apparent, uint cell, uint adjusted, bool painted)
    {
        if (painted) paintedCount++;
        if (slots.Count == 8) return;
        slots.Add($"{bar}/{page}/{slot} base={command} apparent={apparent} cell={cell} adjusted={adjusted} painted={painted}");
    }

    internal static void End()
    {
        Recording = false;
        var sample = $"HUD({hud}) Hotbar({hotbar}) Painted={paintedCount} Slots=[{string.Join("; ", slots)}]";
        if (sample == last) return;
        last = sample;
        records++;
        Plugin.Log.Information($"[TeachingFrame] frame={frame} {sample}");
    }
}
