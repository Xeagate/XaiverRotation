using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Uses the actual floating-window catalog. Overrides are temporary and never change saved settings.</summary>
internal static class XaiverTimelineJobControls
{
    internal sealed record Descriptor(string Key, string Label, bool Inverted = false, uint[]? SkillRows = null,
        Func<Configuration, bool>? ReadSaved = null);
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
        var maximumColumns = batch ? XaiverJobCombatControls.Columns : 1;
        var columns = Math.Clamp((int)(ImGui.GetContentRegionAvail().X /
            MathF.Max(1, ImGui.GetFontSize() * 8.5f)), 1, maximumColumns);
        if (!ImGui.BeginTable("##TimelineJobOptionGrid", columns,
                ImGuiTableFlags.SizingStretchSame)) return;
        try
        {
            foreach (var descriptor in ForJob(job).DistinctBy(x => x.Key))
            {
                // Keep the legacy descriptor for imported node labels, but never expose an ineffective toggle.
                if (descriptor.Key == FlagKey(XaiverMeleeQuickOption.Position)) continue;
                ImGui.TableNextColumn();
                ImGui.PushID(descriptor.Key);
                try
                {
                    var configured = read(descriptor.Key);
                    var saved = Plugin.SavedJobOptionConfiguration is { } config &&
                        descriptor.ReadSaved?.Invoke(config) == true;
                    var on = configured ?? saved;
                    var state = on ? "開" : "關";
                    var fill = on ? 0x69D2ABu : 0x272A2Fu;
                    var hover = on ? 0x82E0BDu : 0x30343Au;
                    var border = on ? 0x91E8C9u : 0x606A74u;
                    var ink = on ? XaiverColor.FromHex(0x10271Eu) : XaiverColor.White;
                    var height = MathF.Max(ImGui.GetFrameHeight(), 1.55f * ImGui.GetFontSize());
                    bool hoverItem, pressed, clear;
                    ImGui.PushStyleColor(ImGuiCol.Button, XaiverColor.FromHex(fill).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.ButtonHovered, XaiverColor.FromHex(hover).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.ButtonActive, XaiverColor.FromHex(hover).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.Border, XaiverColor.FromHex(border).ToAbgr());
                    ImGui.PushStyleColor(ImGuiCol.Text, ink.ToAbgr());
                    try
                    {
                        pressed = ImGui.Button(descriptor.Label + "　" + state + (configured.HasValue ? "＊" : "") + "###Option",
                            new Vector2(-1, height));
                        hoverItem = ImGui.IsItemHovered();
                        clear = configured.HasValue && ImGui.IsItemClicked(ImGuiMouseButton.Right);
                    }
                    finally { ImGui.PopStyleColor(5); }
                    if (hoverItem)
                        ImGui.SetTooltip(configured.HasValue ? "已設定在此節點；右鍵取消此節點的變更。" :
                            "沿用職業設定；按一下即可設定此節點的開關。");
                    if (clear) write(descriptor.Key, null);
                    else if (pressed) write(descriptor.Key, !on);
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
        for(int i=applied.Count-1;i>=0;i--)
            if(applied[i].Key==key)return applied[i].Enabled;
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
            if (change.Key == FlagKey(XaiverMeleeQuickOption.Position)) continue;
            if (!change.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var descriptor = descriptors.FirstOrDefault(x => x.Key == change.Key);
            if (descriptor is null || !Enum.TryParse<T>(change.Key[prefix.Length..], out var flag)) continue;
            if (baseline.HasFlag(flag) != (change.Enabled != descriptor.Inverted)) baseline = toggle(baseline, flag);
        }
        return baseline;
    }
}
