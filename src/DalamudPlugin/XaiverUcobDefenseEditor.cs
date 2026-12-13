using System;
using System.Linq;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// Shared by the native editor and smoke tests. The production parser remains
// authoritative; validate a deep copy before accepting an edit.
internal static class XaiverUcobDefenseEditor
{
    internal static bool Handles(XaiverTimelineDraft draft) =>
        XaiverTimelineDraft.Text(draft.Root, "xaiverUcobPldStMitigation") == "4";

    internal static string Name(uint action) => action switch
    {
        XaiverUcobSheltron.Sentinel => "預警",
        XaiverUcobSheltron.Rampart => "鐵壁",
        XaiverUcobSheltron.Reprisal => "雪仇",
        3540 => "神聖幕簾",
        _ => "未知技能"
    };

    internal static uint[] Choices(XaiverUcobDefenseAssignment row) =>
        new[] { XaiverUcobSheltron.Rampart, XaiverUcobSheltron.Sentinel, XaiverUcobSheltron.Reprisal }
            .Where(id => XaiverUcobSheltron.AllowedAssignment(row with { Action = id })).ToArray();

    internal static XaiverTimelineDraft Replace(XaiverTimelineDraft draft, int index, int ordinal, uint action)
    {
        var copy = XaiverTimelineDraft.Open(draft.ToJson());
        var plan = copy.Validate();
        if (plan.UcobPldStMitigationVersion != 4 || index < 0)
            throw new FormatException("請先載入騎士 ST v4 減傷軸。");
        var rows = plan.UcobPldStDefenses;
        if (index < rows.Count)
        {
            var row = rows[index];
            if (!Choices(row).Contains(action) || ordinal is < 1 or > 12)
                throw new FormatException("此讀條不支援指定的技能或輪次。");
            if (rows.Where((_, i) => i != index).Any(a =>
                a.Phase == row.Phase && a.Cast == row.Cast && a.Ordinal == ordinal))
                throw new FormatException("該階段同一讀條的這一輪已有減傷，請選其他輪次。");
            var node = copy.Root["xaiverUcobPldStDefenses"]!.AsArray()[index]!.AsObject();
            node["Ordinal"] = ordinal;
            node["ActionId"] = action;
        }
        else
        {
            var order = plan.UcobPldStMornOrdinals.ToArray();
            var slot = index - rows.Count;
            if (slot >= order.Length || action != 3540 || ordinal is < 1 or > 5 ||
                order.Where((_, i) => i != slot).Contains(ordinal))
                throw new FormatException("幕簾只可選未重複的第 1–5 次分攤。");
            order[slot] = ordinal;
            var updated = new JsonArray();
            foreach (var value in order.OrderBy(v => v)) updated.Add(value);
            copy.Root["xaiverUcobPldStMornOrdinals"] = updated;
        }
        copy.Validate();
        return copy;
    }
}
