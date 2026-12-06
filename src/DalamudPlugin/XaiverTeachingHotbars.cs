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
    private readonly record struct Bar(string Name, Layout Layout);
    private static readonly Bar[] Bars = Names<AddonActionBar>().Concat(Names<AddonActionBarX>())
        .Select(name => new Bar(name, Layout.Standard))
        .Concat(Names<AddonActionCross>().Select(name => new Bar(name, Layout.Cross)))
        .Concat(Names<AddonActionDoubleCrossBase>().Select(name => new Bar(name, Layout.DoubleCross)))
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
