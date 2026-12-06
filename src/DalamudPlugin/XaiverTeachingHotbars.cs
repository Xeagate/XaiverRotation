using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.Attributes;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using XaiverRotation.Engine;
using NativeFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;

namespace Xaiver.Dalamud;

/// <summary>Draws a decoration over matching native skill icons. No native UI or input writes.</summary>
internal static class XaiverTeachingHotbars
{
    private enum Layout { Standard, Cross, DoubleCross }
    private readonly record struct Bar(string Name, Layout Layout, int Index);
    private static readonly Bar[] Bars = Names<AddonActionBar>().Concat(Names<AddonActionBarX>())
        .Select((name, index) => new Bar(name, Layout.Standard, index))
        .Concat(Names<AddonActionCross>().Select(name => new Bar(name, Layout.Cross, 0)))
        .Concat(Names<AddonActionDoubleCrossBase>().Select(name => new Bar(name, Layout.DoubleCross, 0)))
        .ToArray();

    private static string[] Names<T>() where T : struct =>
        typeof(T).GetCustomAttributes(typeof(AddonAttribute), false)
            .OfType<AddonAttribute>().SelectMany(a => a.AddonIdentifiers).ToArray();

    internal static unsafe void Draw(uint row, uint abgr)
    {
        if (row == 0) return;
        var native = NativeFramework.Instance();
        var ui = native == null ? null : native->GetUIModule();
        var contents = ui == null ? null : ui->GetRaptureHotbarModule();
        var actions = ActionManager.Instance();
        if (contents == null || actions == null) return;

        var color = XaiverHotbarTeachingPolicy.SafeColor(abgr);
        var alpha = color >> 24;
        var halo = (color & 0x00ffffff) | ((alpha / 4) << 24);
        var draw = ImGui.GetForegroundDrawList();
        foreach (var bar in Bars)
        {
            var address = (nint)Plugin.GameGui.GetAddonByName(bar.Name, 1);
            if (address == 0) continue;
            var nativeBar = (AddonActionBarBase*)address;
            if (!nativeBar->AtkUnitBase.IsVisible || nativeBar->AtkUnitBase.VisibilityFlags == 1 ||
                !Visible(nativeBar->AtkUnitBase.RootNode)) continue;
            var map = bar.Layout switch
            {
                Layout.Cross => ((AddonActionCross*)address)->RaptureHotbarId,
                Layout.DoubleCross => ((AddonActionDoubleCrossBase*)address)->BarTarget,
                _ => bar.Index,
            };
            if (map < 0 || map >= contents->Hotbars.Length) continue;
            var scale = nativeBar->AtkUnitBase.Scale;
            if (!float.IsFinite(scale) || scale is <= 0 or > 4) continue;

            ref var hotbar = ref contents->Hotbars[map];
            var visible = nativeBar->ActionBarSlotVector.AsSpan();
            var count = Math.Min(Math.Min(visible.Length, hotbar.Slots.Length), 16);
            for (var i = 0; i < count; i++)
            {
                var cell = visible[i];
                var icon = cell.Icon;
                if (icon == null || !Visible(&icon->AtkResNode)) continue;
                ref var slot = ref hotbar.Slots[i];
                var originalAction = slot.CommandType == RaptureHotbarModule.HotbarSlotType.Action &&
                    slot.OriginalApparentSlotType == RaptureHotbarModule.HotbarSlotType.Action &&
                    slot.ApparentSlotType == RaptureHotbarModule.HotbarSlotType.Action;
                if (!originalAction) continue;
                var adjusted = cell.ActionId != 0 ? actions->GetAdjustedActionId((uint)cell.ActionId) : 0;
                if (!XaiverHotbarTeachingPolicy.MatchesAction(row, originalAction, slot.ApparentActionId, adjusted))
                    continue;

                var node = &icon->AtkResNode;
                var extent = new Vector2(node->Width * scale, node->Height * scale);
                var min = new Vector2(node->ScreenX, node->ScreenY);
                if (!float.IsFinite(min.X) || !float.IsFinite(min.Y) ||
                    extent.X is < 8 or > 240 || extent.Y is < 8 or > 240) continue;
                var max = min + extent;
                draw.AddRect(min - new Vector2(2), max + new Vector2(2), halo, 5f, ImDrawFlags.None, 6f);
                draw.AddRect(min, max, color, 4f, ImDrawFlags.None, 2.5f);
            }
        }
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
