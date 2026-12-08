using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>One workspace shared by both windows; editors are owned by job and profile, never by window.</summary>
internal sealed class XaiverJobOpenerWorkspace(Configuration config)
{
    private readonly Dictionary<uint, int> selections = new();
    private readonly Dictionary<(uint Job, int Profile), XaiverTimelineEditorPanel> editors = new();
    private static readonly string[] Profiles = ["主要自訂起手", "備用自訂起手"];

    internal void Draw(uint job)
    {
        var entry = XaiverRoleLab.Find(job);
        if (entry.Row == 0)
        {
            ImGui.TextDisabled("此職業不支援起手編輯。");
            return;
        }

        ImGui.PushID((int)job);
        try
        {
            if (!selections.TryGetValue(job, out var profile))
                profile = config.SelectedOpenerProfileByJob?.GetValueOrDefault(job) == 1 ? 1 : 0;
            ImGui.Combo("起手方案", ref profile, Profiles, Profiles.Length);
            selections[job] = profile;
            if (!editors.TryGetValue((job, profile), out var panel))
            {
                panel = new XaiverTimelineEditorPanel();
                var stored = (profile == 0 ? config.OpenerDraftsByJob : config.AlternateOpenerDraftsByJob)?.GetValueOrDefault(job);
                panel.LoadJobOpener(job, UiZhTw.Label(entry.Code), stored);
                editors[(job, profile)] = panel;
            }
            ImGui.PushID(profile);
            try { panel.DrawJobOpener(job, UiZhTw.Label(entry.Code), config, profile); }
            finally { ImGui.PopID(); }
        }
        finally { ImGui.PopID(); }
    }
}
