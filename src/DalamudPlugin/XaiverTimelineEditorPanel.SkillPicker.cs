using System;
using System.Globalization;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverTimelineEditorPanel
{
    private string openerSkillSearch = "";

    private void DrawOpenerSkill(JsonObject row, uint job, XaiverOpenerSkillSlot slot, string label)
    {
        var entry = XaiverRoleLab.Find(job);
        if (entry.Row == 0) return;
        var candidates = XaiverSkillPanel.GetSkills(entry);
        var current = uint.TryParse(Text(row, "actionId"), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n : 0;
        var index = Array.FindIndex(candidates, s => s.Id == current);
        var previousLabel = Text(row, slot == XaiverOpenerSkillSlot.Gcd ? "gcd" : "name");
        var preview = index >= 0 ? candidates[index].Label :
            current > 0 ? $"{previousLabel}（#{current}，不在技能清單）" : "請選擇技能";
        if (!ImGui.BeginCombo(label, preview, ImGuiComboFlags.HeightLarge))
        {
            if (current == 0 && previousLabel.Length > 0 &&
                previousLabel is not ("新 GCD" or "新插技" or "倒數技能" or "新倒數") &&
                !previousLabel.StartsWith("未指定", StringComparison.Ordinal))
                ImGui.TextDisabled($"目前草稿顯示：{previousLabel}");
            return;
        }
        try
        {
            if (ImGui.IsWindowAppearing()) openerSkillSearch = "";
            ImGui.InputTextWithHint("##OpenerSkillSearch", "可依技能名稱或 ID 篩選", ref openerSkillSearch, 96);
            var key = UiZhTw.SearchKey(openerSkillSearch);
            if (current > 0 && ImGui.Selectable("清除已選技能") &&
                XaiverJobOpenerDraft.ApplySkillSelection(row, slot, 0, "")) Changed();
            var hasMatches = false;
            foreach (var skill in candidates)
            {
                if ((slot == XaiverOpenerSkillSlot.Gcd && !skill.UsesGcd) ||
                    (slot == XaiverOpenerSkillSlot.Weave && skill.UsesGcd) ||
                    (key.Length != 0 && !skill.SearchText.Contains(key, StringComparison.Ordinal))) continue;
                hasMatches = true;
                if (ImGui.Selectable($"{skill.Label}##OpenerSkill{skill.Id}", current == skill.Id) &&
                    XaiverJobOpenerDraft.ApplySkillSelection(row, slot, skill.Id, skill.Label)) Changed();
                if (ImGui.IsItemHovered()) ImGui.SetTooltip($"技能 ID：{skill.Id}");
            }
            if (!hasMatches) ImGui.TextDisabled("找不到符合的職業技能。");
        }
        finally { ImGui.EndCombo(); }
    }
}
