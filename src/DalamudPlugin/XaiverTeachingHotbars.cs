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
                if (!highlight)
                {
                    if (traceSlot)
                        XaiverTeachingFrameTrace.Slot(bar.Name, (int)map, slotIndex, slot.CommandId,
                            slot.ApparentActionId, (uint)cell.ActionId, adjusted, painted: false);
                    continue;
                }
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
                DrawMarkup(draw, min, max, thickness, layers, halo);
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
        var min = origin + new Vector2(8f);
        var max = min + new Vector2(40f);
        draw.AddRectFilled(min, max, 0xff312b2b, 4f);
        draw.AddRect(min, max, 0xff716561, 4f);
        var caption = "技";
        draw.AddText(min + (new Vector2(40f) - ImGui.CalcTextSize(caption)) * .5f, 0xffefe6e1, caption);
        DrawMarkup(draw, min, max, thickness,
            XaiverHotbarTeachingPolicy.Layers(abgr, outline, effects, effect, now),
            XaiverHotbarTeachingPolicy.OuterEffect(abgr, effects, effect, now, 2350 + Math.Max(0L, now) % 2350));
        ImGui.Dummy(new Vector2(56f));
    }

    private static void DrawMarkup(ImDrawListPtr draw, Vector2 min, Vector2 max, float thickness,
        XaiverHotbarTeachingPolicy.HighlightLayers layers, XaiverHotbarTeachingPolicy.BreathHalo? halo)
    {
        if (halo is { } outer && XaiverHotbarTeachingPolicy.TryFitBorder(min, max, out _))
            DrawBreathHalo(draw, min, max, outer);
        if (layers.Outline != 0 && XaiverHotbarTeachingPolicy.TryFitBorder(min, max, out var outlineFrame, thickness))
            draw.AddRect(outlineFrame.Min, outlineFrame.Max, layers.Outline, outlineFrame.Radius, ImDrawFlags.None, outlineFrame.Width);
        if (layers.Effects.Tint == 0 || !XaiverHotbarTeachingPolicy.TryFitBorder(min, max, out var effectFrame)) return;

        // Effect geometry is its own inset layer, so the outline width and toggle do not control it.
        var glass = layers.Effects;
        var inset = new Vector2(MathF.Max(1.25f, effectFrame.Width * .55f));
        var edgeMin = effectFrame.Min + inset;
        var edgeMax = effectFrame.Max - inset;
        if (edgeMax.X <= edgeMin.X + 3 || edgeMax.Y <= edgeMin.Y + 3) return;
        var radius = MathF.Max(0, effectFrame.Radius - inset.X);
        var effectWidth = MathF.Min(2.0f, effectFrame.Width);
        draw.AddRect(edgeMin, edgeMax, glass.Tint, radius, ImDrawFlags.None, effectWidth);
        var rimWidth = MathF.Min(1.05f, effectWidth * .55f);
        var rimInset = new Vector2(effectWidth);
        if (edgeMax.X - edgeMin.X > 2 * effectWidth + 2 && edgeMax.Y - edgeMin.Y > 2 * effectWidth + 2)
            draw.AddRect(edgeMin + rimInset, edgeMax - rimInset, glass.InnerRim,
                MathF.Max(0, radius - rimInset.X), ImDrawFlags.None, rimWidth);
        var start = edgeMin + new Vector2(radius + rimWidth, 0);
        var end = new Vector2(edgeMin.X + (edgeMax.X - edgeMin.X) * .63f, start.Y);
        if (end.X > start.X + 1)
            draw.AddLine(start, end, glass.Sheen, rimWidth);
    }

    private static void DrawBreathHalo(ImDrawListPtr draw, Vector2 min, Vector2 max,
        XaiverHotbarTeachingPolicy.BreathHalo halo)
    {
        var edge = MathF.Min(max.X - min.X, max.Y - min.Y);
        var spacing = Math.Clamp(edge / 34f, .55f, 1.6f) * halo.Spread;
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
