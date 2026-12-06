using System;
using System.Collections.Generic;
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

    internal void Draw(bool providerInstalled)
    {
        ImGui.TextUnformatted("目前目標讀條");
        if (Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP && !Plugin.Transitioning &&
            Plugin.TargetManager.Target is IBattleNpc { IsCasting: true, CastActionId: > 0 } enemy &&
            XaiverPveTarget.IsAttackable(enemy) &&
            XaiverEncounterTiming.ReadTargetCast(enemy.CurrentCastTime, enemy.TotalCastTime) is { } cast)
        {
            ImGui.TextUnformatted($"{enemy.Name}　技能 ID：{enemy.CastActionId}");
            ImGui.TextUnformatted($"剩餘 {cast:F1} 秒　{(enemy.IsCastInterruptible ? "可打斷" : "未標示可打斷")}");
        }
        else ImGui.TextDisabled("目前沒有可顯示的目標讀條。");

        ImGui.Separator();
        ImGui.TextUnformatted("副本模組預測");
        if (!providerInstalled || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning)
        {
            Reset();
            ImGui.TextWrapped("此處的副本倒數需要已載入的 BossModReborn。上方的目前目標讀條不需要另外安裝。");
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
