using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using GameAction = Lumina.Excel.Sheets.Action;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Uses the actual floating-window catalog. Overrides are temporary and never change saved settings.</summary>
internal static class XaiverTimelineJobControls
{
    internal sealed record Descriptor(string Key, string Label, bool Inverted = false, uint[]? SkillRows = null);
    private static readonly Dictionary<uint, IReadOnlyList<Descriptor>> cached = new();

    internal static IReadOnlyList<Descriptor> ForJob(uint job)
    {
        if (XaiverRoleLab.Find(job).Row == 0) return [];
        if (!cached.TryGetValue(job, out var descriptors))
            cached[job] = descriptors = XaiverJobCombatControls.DescribeForTimeline(job);
        return descriptors;
    }

    internal static void DrawOptionGrid(uint job, bool batch, Func<string, bool?> read, Action<string, bool?> write)
    {
        if (!ImGui.BeginTable("##TimelineJobOptionGrid", batch ? XaiverJobCombatControls.Columns : 1,
                ImGuiTableFlags.SizingStretchSame)) return;
        try
        {
            var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
            foreach (var descriptor in ForJob(job).DistinctBy(x => x.Key))
            {
                ImGui.TableNextColumn();
                ImGui.PushID(descriptor.Key);
                try
                {
                    var value = read(descriptor.Key);
                    var state = value == true ? "開" : value == false ? "關" : "—";
                    // Use distinct opaque surfaces and a text state, not colour alone.
                    var fill = value == true ? 0x176B57u : value == false ? 0x813C43u : 0x282F38u;
                    var hover = value == true ? 0x19745Eu : value == false ? 0x8D424Bu : 0x394653u;
                    var border = value == true ? 0x79E1B8u : value == false ? 0xF39FA3u : 0x788895u;
                    var height = MathF.Max(ImGui.GetFrameHeight(), 1.55f * ImGui.GetFontSize());
                    var width = ImGui.GetContentRegionAvail().X;
                    var canShowIcon = ImGui.CalcTextSize(descriptor.Label + "　" + state).X +
                        height + 2 * ImGui.GetStyle().FramePadding.X < width;
                    var icon = 0u;
                    if (canShowIcon && descriptor.SkillRows is { Length: > 0 } && sheet.TryGetRow(descriptor.SkillRows[0], out var row))
                        icon = (uint)row.Icon;
                    bool hoverItem, pressed;
                    ImGui.PushStyleColor(ImGuiCol.Button, XaiverColor.FromHex(fill).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.ButtonHovered, XaiverColor.FromHex(hover).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.ButtonActive, XaiverColor.FromHex(hover).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.Border, XaiverColor.FromHex(border).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.Text, XaiverColor.White.ToAbgr());
                    try
                    {
                        pressed = ImGui.Button((icon != 0 ? "　 " : "") + descriptor.Label + "　" + state + "##Option",
                            new Vector2(-1, height));
                        hoverItem = ImGui.IsItemHovered();
                        if (icon != 0 && Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(icon), out var image) &&
                            image.TryGetWrap(out var wrap, out _))
                        {
                            var size = ImGui.GetFontSize();
                            var min = ImGui.GetItemRectMin() + new Vector2(4, (height - size) * .5f);
                            ImGui.GetWindowDrawList().AddImage(wrap.Handle, min, min + new Vector2(size),
                                Vector2.Zero, Vector2.One, 0xffffffffu);
                        }
                    }
                    finally { ImGui.PopStyleColor(5); }
                    if (hoverItem)
                        ImGui.SetTooltip($"{descriptor.Label}：{(value == true ? "開啟" : value == false ? "關閉" : "保持原設定")}。點按切換。");
                    if (pressed)
                        write(descriptor.Key, value switch { null => true, true => false, _ => null });
                }
                finally { ImGui.PopID(); }
            }
        }
        finally { ImGui.EndTable(); }
    }

    internal static string FlagKey<T>(T flag) where T : struct, Enum => $"{typeof(T).Name}:{flag}";
    internal static string SkillKey(uint first) => $"skill:{first}";

    internal static bool HasOverride(uint job, string key) =>
        Plugin.TimelinePlayback.JobOptionsFor(job).Any(x => x.Key == key);

    internal static bool EffectiveSkill(uint job, uint row, bool baseline)
    {
        if (row == 0) return baseline;
        var applied = Plugin.TimelinePlayback.JobOptionsFor(job);
        if (applied.Count == 0) return baseline;
        var descriptors = ForJob(job);
        return XaiverTimelineJobOptionPolicy.EffectiveSkill(applied, row, baseline,
            (key, candidate) => descriptors.Any(d => d.Key == key && d.SkillRows?.Contains(candidate) == true));
    }

    internal static bool EffectiveBoolean(uint job, string key, bool baseline)
    {
        var applied = Plugin.TimelinePlayback.JobOptionsFor(job);
        if (applied.Count == 0 || !ForJob(job).Any(d => d.Key == key)) return baseline;
        foreach (var change in applied)
            if (change.Key == key) return change.Enabled;
        return baseline;
    }

    internal static T EffectiveFlags<T>(uint job, T baseline, Func<T, T, T> toggle) where T : struct, Enum
    {
        var applied = Plugin.TimelinePlayback.JobOptionsFor(job);
        if (applied.Count == 0) return baseline;
        var prefix = typeof(T).Name + ":";
        var descriptors = ForJob(job);
        foreach (var change in applied)
        {
            if (!change.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var descriptor = descriptors.FirstOrDefault(x => x.Key == change.Key);
            if (descriptor is null || !Enum.TryParse<T>(change.Key[prefix.Length..], out var flag)) continue;
            if (baseline.HasFlag(flag) != (change.Enabled != descriptor.Inverted)) baseline = toggle(baseline, flag);
        }
        return baseline;
    }
}
