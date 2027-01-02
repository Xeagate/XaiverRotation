using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Lumina.Excel.Sheets;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

internal sealed class XaiverSkillPanel
{
    private static readonly uint[] DanceSteps = [15999, 16000, 16001, 16002];
    private static readonly uint[] StandardFinish = [16003, 16192];
    private static readonly uint[] TechnicalFinish = [16004, 16196];
    private const uint AlternateTechnicalFinish = 33218;

    private static readonly string[] GroupNames =
        ["公共冷卻・攻擊", "公共冷卻・治療／輔助", "能力・攻擊", "能力・治療／輔助", "職能技能"];
    private static readonly Dictionary<uint, Skill[]> catalog = new();
    private uint jobOverride, selection, displayedJob, previousIconPress;
    private int lastQuickToggleFrame = -1;
    private string search = "";
    private int groupFilter;
    private bool confirmReset;
    private static readonly string[] FilterNames = ["全部技能", .. GroupNames];
    internal readonly record struct Skill(uint Id, uint Icon, string Label, int Group, string SearchText, bool UsesGcd);

    internal static bool DanceSequenceEnabled(bool technical) =>
        DanceSteps.All(id => Plugin.AllowsSkill(id)) &&
        (technical ? TechnicalFinish : StandardFinish).All(id => Plugin.AllowsSkill(id));

    internal void Draw(Configuration config, uint forcedJob = 0, bool quickToggle = false)
    {
        var live = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        var active = XaiverRoleLab.Find(live);
        var job = forcedJob != 0 ? forcedJob : jobOverride == 0 ? (active.Row == 0 ? 31u : active.Row) : jobOverride;
        var entry = XaiverRoleLab.Find(job);
        var burstLevel=job==live?(uint)(Plugin.ObjectTable.LocalPlayer?.Level??100):100u;
        bool Effective(uint id)=>XaiverSkillSwitches.Allows(config.DisabledSkillsByJob,job,id)&&
            config.SavedSixtyMemberEnabled(job,burstLevel,id);
        ImGui.TextWrapped("技能開關依職業保存，只限制 Xaiver 自動施放，不影響手動操作。");
        if (forcedJob == 0 && ImGui.BeginCombo("編輯職業", $"{UiZhTw.Label(entry.Code)}（{entry.Code}）"))
        {
            if (ImGui.Selectable("跟隨目前職業", jobOverride == 0)) jobOverride = 0;
            foreach (var candidate in XaiverRoleLab.Jobs)
                if (ImGui.Selectable($"{UiZhTw.Label(candidate.Code)}（{candidate.Code}）", jobOverride == candidate.Row))
                    jobOverride = candidate.Row;
            ImGui.EndCombo();
        }
        var frame = ImGui.GetFrameCount();
        if (!quickToggle || displayedJob != job || lastQuickToggleFrame < frame - 1 ||
            (ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)))
            previousIconPress = 0;
        lastQuickToggleFrame = quickToggle ? frame : -1;
        if (quickToggle) ImGui.TextDisabled("雙擊左側圖示可切換啟用或停用；單擊查看設定。");
        if (displayedJob != job)
        {
            selection = 0;
            confirmReset = false;
            displayedJob = job;
        }
        ImGui.InputTextWithHint("##SkillSearch", "搜尋技能名或編號", ref search, 80);
        ImGui.SetNextItemWidth(-1);
        ImGui.Combo("##SkillGroup", ref groupFilter, FilterNames, FilterNames.Length);
        var hasOverrides = config.DisabledSkillsByJob is not null &&
            config.DisabledSkillsByJob.TryGetValue(job, out var disabled) && disabled is { Count: > 0 } ||
            config.Standalone60ByJob?.TryGetValue(job,out var standalone)==true&&standalone is { Count:>0 };
        if (hasOverrides)
        {
            if (!confirmReset && ImGui.SmallButton("還原此職業的技能開關")) confirmReset = true;
            if (confirmReset)
            {
                ImGui.TextWrapped($"只會清除此職業的停用清單：{UiZhTw.Label(entry.Code)}。");
                if (ImGui.SmallButton("確認還原"))
                {
                    var cleared=XaiverJobOptions.ClearDisabledSkills(config.DisabledSkillsByJob, job);
                    cleared|=XaiverSixtySecondBurst.ClearStandalone(config.Standalone60ByJob,job);
                    if (cleared)
                    {
                        RefreshSkillHints(job, live);
                        config.Save();
                    }
                    confirmReset = false;
                }
                ImGui.SameLine();
                if (ImGui.SmallButton("取消")) confirmReset = false;
            }
        }
        else confirmReset = false;
        var all = GetSkills(entry);
        var query = UiZhTw.SearchKey(search);
        var filtered = all.Where(s => (groupFilter == 0 || s.Group == groupFilter - 1) &&
            s.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();

        if (!ImGui.BeginTable("XaiverSkills", 2, ImGuiTableFlags.Resizable | ImGuiTableFlags.SizingStretchProp)) return;
        try
        {
            ImGui.TableSetupColumn("技能分類", ImGuiTableColumnFlags.WidthStretch, 1.2f);
            ImGui.TableSetupColumn("技能設定", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableNextColumn();
            if (filtered.Length == 0) ImGui.TextDisabled("找不到相符技能。");
            Action<uint, bool>? setEnabled = quickToggle ? (id, state) => SetSkill(config, job, live, burstLevel, id, state) : null;
            foreach (var group in filtered.GroupBy(s => s.Group))
            {
                if (!ImGui.CollapsingHeader(GroupNames[group.Key], ImGuiTreeNodeFlags.DefaultOpen)) continue;
                var columns = Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / (37 + ImGui.GetStyle().ItemSpacing.X)));
                var i = 0;
                foreach (var skill in group)
                {
                    if (i++ % columns != 0) ImGui.SameLine();
                    DrawIcon(skill, Effective(skill.Id), setEnabled);
                }
            }
            ImGui.TableNextColumn();
            var selected = all.FirstOrDefault(s => s.Id == selection);
            if (selected.Id == 0)
            {
                ImGui.TextWrapped("選擇左側技能圖示以查看設定。綠色代表允許，紅色代表停用。");
            }
            else
            {
                ImGui.TextWrapped(selected.Label);
                ImGui.TextDisabled($"{GroupNames[selected.Group]}・#{selected.Id}");
                var enabled = Effective(selected.Id);
                if (ImGui.Checkbox("允許自動施放", ref enabled))
                    SetSkill(config, job, live, burstLevel, selected.Id, enabled);
                if(XaiverSixtySecondBurst.Contains(job,burstLevel,selected.Id)&&!config.SavedSixtyEnabled(job))
                    ImGui.TextWrapped("60爆發總開關已關閉。此處獨立啟用只允許所選技能家族，不會開啟總開關。");
                ImGui.TextWrapped("允許不代表已納入循環。變更後，下次判定會套用設定，不會停止或啟動循環。");
            }
        }
        finally { ImGui.EndTable(); }
    }

    private static void SetSkill(Configuration config, uint job, uint live, uint level,uint row, bool enabled)
    {
        config.DisabledSkillsByJob ??= new();
        var linked=XaiverSixtySecondBurst.Contains(job,level,row);
        var family=linked?XaiverSixtySecondBurst.Family(job,row):new[]{row};
        var changed=false;
        foreach(var member in family)changed|=XaiverSkillSwitches.Set(config.DisabledSkillsByJob,job,member,enabled);
        if(linked)
        {
            config.SetSixtyStandalone(job,family,enabled);
            // A newly selected standalone may change consent even when the old
            // raw preference was already true.
            changed=true;
        }
        if (!changed) return;
        RefreshSkillHints(job, live);
        config.Save();
    }

    private static void RefreshSkillHints(uint job, uint live)
    {
        // The running solver reads the saved per-job gate at each evaluation and submission.
        // Clear the old suggestion, not the executor, selected mode, or an armed timeline.
        if (job == live) Plugin.ClearActionHints();
    }

    private void DrawIcon(Skill skill, bool enabled, Action<uint, bool>? setEnabled)
    {
        ImGui.PushID((int)skill.Id);
        var hasIcon = skill.Icon != 0 &&
            Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(skill.Icon), out var image) &&
            image.TryGetWrap(out _, out _);
        if (ImGui.Button(hasIcon ? "##Select" : "?##Select", new Vector2(37))) selection = skill.Id;
        var hover = ImGui.IsItemHovered();
        if (setEnabled is not null && ImGui.IsItemClicked(ImGuiMouseButton.Left))
        {
            var doubleClick = ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left);
            if (doubleClick && previousIconPress == skill.Id)
            {
                selection = skill.Id;
                enabled = !enabled;
                setEnabled(skill.Id, enabled);
            }
            previousIconPress = doubleClick ? 0u : skill.Id;
        }
        var box = ImGui.GetItemRectMin();
        var draw = ImGui.GetWindowDrawList();
        if (hasIcon && Plugin.Textures.TryGetFromGameIcon(new GameIconLookup(skill.Icon), out var texture) &&
            texture.TryGetWrap(out var wrap, out _))
        {
            var imageStart = box + new Vector2(2);
            draw.AddImage(wrap.Handle, imageStart, imageStart + new Vector2(33),
                Vector2.Zero, Vector2.One, 0xffffffffu);
        }
        var ok = enabled ? 0xff61ec79u : 0xff6060ffu;
        draw.AddRect(box, box + new Vector2(36), selection == skill.Id ? 0xffffc677u : 0xff585858u);
        draw.AddRectFilled(box + new Vector2(26, 25), box + new Vector2(35, 35), 0xff111111);
        draw.AddRectFilled(box + new Vector2(28, 27), box + new Vector2(33, 33), ok);
        if (hover)
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted($"{skill.Label}（#{skill.Id}）・{(enabled ? "允許" : "停用")}");
            if (setEnabled is not null) ImGui.TextDisabled(enabled ? "雙擊圖示停用" : "雙擊圖示啟用");
            ImGui.EndTooltip();
        }
        ImGui.PopID();
    }

    private static bool IsRotationTransformation(uint job, GameAction row)
    {
        if (row.ClassJob.RowId != 0 || XaiverLocalActionRows.Key(row) is not { } key)
            return false;
        var id = row.RowId;
        var category = row.ClassJobCategory.RowId;
        return XaiverTankActionRows.IsKnownTransformation(job, id, category, key) ||
               XaiverCasterActionBindings.MatchesMorph(job, id, category, key) ||
               HealerAutoRotation.IsKnownTransformation(job, id, category, key) is not null ||
               XaiverMeleeActionRows.NativeException(job, id, category, key, row.IsPvP) is not null ||
               (job == 30 && XaiverNinjaTenChiJin.VerifyVariant(id, key, category, row.IsPvP));
    }

    internal static Skill[] GetSkills(XaiverJobEntry job)
    {
        if (catalog.TryGetValue(job.Row, out var skills)) return skills;
        uint baseClass = job.Row switch
        {
            19=>1, 20=>2, 21=>3, 22=>4, 23=>5, 24=>6, 25=>7, 27 or 28=>26, 30=>29, _=>job.Row
        };
        // ClassJobCategory exposes one boolean per job abbreviation for shared role skills.
        var roleField = typeof(ClassJobCategory).GetProperty(job.Code);
        skills = Plugin.DataManager.GetExcelSheet<GameAction>()
            .Where(a => !a.IsPvP && a.RowId != 0 && a.Icon != 0 && !a.Name.IsEmpty &&
                ((a.IsPlayerAction && (a.ClassJob.RowId == job.Row || a.ClassJob.RowId == baseClass)) ||
                (a.IsRoleAction && a.ClassJobCategory.IsValid && roleField?.GetValue(a.ClassJobCategory.Value) is true) ||
                (XaiverMpRecovery.SupportsLucid(job.Row) && a.RowId == XaiverMpRecovery.LucidRow &&
                    XaiverLocalActionRows.Key(a) == XaiverMpRecovery.LucidName) ||
                IsRotationTransformation(job.Row, a) ||
                (job.Row == 31 && a.RowId is 2876 or 7414 or 36981 or 36982) ||
                (job.Row == 23 && a.RowId is 36976 or 36977) ||
                (job.Row == 39 && a.RowId == 24388 && a.ClassJobCategory.RowId == 180) ||
                (job.Row == 38 && (a.RowId is 25790 or 25792 or 36983 or 36984 or 36985 || DanceSteps.Contains(a.RowId) || StandardFinish.Contains(a.RowId) || TechnicalFinish.Contains(a.RowId) || a.RowId == AlternateTechnicalFinish))))
            .Select(a =>
            {
                var name = a.Name.ToString();
                var gcd = a.CooldownGroup == 58 || a.AdditionalCooldownGroup == 58;
                var friendly = !a.CanTargetHostile && (a.CanTargetAlly || a.CanTargetParty || a.CanTargetSelf);
                var label = XaiverLocalActionRows.DisplayName(a);
                var canonicalName = XaiverLocalActionRows.Key(a);
                var searchText = UiZhTw.SearchKey(string.Join('\n', label, name, canonicalName,
                    a.RowId.ToString(CultureInfo.InvariantCulture)));
                return new Skill(a.RowId, a.Icon, label, a.IsRoleAction ? 4 : (gcd ? 0 : 2) + (friendly ? 1 : 0), searchText, gcd);
            }).OrderBy(a => a.Group).ThenBy(a => a.Id).ToArray();
        catalog[job.Row] = skills;
        return skills;
    }
}
