using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.Attributes;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Bounds = FFXIVClientStructs.FFXIV.Common.Math.Bounds;
using FFXIVClientStructs.FFXIV.Component.GUI;
using XaiverRotation.Engine;
using NativeFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;

namespace Xaiver.Dalamud;

/// <summary>Draws advice over matching skill icons and plays native visual pulses; never sends input.</summary>
internal static class XaiverTeachingHotbars
{
    private enum Layout { Standard, Cross, DoubleCross }
    private readonly record struct Bar(string Name, Layout Layout);
    private static readonly Bar[] Bars = Names<AddonActionBar>().Concat(Names<AddonActionBarX>())
        .Select(name => new Bar(name, Layout.Standard))
        .Concat(Names<AddonActionCross>().Select(name => new Bar(name, Layout.Cross)))
        .Concat(Names<AddonActionDoubleCrossBase>().Select(name => new Bar(name, Layout.DoubleCross)))
        .ToArray();

    private static string[] Names<T>() where T : struct =>
        typeof(T).GetCustomAttributes(typeof(AddonAttribute), false)
            .OfType<AddonAttribute>().SelectMany(a => a.AddonIdentifiers).ToArray();

    private const int MaximumPressBursts = 4;
    private readonly record struct PressBurst(uint Row, int Left, long Next, long Expires);
    private static readonly List<PressBurst> Presses = new(MaximumPressBursts);

    internal static void RecordPress(uint row, long now)
    {
        if (Presses.Count == MaximumPressBursts) Presses.RemoveAt(0);
        Presses.Add(new(row, Random.Shared.Next(2, 4), now, now + 650));
    }

    private static XaiverHotbarTeachingPolicy.BreathClock breathClock;

    internal static void ClearPresses() => Presses.Clear();

    internal static void ClearRecommendation() => breathClock = default;

    internal static unsafe bool Draw(uint row, uint abgr, long now, bool pressFeedback, float thickness,
        bool outline, bool effects, XaiverTeachingEffect effect, uint activeJob)
    {
        Span<uint> pulses = stackalloc uint[MaximumPressBursts];
        var pulseCount = 0;
        if (!pressFeedback) ClearPresses();
        for (var i = Presses.Count - 1; i >= 0; i--)
        {
            var press = Presses[i];
            if (now > press.Expires) { Presses.RemoveAt(i); continue; }
            if (now < press.Next) continue;
            pulses[pulseCount++] = press.Row;
            if (press.Left <= 1) Presses.RemoveAt(i);
            else Presses[i] = press with { Left = press.Left - 1, Next = now + Random.Shared.Next(100, 201) };
        }
        if (!outline && !effects) row = 0;
        var breathe = effects && row != 0 && effect == XaiverTeachingEffect.Breath;
        var age = breathClock.Update(breathe ? row : 0, now);
        if (row == 0 && pulseCount == 0) return false;
        var native = NativeFramework.Instance();
        var ui = native == null ? null : native->GetUIModule();
        var contents = ui == null ? null : ui->GetRaptureHotbarModule();
        var actions = ActionManager.Instance();
        if (contents == null || actions == null) return false;
        var matched = false;

        var layers = XaiverHotbarTeachingPolicy.Layers(abgr, outline, effects, effect, now);
        var halo = XaiverHotbarTeachingPolicy.OuterEffect(abgr, effects, effect, now, age);
        var draw = ImGui.GetForegroundDrawList();
        foreach (var bar in Bars)
        {
            var address = (nint)Plugin.GameGui.GetAddonByName(bar.Name, 1);
            if (address == 0) continue;
            var nativeBar = (AddonActionBarBase*)address;
            if (!nativeBar->AtkUnitBase.IsVisible || nativeBar->AtkUnitBase.VisibilityFlags == 1 ||
                !Visible(nativeBar->AtkUnitBase.RootNode)) continue;
            // The addon can change pages without changing its name.
            var expanded = bar.Layout == Layout.DoubleCross ? (AddonActionDoubleCrossBase*)address : null;
            var map = expanded != null ? expanded->BarTarget : nativeBar->RaptureHotbarId;
            var rightHalf = expanded != null && expanded->UseLeftSide == 0;
            if (map >= contents->Hotbars.Length) continue;
            var scale = nativeBar->AtkUnitBase.Scale;
            if (!float.IsFinite(scale) || scale is <= 0 or > 4) continue;

            ref var hotbar = ref contents->Hotbars[map];
            var visible = nativeBar->ActionBarSlotVector.AsSpan();
            var count = Math.Min(visible.Length, expanded != null ? 8 : 16);
            for (var i = 0; i < count; i++)
            {
                var slotIndex = XaiverHotbarTeachingPolicy.ResolveSlotIndex(i, expanded != null, rightHalf, hotbar.Slots.Length);
                if (slotIndex < 0) continue;
                var cell = visible[i];
                var icon = cell.Icon;
                if (icon == null || !Visible(&icon->AtkResNode)) continue;
                ref var slot = ref hotbar.Slots[slotIndex];
                var originalAction = slot.CommandType == RaptureHotbarModule.HotbarSlotType.Action &&
                    slot.OriginalApparentSlotType == RaptureHotbarModule.HotbarSlotType.Action &&
                    slot.ApparentSlotType == RaptureHotbarModule.HotbarSlotType.Action;
                if (!originalAction) continue;
                var adjusted = cell.ActionId != 0 ? actions->GetAdjustedActionId((uint)cell.ActionId) : 0;
                for (var pulse = 0; pulse < pulseCount; pulse++)
                {
                    if (!XaiverHotbarTeachingPolicy.MatchesPress(pulses[pulse], originalAction, slot.CommandId,
                            slot.ApparentActionId, adjusted)) continue;
                    nativeBar->PulseActionBarSlot(i); // Native visual only; never sends input or repeats the action.
                    break;
                }
                var highlight = row is 7487 or 36966
                    ? slot.CommandId == XaiverHotbarTeachingPolicy.SamuraiIaijutsuRoot &&
                      XaiverHotbarTeachingPolicy.MatchesSamuraiSnowMoonFlower(row, originalAction, slot.CommandId,
                          slot.ApparentActionId, actions->GetAdjustedActionId(slot.CommandId))
                    : activeJob == 19
                        ? XaiverHotbarTeachingPolicy.MatchesPaladinHint(row, originalAction, slot.CommandId, slot.ApparentActionId, adjusted)
                        : XaiverHotbarTeachingPolicy.MatchesAction(row, originalAction, slot.ApparentActionId, adjusted);
                bool traceSlot = XaiverTeachingFrameTrace.Recording && row != 0 &&
                    (highlight || slot.CommandId == row || slot.ApparentActionId == row || cell.ActionId == row ||
                     (row is 25788 or 36981) && slot.CommandId == 25788);
                if (!highlight && traceSlot)
                    XaiverTeachingFrameTrace.Slot(bar.Name, (int)map, slotIndex, slot.CommandId,
                        slot.ApparentActionId, (uint)cell.ActionId, adjusted, painted: false);
                if (!highlight) continue;
                matched = true;

                var node = &icon->AtkResNode;
                if (!TryReadBounds(cell.IconFrame, out var min, out var max))
                {
                    if (!TryReadBounds(node, out min, out max))
                    {
                        min = new Vector2(node->ScreenX, node->ScreenY);
                        max = min + new Vector2(node->Width * scale, node->Height * scale);
                    }
                }
                DrawMarkup(draw, min, max, thickness, layers, halo, effect, now);
                if (traceSlot)
                    XaiverTeachingFrameTrace.Slot(bar.Name, (int)map, slotIndex, slot.CommandId,
                        slot.ApparentActionId, (uint)cell.ActionId, adjusted, painted: true);
            }
        }
        return matched;
    }

    internal static void DrawEffectPreview(uint abgr, float thickness, bool outline, bool effects, XaiverTeachingEffect effect)
    {
        var now = Environment.TickCount64;
        var draw = ImGui.GetWindowDrawList();
        var origin = ImGui.GetCursorScreenPos();
        var min = origin + new Vector2(13f);
        var max = min + new Vector2(58f);
        draw.AddRectFilled(min, max, 0xff312b2b, 4f);
        draw.AddRect(min, max, 0xff716561, 4f);
        var caption = "技";
        draw.AddText(min + (new Vector2(58f) - ImGui.CalcTextSize(caption)) * .5f, 0xffefe6e1, caption);
        DrawMarkup(draw, min, max, thickness,
            XaiverHotbarTeachingPolicy.Layers(abgr, outline, effects, effect, now),
            XaiverHotbarTeachingPolicy.OuterEffect(abgr, effects, effect, now, 2350 + Math.Max(0L, now) % 2350), effect, now);
        ImGui.Dummy(new Vector2(84f));
    }

    private static void DrawMarkup(ImDrawListPtr draw, Vector2 min, Vector2 max, float thickness,
        XaiverHotbarTeachingPolicy.HighlightLayers layers, XaiverHotbarTeachingPolicy.BreathHalo? halo,
        XaiverTeachingEffect effect, long now)
    {
        if (halo is { } outer && XaiverHotbarTeachingPolicy.TryFitBorder(min, max, out _))
            DrawBreathHalo(draw, min, max, outer, effect);
        if (layers.Outline != 0 && XaiverHotbarTeachingPolicy.TryFitBorder(min, max, out var outlineFrame, thickness))
            draw.AddRect(outlineFrame.Min, outlineFrame.Max, layers.Outline, outlineFrame.Radius, ImDrawFlags.None, outlineFrame.Width);
        if (layers.Effects.Tint == 0 || !XaiverHotbarTeachingPolicy.TryFitEffectBorder(min, max, effect, out var effectFrame)) return;

        var glass = layers.Effects;
        var edgeMin = effectFrame.Min;
        var edgeMax = effectFrame.Max;
        var radius = effectFrame.Radius;
        var width = effectFrame.Width;
        // A persistent contrast keyline makes all five styles pop on busy icons; no center fill.
        draw.AddRect(edgeMin, edgeMax, XaiverHotbarTeachingPolicy.ContrastKeyline(glass.Tint),
            radius, ImDrawFlags.None, effectFrame.KeylineWidth);
        if (XaiverHotbarTeachingPolicy.NormalizeEffect(effect) == XaiverTeachingEffect.Spectrum)
        {
            DrawSpectrum(draw, edgeMin, edgeMax, width, glass, now);
            return;
        }
        draw.AddRect(edgeMin, edgeMax, glass.Tint, radius, ImDrawFlags.None, width);

        var rimInset = new Vector2(width * .94f);
        var rimWidth = MathF.Min(1.6f, width * .48f);
        void InnerRim(uint color)
        {
            if (edgeMax.X - edgeMin.X > 2 * rimInset.X + 2 && edgeMax.Y - edgeMin.Y > 2 * rimInset.Y + 2)
                draw.AddRect(edgeMin + rimInset, edgeMax - rimInset, color,
                    MathF.Max(0, radius - rimInset.X), ImDrawFlags.None, rimWidth);
        }

        switch (XaiverHotbarTeachingPolicy.NormalizeEffect(effect))
        {
            case XaiverTeachingEffect.Glass:
            {
                // Glass is a double rim with reflected light along the top and left edges.
                InnerRim(glass.InnerRim);
                var inset = MathF.Max(radius, width);
                var start = edgeMin + new Vector2(inset);
                var end = new Vector2(edgeMin.X + (edgeMax.X - edgeMin.X) * .68f, start.Y);
                if (end.X > start.X + 1) draw.AddLine(start, end, glass.Sheen, rimWidth);
                var leftEnd = new Vector2(start.X, edgeMin.Y + (edgeMax.Y - edgeMin.Y) * .46f);
                if (leftEnd.Y > start.Y + 1) draw.AddLine(start, leftEnd, glass.Sheen, rimWidth);
                break;
            }
            case XaiverTeachingEffect.Neon:
                // The tube stays lit; its four caps chase in a continuous clockwise wave.
                InnerRim(glass.InnerRim);
                DrawCorners(draw, edgeMin, edgeMax, glass.Sheen, width, ornate: false, now: now);
                break;
            case XaiverTeachingEffect.Breath:
                // Leave a steady, narrower double ring while the exterior gently breathes.
                InnerRim(glass.InnerRim);
                break;
            case XaiverTeachingEffect.Gold:
                // Mirrored specular glints sweep and reverse, lighting the angular brackets.
                DrawGoldSweep(draw, edgeMin, edgeMax, glass, width, now);
                DrawCorners(draw, edgeMin, edgeMax, glass.Sheen, width, ornate: true, now: now);
                break;
        }
    }

    private static void DrawCorners(ImDrawListPtr draw, Vector2 min, Vector2 max, uint color, float width, bool ornate, long now)
    {
        var edge = MathF.Min(max.X - min.X, max.Y - min.Y);
        if (edge < 16) return; // Keep microscopic scaled hotbar frames legible, never fill the centre.
        var baseLength = MathF.Min(edge * (ornate ? .29f : .19f), width * (ornate ? 3.2f : 2f));
        var inset = new Vector2(width * .6f);
        for (var x = -1; x <= 1; x += 2)
        for (var y = -1; y <= 1; y += 2)
        {
            var clockwise = y < 0 ? x < 0 ? 0 : 1 : x > 0 ? 2 : 3;
            var level = ornate ? XaiverHotbarTeachingPolicy.GoldCornerLevel(now, x > 0, y > 0) :
                XaiverHotbarTeachingPolicy.NeonCornerLevel(now, clockwise);
            // The base outline is unchanged. Only local caps stretch and brighten.
            var length = baseLength * (ornate ? .80f + .24f * level : .55f + .65f * level);
            var stroke = MathF.Max(1, width * .59f);
            var tint = XaiverHotbarTeachingPolicy.ScaleEffectAlpha(color, level);
            var corner = new Vector2(x < 0 ? min.X : max.X, y < 0 ? min.Y : max.Y) -
                new Vector2(x * inset.X, y * inset.Y);
            var horizontal = new Vector2(-x * length, 0);
            var vertical = new Vector2(0, -y * length);
            draw.AddLine(corner, corner + horizontal, tint, stroke);
            draw.AddLine(corner, corner + vertical, tint, stroke);
            if (ornate)
                draw.AddLine(corner + horizontal * .39f, corner + vertical * .39f, tint, stroke);
        }
    }

    private static void DrawGoldSweep(ImDrawListPtr draw, Vector2 min, Vector2 max,
        XaiverHotbarTeachingPolicy.GlassPalette palette, float width, long now)
    {
        var edge = MathF.Min(max.X - min.X, max.Y - min.Y);
        if (edge < 16) return;
        var inset = width * 1.1f;
        var left = min.X + inset;
        var right = max.X - inset;
        if (right - left <= 4) return;
        var phase = XaiverHotbarTeachingPolicy.GoldSweepPosition(now);
        // Two mirrored specular reflections move in opposite directions and ease at each edge.
        // The steady metal frame carries readability even at the dimmest point of the glint.
        Glint(min.Y + width * .60f, phase);
        Glint(max.Y - width * .60f, 1f - phase);

        void Glint(float y, float progress)
        {
            var middle = left + (right - left) * progress;
            var half = (right - left) * .14f;
            var glow = XaiverHotbarTeachingPolicy.ScaleEffectAlpha(palette.InnerRim, .62f);
            var core = palette.Sheen;
            var a = Math.Max(left, middle - half);
            var b = Math.Min(right, middle + half);
            var aCore = Math.Max(left, middle - half * .43f);
            var bCore = Math.Min(right, middle + half * .43f);
            draw.AddLine(new(a, y), new(b, y), glow, MathF.Max(1, width * .67f));
            draw.AddLine(new(aCore, y), new(bCore, y), core, MathF.Max(1, width * .36f));
        }
    }

    private static void DrawSpectrum(ImDrawListPtr draw, Vector2 min, Vector2 max, float width,
        XaiverHotbarTeachingPolicy.GlassPalette palette, long now)
    {
        // Four simultaneous edge hues plus one slow, uninterrupted traveling glint.
        // No brightness strobe: the same 6.5s color cycle drives the moving line.
        Span<Vector2> corners = stackalloc Vector2[4]
        {
            min, new(max.X, min.Y), max, new(min.X, max.Y)
        };
        for (var side = 0; side < 4; side++)
            draw.AddLine(corners[side], corners[(side + 1) & 3],
                XaiverHotbarTeachingPolicy.SpectrumEdge(palette.Tint, now, side), width);
        var progress = XaiverHotbarTeachingPolicy.SpectrumCycle(now) * 4;
        var currentSide = Math.Min(3, (int)progress);
        var fraction = progress - currentSide;
        const float segment = .23f;
        Travel(currentSide, fraction, Math.Min(1f, fraction + segment));
        if (fraction + segment > 1f) Travel((currentSide + 1) & 3, 0, fraction + segment - 1f);

        void Travel(int side, float from, float to)
        {
            // Span cannot be captured by a local function: derive endpoints from a non-captured switch.
            var a = Corner(side);
            var b = Corner((side + 1) & 3);
            draw.AddLine(Vector2.Lerp(a, b, from), Vector2.Lerp(a, b, to), palette.Sheen,
                MathF.Max(1f, width * .66f));
        }
        Vector2 Corner(int side) => side switch
        {
            0 => min, 1 => new(max.X, min.Y), 2 => max, _ => new(min.X, max.Y),
        };
    }

    private static void DrawBreathHalo(ImDrawListPtr draw, Vector2 min, Vector2 max,
        XaiverHotbarTeachingPolicy.BreathHalo halo, XaiverTeachingEffect effect)
    {
        var edge = MathF.Min(max.X - min.X, max.Y - min.Y);
        var spacing = XaiverHotbarTeachingPolicy.HaloSpacing(edge, halo.Spread, effect);
        if (spacing <= 0) return;
        var radius = edge / 10f;
        // Draw outwards only: the skill icon, its cooldown text, and the inner ring do not pulse.
        DrawRing(3f, halo.Outer);
        DrawRing(2f, halo.Middle);
        DrawRing(1f, halo.Near);
        void DrawRing(float layer, uint color)
        {
            var offset = new Vector2(spacing * layer);
            draw.AddRect(min - offset, max + offset, color, radius + offset.X, ImDrawFlags.None, spacing);
        }
    }

    private static unsafe bool TryReadBounds(AtkResNode* node, out Vector2 min, out Vector2 max)
    {
        min = max = default;
        if (node == null || !Visible(node)) return false;
        Bounds bounds = default;
        node->GetBounds(&bounds);
        min = new Vector2(bounds.Pos1.X, bounds.Pos1.Y);
        max = new Vector2(bounds.Pos2.X, bounds.Pos2.Y);
        return bounds.Width is >= 8 and <= 240 && bounds.Height is >= 8 and <= 240;
    }

    private static unsafe bool Visible(AtkResNode* node)
    {
        for (var depth = 0; node != null && depth < 32; depth++, node = node->ParentNode)
        {
            if (!node->IsVisible()) return false;
            if (node->ParentNode == null) return true;
        }
        return false;
    }
}
