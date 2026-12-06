using System;
using System.Collections.Generic;
using System.Numerics;
using GameAction = Lumina.Excel.Sheets.Action;
using Dalamud.Bindings.ImGui;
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
            Reset();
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
        ImGui.TextUnformatted("副本模組預測");
        if (!providerInstalled || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning)
        {
            Reset();
            ImGui.TextWrapped("此處的副本倒數需要已載入的 BossModReborn。上方的敵方讀條不需要另外安裝。");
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
