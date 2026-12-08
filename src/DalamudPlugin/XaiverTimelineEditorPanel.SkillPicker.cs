using System;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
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
            if (slot == XaiverOpenerSkillSlot.Gcd)
            {
                if (DrawGcdSkillGrid(candidates, current, key) is { } chosen &&
                    XaiverJobOpenerDraft.ApplySkillSelection(row, slot, chosen.Id, chosen.Label)) Changed();
                return;
            }
            var hasMatches = false;
            foreach (var skill in candidates)
            {
                if (slot == XaiverOpenerSkillSlot.Weave && skill.UsesGcd ||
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

    private static XaiverSkillPanel.Skill? DrawGcdSkillGrid(XaiverSkillPanel.Skill[] candidates, uint current, string key)
    {
        const float tileSize = 36f;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var columns = Math.Clamp((int)MathF.Floor((ImGui.GetContentRegionAvail().X + gap) / (tileSize + gap)), 1, 10);
        var lastGroup = -1;
        var column = 0;
        ImGui.TextDisabled("點一下圖示選擇 GCD；將滑鼠移到圖示上可看技能名稱。");
        foreach (var skill in candidates)
        {
            if (!skill.UsesGcd || key.Length != 0 && !skill.SearchText.Contains(key, StringComparison.Ordinal)) continue;
            if (skill.Group != lastGroup)
            {
                lastGroup = skill.Group;
                column = 0;
                ImGui.TextDisabled(skill.Group switch
                {
                    0 => "公共冷卻・攻擊",
                    1 => "公共冷卻・治療／輔助",
                    _ => "職能技能",
                });
            }
            if (column > 0) ImGui.SameLine();
            column = (column + 1) % columns;
            var chosen = ImGui.Selectable($"##OpenerGcdIcon{skill.Id}", current == skill.Id,
                ImGuiSelectableFlags.None, new Vector2(tileSize));
            var hovered = ImGui.IsItemHovered();
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            var draw = ImGui.GetWindowDrawList();
            var inset = new Vector2(2f);
            if (skill.Icon != 0 && Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(skill.Icon), out var texture) &&
                texture.TryGetWrap(out var wrap, out _))
                draw.AddImage(wrap.Handle, min + inset, max - inset, Vector2.Zero, Vector2.One, 0xffffffffu);
            else
            {
                // The selectable stays functional even while a game texture is unavailable.
                var size = ImGui.CalcTextSize(skill.Label);
                draw.PushClipRect(min + inset, max - inset, true);
                draw.AddText(min + new Vector2(MathF.Max(2, (tileSize - size.X) / 2), (tileSize - size.Y) / 2),
                    ImGui.GetColorU32(ImGuiCol.Text), skill.Label);
                draw.PopClipRect();
            }
            draw.AddRect(min, max, current == skill.Id ? 0xffffc677u : hovered ? 0xffa8a8a8u : 0xff585858u);
            if (hovered) ImGui.SetTooltip($"{skill.Label}（技能 ID：{skill.Id}）");
            if (chosen) return skill;
        }
        if (lastGroup < 0) ImGui.TextDisabled("找不到符合的 GCD 技能。");
        return null;
    }
}
