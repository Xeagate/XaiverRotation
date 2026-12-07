using System;
using System.Collections.Generic;
using System.Numerics;
using GameAction = Lumina.Excel.Sheets.Action;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using NativeActionType = FFXIVClientStructs.FFXIV.Client.Game.ActionType;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Reads published BossModReborn encounter telemetry. Never modifies navigation or combat.</summary>
internal sealed class XaiverBossModEncounterPanel
{
    private readonly ICallGateSubscriber<bool> activeModule;
    private readonly ICallGateSubscriber<string?> moduleName;
    private readonly (string Label, ICallGateSubscriber<float> Endpoint)[] sources;
    private readonly (string Label, float Seconds)[] samples;
    private readonly List<(string Label, float Seconds)> visible = new();
    private const int VisibleCastLimit = 8;
    private const float NearbyCastRadius = 50;
    private readonly List<(IBattleNpc Enemy, uint Action, float Seconds, bool Interruptible, bool Selected)> casts = new();
    private readonly XaiverEncounterModule embeddedModule = new();
    private bool? active;
    private string? name;
    private uint territory;
    private long observedAt = -1;

    internal XaiverBossModEncounterPanel(IDalamudPluginInterface pi)
    {
        activeModule = pi.GetIpcSubscriber<bool>("BossMod.HasActiveModule");
        moduleName = pi.GetIpcSubscriber<string?>("BossMod.ActiveModuleName");
        sources =
        [
            ("全隊傷害", Timer("NextRaidwideIn")),
            ("坦克重擊", Timer("NextTankbusterIn")),
            ("擊退", Timer("NextKnockbackIn")),
            ("不可攻擊階段開始", Timer("NextDowntimeIn")),
            ("不可攻擊階段結束", Timer("NextDowntimeEndIn")),
            ("易傷階段開始", Timer("NextVulnerableIn")),
            ("易傷階段結束", Timer("NextVulnerableEndIn")),
        ];
        samples = new (string, float)[sources.Length];

        ICallGateSubscriber<float> Timer(string key) => pi.GetIpcSubscriber<float>($"BossMod.Timeline.{key}");
    }

    internal void Reset()
    {
        embeddedModule.Reset();
        ResetProvider();
    }

    private void ResetProvider()
    {
        observedAt = -1;
        active = null;
        name = null;
        visible.Clear();
    }

    private void Sample(uint currentTerritory, long now)
    {
        if (territory != currentTerritory)
        {
            territory = currentTerritory;
            ResetProvider();
        }
        if (observedAt >= 0 && now - observedAt < 250) return;
        observedAt = now;
        active = Call(activeModule);
        name = active == true ? ReadName(moduleName) : null;
        for (var i = 0; i < sources.Length; i++)
            samples[i] = (sources[i].Label, active == true ? Call(sources[i].Endpoint) ?? float.NaN : float.NaN);
    }

    private void DrawNativeCasts()
    {
        ImGui.TextUnformatted("敵方讀條");
        casts.Clear();
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ObjectTable.LocalPlayer is not { } player)
        {
            ImGui.TextDisabled("目前沒有可顯示的敵方讀條。");
            return;
        }

        var selected = Plugin.TargetManager.Target?.GameObjectId;
        var position = player.Position;
        foreach (var entry in Plugin.ObjectTable)
        {
            if (entry is not IBattleNpc { IsCasting: true, CastActionId: > 0 } enemy ||
                !XaiverPveTarget.IsAttackable(enemy) ||
                XaiverEncounterTiming.ReadTargetCast(enemy.CurrentCastTime, enemy.TotalCastTime) is not { } seconds ||
                seconds <= 0) continue;
            var isSelected = enemy.GameObjectId == selected;
            if (!isSelected)
            {
                var distance = Vector3.DistanceSquared(position, enemy.Position);
                if (!float.IsFinite(distance) || distance > NearbyCastRadius * NearbyCastRadius) continue;
            }
            casts.Add((enemy, enemy.CastActionId, seconds, enemy.IsCastInterruptible, isSelected));
        }

        casts.Sort(static (left, right) =>
        {
            var selectedFirst = right.Selected.CompareTo(left.Selected);
            if (selectedFirst != 0) return selectedFirst;
            var sooner = left.Seconds.CompareTo(right.Seconds);
            return sooner != 0 ? sooner : left.Enemy.GameObjectId.CompareTo(right.Enemy.GameObjectId);
        });
        if (casts.Count == 0)
        {
            ImGui.TextDisabled("目前沒有可顯示的敵方讀條。");
            return;
        }
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        for (var i = 0; i < Math.Min(casts.Count, VisibleCastLimit); i++)
        {
            var (enemy, actionId, seconds, interruptible, isSelected) = casts[i];
            var actionName = sheet.TryGetRow(actionId, out var action) ? XaiverLocalActionRows.DisplayName(action) : "";
            if (string.IsNullOrWhiteSpace(actionName)) actionName = $"技能 ID：{actionId}";
            var mark = isSelected ? "目前目標： " : "";
            ImGui.TextWrapped($"{mark}{enemy.Name}　{actionName}　{seconds:F1} 秒" +
                (interruptible ? "　可打斷" : ""));
        }
        if (casts.Count > VisibleCastLimit)
            ImGui.TextDisabled($"另有 {casts.Count - VisibleCastLimit} 個讀條未列出。");
    }

    internal void Draw(bool providerInstalled)
    {
        DrawNativeCasts();

        ImGui.Separator();
        DrawEmbeddedHazards();
        ImGui.Separator();
        ImGui.TextUnformatted("副本模組預測");
        if (!providerInstalled || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning)
        {
            ResetProvider();
            ImGui.TextWrapped("此處的副本倒數需要已載入的 BossModReborn。上方的敵方讀條與內建機制提示不需要另外安裝。");
            return;
        }

        var now = Environment.TickCount64;
        Sample(Plugin.ClientState.TerritoryType, now);
        if (active != true)
        {
            ImGui.TextDisabled(active == false ? "目前沒有運作中的副本模組。" : "BossModReborn 未提供副本模組資料。");
            return;
        }

        ImGui.TextWrapped(string.IsNullOrWhiteSpace(name) ? "副本模組運作中" : $"目前模組：{name}");
        visible.Clear();
        foreach (var (label, seconds) in samples)
            if (XaiverEncounterTiming.ReadCountdown(seconds, observedAt, now) is { } remaining)
                visible.Add((label, remaining));
        visible.Sort(static (left, right) => left.Seconds.CompareTo(right.Seconds));
        if (visible.Count == 0) ImGui.TextDisabled("模組目前沒有可顯示的倒數。");
        foreach (var (label, seconds) in visible)
            ImGui.TextUnformatted($"{label}　{seconds:F1} 秒");
        ImGui.TextWrapped("預測只供參考，不會指揮移動、施放技能或更改已載入的 Xaiver時間軸。");
    }

    private unsafe void DrawEmbeddedHazards()
    {
        ImGui.TextUnformatted("Xaiver 內建機制提示");
        var duty = Plugin.DutyState.ContentFinderCondition.RowId;
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || !XaiverEmbeddedEncounterHazards.IsSupported(duty))
        {
            embeddedModule.Reset();
            ImGui.TextDisabled("此處僅支援伊弗利特、泰坦與迦樓羅普通討伐戰的部分範圍技。");
            return;
        }
        if (!Plugin.Condition[ConditionFlag.InCombat] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player)
        {
            embeddedModule.Reset();
            ImGui.TextDisabled("等待進入戰鬥。");
            return;
        }

        DrawEmbeddedObjective(duty, player.GameObjectId);
        var playerPosition = player.Position;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        var shown = 0;
        foreach (var entry in Plugin.ObjectTable)
        {
            // Native helpers can be untargetable. Match the exact duty, caster and effect row instead.
            if (entry is not IBattleNpc { IsCasting: true, CastActionId: > 0 } enemy || enemy.Address == nint.Zero ||
                XaiverEmbeddedEncounterHazards.Find(duty, enemy.BaseId, enemy.CastActionId) is not { } rule ||
                XaiverEncounterTiming.ReadTargetCast(enemy.CurrentCastTime, enemy.TotalCastTime) is not > 0)
                continue;

            var actionId = enemy.CastActionId;
            var caster = (NativeCharacter*)enemy.Address;
            var cast = caster->GetCastInfo();
            if (cast == null || !cast->IsCasting || cast->ActionId != actionId ||
                (NativeActionType)cast->ActionType != NativeActionType.Action) continue;
            Vector3 origin = rule.GroundTarget ? cast->TargetLocation : enemy.Position;
            if (rule.Contains(playerPosition, origin, caster->CastRotation) is not { } inArea) continue;

            var skill = sheet.TryGetRow(actionId, out var row) ? XaiverLocalActionRows.DisplayName(row) : "";
            if (string.IsNullOrWhiteSpace(skill)) skill = $"技能 ID：{actionId}";
            ImGui.TextUnformatted(inArea ? $"{skill}：目前站位在範圍內" : $"{skill}：目前站位不在此技能範圍內");
            if (++shown >= VisibleCastLimit) break;
        }

        if (shown == 0) ImGui.TextDisabled("目前沒有可判定的已支援讀條。");
        ImGui.TextWrapped("依目前讀條提示，不代表場地安全；不會移動或施放技能。");
    }

    private void DrawEmbeddedObjective(uint duty, ulong playerId)
    {
        if (XaiverEncounterModule.FindSubject(duty) is not { } module)
        {
            embeddedModule.Reset();
            return;
        }

        ulong boss = 0;
        var objective = false;
        foreach (var entry in Plugin.ObjectTable)
        {
            if (entry is not IBattleNpc { CurrentHp: > 0 } enemy) continue;
            if (enemy.BaseId == module.BossBaseId)
            {
                if (boss != 0 && boss != enemy.GameObjectId)
                {
                    embeddedModule.Reset();
                    return;
                }
                boss = enemy.GameObjectId;
            }
            else if (enemy.BaseId == module.ObjectiveBaseId && enemy.IsTargetable)
                objective = true;
        }

        var scope = new XaiverEncounterScope(Plugin.ClientState.TerritoryType, duty, playerId, boss);
        if (embeddedModule.Observe(scope, Environment.TickCount64, inCombat: true, objective) is not { } status)
            return;
        var label = duty == 56 ? "伊弗利特：火獄之楔" : "泰坦：泰坦之心";
        switch (status.Stage)
        {
            case XaiverObjectiveStage.Active when status.RemainingSeconds is > 0:
                ImGui.TextUnformatted($"{label}　估計剩餘 {status.RemainingSeconds:F1} 秒");
                break;
            case XaiverObjectiveStage.Active when status.RemainingSeconds == 0:
                ImGui.TextUnformatted($"{label}　估計倒數已到");
                break;
            case XaiverObjectiveStage.Active:
                ImGui.TextUnformatted($"{label}　已出現，未觀察到起點");
                break;
            case XaiverObjectiveStage.Resolved:
                ImGui.TextDisabled($"{label}　已不再可選取");
                break;
            default:
                ImGui.TextDisabled($"{label}　等待出現");
                break;
        }
    }

    private static T? Call<T>(ICallGateSubscriber<T> ipc) where T : struct
    {
        if (!ipc.HasFunction) return null;
        try { return ipc.InvokeFunc(); }
        catch { return null; }
    }

    private static string? ReadName(ICallGateSubscriber<string?> ipc)
    {
        if (!ipc.HasFunction) return null;
        try { return ipc.InvokeFunc(); }
        catch { return null; }
    }
}
