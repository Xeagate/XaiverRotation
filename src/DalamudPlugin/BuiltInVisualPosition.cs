// SPDX-License-Identifier: MIT
using System;
using System.Numerics;

namespace Xaiver.Dalamud;

internal enum BuiltInVisualLane { None, Debuff, Timeline, Countdown }

// Only an in-memory draft. No saved/config positions are mutated by a drag.
internal sealed class BuiltInVisualPosition
{
    internal BuiltInVisualLane Lane { get; private set; }
    internal Vector2 Draft { get; private set; }
    internal bool Active => Lane != BuiltInVisualLane.None;
    internal bool Begin(BuiltInVisualLane lane, Vector2 at, bool allowed)
    {
        if (!allowed || Active || lane == BuiltInVisualLane.None || !Finite(at)) return false;
        Lane = lane; Draft = Vector2.Clamp(at, Vector2.Zero, Vector2.One); return true;
    }
    // The settings Preview button is the placement entry point for both bands.
    // Countdown keeps its independent timed preview and explicit position edit.
    internal bool BeginPreview(BuiltInVisualLane lane,Vector2 at,bool allowed,bool explicitPlacement,
        Action<BuiltInVisualLane,bool> beginSample)
    {
        if(!allowed||Active||lane is not (BuiltInVisualLane.Debuff or BuiltInVisualLane.Timeline or BuiltInVisualLane.Countdown))return false;
        var placing=explicitPlacement||lane is BuiltInVisualLane.Debuff or BuiltInVisualLane.Timeline;
        if(placing&&!Begin(lane,at,true))return false;
        try{beginSample(lane,placing);return true;}
        catch{Cancel();throw;}
    }
    internal void Move(Vector2 delta, Vector2 half, Vector2 screen, bool allowed)
    {
        if (!Check(allowed) || !Finite(delta) || !Finite(half) || !Finite(screen) ||
            screen.X <= 0 || screen.Y <= 0 || half.X < 0 || half.Y < 0) return;
        var least = Vector2.Min(half, screen / 2f);
        Draft = Vector2.Clamp(Draft * screen + delta, least, screen - least) / screen;
    }
    internal void Reset(Vector2 initial, bool allowed)
    {
        if (Check(allowed) && Finite(initial)) Draft = Vector2.Clamp(initial, Vector2.Zero, Vector2.One);
    }
    internal bool Commit(Func<BuiltInVisualLane, Vector2, bool> save, bool allowed)
    {
        if (!Check(allowed) || !save(Lane, Draft)) return false;
        Cancel(); return true;
    }
    internal bool Check(bool allowed)
    {
        if (!allowed) Cancel();
        return Active;
    }
    internal void Cancel() { Lane = BuiltInVisualLane.None; Draft = default; }
    private static bool Finite(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y);
}

internal static class BuiltInVisualGate
{
    internal static bool CanRead(bool master,bool logged,bool pvp,bool gpose,bool changing,bool cutscene,bool alive,bool training)
        => master && logged && !pvp && !gpose && !changing && !cutscene && alive && !training;
    internal static bool CanEdit(bool master,bool logged,bool pvp,bool gpose,bool changing,bool cutscene,bool alive,bool combat)
        => master && logged && !pvp && !gpose && !changing && !cutscene && alive && !combat;
    internal static bool CanPosition(BuiltInVisualLane lane,bool timelineEnabled,bool master,bool logged,bool pvp,
        bool gpose,bool changing,bool cutscene,bool alive,bool combat,bool training) =>
        CanEdit(master,logged,pvp,gpose,changing,cutscene,alive,combat) ||
        lane==BuiltInVisualLane.Timeline && timelineEnabled && combat &&
        CanRead(master,logged,pvp,gpose,changing,cutscene,alive,training);
    internal static bool LiveTimelinePlacement(bool active,BuiltInVisualLane lane,bool combat,bool allowed) =>
        active && lane==BuiltInVisualLane.Timeline && combat && allowed;
    internal static bool SuppressesLive(bool active,bool liveTimelinePlacement,bool preview) =>
        preview || active && !liveTimelinePlacement;
    internal static bool Fresh(long frame,long now) => frame > 0 && frame <= now && now-frame <= 500;
}

// Reject an already-active native countdown across unsafe transitions; a subsequent
// inactive sample arms the next genuine new countdown.
internal sealed class BuiltInCountdownGate
{
    private bool requireIdle;
    internal bool Blocked => requireIdle;
    internal void Unsafe() => requireIdle = true;
    internal bool Accept(bool active)
    {
        if (!requireIdle) return true;
        if (!active) requireIdle = false;
        return false;
    }
}
