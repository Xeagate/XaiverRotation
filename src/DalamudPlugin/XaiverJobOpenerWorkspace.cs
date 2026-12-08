using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>One workspace shared by both windows; editors are owned by job and profile, never by window.</summary>
internal sealed class XaiverJobOpenerWorkspace(Configuration config)
{
    private readonly Dictionary<(uint Job, XaiverJobOpenerProfile Profile), XaiverTimelineEditorPanel> editors = new();
    private string selectionNotice = "";
    private static readonly string[] Profiles = ["預設起手（沿用內建循環）", "主要自訂起手", "備用自訂起手"];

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
            var profile = XaiverJobOpenerProfiles.Get(config.PreferredJobOpenerProfileByJob, job);
            var selected = (int)profile;
            if (ImGui.Combo("起手方案", ref selected, Profiles, Profiles.Length) &&
                SaveSelection(job, (XaiverJobOpenerProfile)selected))
                profile = (XaiverJobOpenerProfile)selected;
            if (selectionNotice.Length > 0) ImGui.TextWrapped(selectionNotice);
            var label = UiZhTw.Label(entry.Code);
            if (profile == XaiverJobOpenerProfile.BuiltIn)
            {
                ImGui.TextUnformatted($"{label}｜預設起手");
                var enabled = true;
                ImGui.BeginDisabled();
                try { ImGui.Checkbox("啟用起手", ref enabled); }
                finally { ImGui.EndDisabled(); }
                ImGui.TextWrapped("沿用此職業原本的內建循環與現有操作模式；不會載入額外的自訂起手、啟動技能或覆蓋任何草稿。");
                return;
            }

            if (!editors.TryGetValue((job, profile), out var panel))
            {
                panel = new XaiverTimelineEditorPanel();
                var stored = (profile == XaiverJobOpenerProfile.Main ? config.OpenerDraftsByJob : config.AlternateOpenerDraftsByJob)?.GetValueOrDefault(job);
                panel.LoadJobOpener(job, label, stored);
                editors[(job, profile)] = panel;
            }
            ImGui.PushID((int)profile);
            try { panel.DrawJobOpener(job, label, config, profile); }
            finally { ImGui.PopID(); }
        }
        finally { ImGui.PopID(); }
    }

    private bool SaveSelection(uint job, XaiverJobOpenerProfile profile)
    {
        var old = config.PreferredJobOpenerProfileByJob;
        var next = old is null ? new Dictionary<uint, XaiverJobOpenerProfile>() : new(old);
        next[job] = profile;
        config.PreferredJobOpenerProfileByJob = next;
        try
        {
            config.Save();
            selectionNotice = "";
            return true;
        }
        catch (Exception ex)
        {
            config.PreferredJobOpenerProfileByJob = old ?? new();
            Plugin.Log.Warning(ex, "無法儲存起手方案選擇");
            selectionNotice = "無法儲存起手方案選擇，仍保留原方案。";
            return false;
        }
    }
}
