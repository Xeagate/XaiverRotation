using System;
using System.Collections.Generic;
using System.Numerics;
using LocalBomb = XaiverRotation.Engine.XaiverDmuBossModMonitor.LocalBomb;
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
internal sealed partial class XaiverBossModEncounterPanel
{
    private readonly XaiverBossModReadGate<string?> moduleType;
    private readonly XaiverBossModReadGate<int> nextDamageType;
    private readonly XaiverBossModReadGate<float> nextDamage, raidwideHint, tankbusterHint;
    private readonly XaiverBossModReadGate<int> specialMode;
    private readonly XaiverBossModReadGate<float> specialModeIn;
    private readonly XaiverDmuBossModMonitor dmu = new();
    private readonly XaiverBossModReadGate<bool> activeModule, movementHold, mechanicCancel, aiCancel;
    private readonly XaiverBossModReadGate<float> maxCastTime;
    private readonly XaiverBossModReadGate<int> forbiddenDirections;
    private readonly XaiverBossModReadGate<ulong> cleansePlayers;
    private (bool? Movement, bool? Mechanic, bool? Ai, float? CastLimit, int? Directions, ulong? Cleanse) hintState;
    private readonly XaiverBossModReadGate<string?> moduleName;
    private readonly (string Label, XaiverBossModReadGate<float> Endpoint)[] sources;
    private readonly (string Label, float Seconds)[] samples;
    private readonly List<(string Label, float Seconds)> visible = new();
    private const int VisibleCastLimit = 8;
    private const float NearbyCastRadius = 50;
    private readonly List<(IBattleNpc Enemy, uint Action, float Seconds, bool Interruptible, bool Selected)> casts = new();
    private readonly XaiverEncounterObservation observation;
    private bool? active;
    private string? name;
    private readonly IDalamudPluginInterface providerInterface;
    private string? sampleProvider;
    private uint territory;
    private long observedAt = -1;

    internal XaiverBossModEncounterPanel(IDalamudPluginInterface pi, XaiverEncounterObservation observation)
    {
        this.observation = observation;
        providerInterface = pi;
        nextDamageType = new XaiverBossModReadGate<int>(pi, "BossMod.Hints.NextDamageType", () => sampleProvider);
        nextDamage = new XaiverBossModReadGate<float>(pi, "BossMod.Hints.NextDamageIn", () => sampleProvider);
        raidwideHint = new XaiverBossModReadGate<float>(pi, "BossMod.Hints.NextRaidwideDamageIn", () => sampleProvider);
        tankbusterHint = new XaiverBossModReadGate<float>(pi, "BossMod.Hints.NextTankbusterDamageIn", () => sampleProvider);
        moduleType = new XaiverBossModReadGate<string?>(pi, "BossMod.ActiveModuleType", () => sampleProvider);
        specialMode = new XaiverBossModReadGate<int>(pi, "BossMod.Hints.SpecialModeType", () => sampleProvider);
        specialModeIn = new XaiverBossModReadGate<float>(pi, "BossMod.Hints.SpecialModeIn", () => sampleProvider);
        activeModule = new XaiverBossModReadGate<bool>(pi, "BossMod.HasActiveModule", () => sampleProvider);
        moduleName = new XaiverBossModReadGate<string?>(pi, "BossMod.ActiveModuleName", () => sampleProvider);
        movementHold = new XaiverBossModReadGate<bool>(pi, "BossMod.Movement.IsMoving", () => sampleProvider);
        mechanicCancel = new XaiverBossModReadGate<bool>(pi, "BossMod.Hints.ForceCancelCastMechanic", () => sampleProvider);
        aiCancel = new XaiverBossModReadGate<bool>(pi, "BossMod.Hints.ForceCancelCastMechanicAI", () => sampleProvider);
        maxCastTime = new XaiverBossModReadGate<float>(pi, "BossMod.Hints.MaxCastTime", () => sampleProvider);
        forbiddenDirections = new XaiverBossModReadGate<int>(pi, "BossMod.Hints.ForbiddenDirectionsCount", () => sampleProvider);
        cleansePlayers = new XaiverBossModReadGate<ulong>(pi, "BossMod.Hints.ShouldCleansePlayers", () => sampleProvider);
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

        XaiverBossModReadGate<float> Timer(string key) => new XaiverBossModReadGate<float>(pi, $"BossMod.Timeline.{key}", () => sampleProvider);
    }

    internal void Reset()
    {
        dmu.Reset();
        observedAt = -1;
        active = null;
        name = null;
        visible.Clear();
        hintState = default;
    }

    private void Sample(uint currentTerritory, long now)
    {
        var selected = XaiverBossModRoute.Resolve(providerInterface);
        if (sampleProvider != selected)
        {
            sampleProvider = selected;
            Reset();
        }
        if (territory != currentTerritory)
        {
            territory = currentTerritory;
            Reset();
        }
        if (observedAt >= 0 && now >= observedAt && now - observedAt < 250) return;
        observedAt = now;
        active = Call(activeModule);
        name = active == true ? ReadName(moduleName) : null;
        for (var i = 0; i < sources.Length; i++)
            samples[i] = (sources[i].Label, active == true ? Call(sources[i].Endpoint) ?? float.NaN : float.NaN);
        hintState = default;
        if (active != true || sampleProvider is null) { active = null; return; }
        var state = (Call(movementHold), Call(mechanicCancel), Call(aiCancel),
            XaiverBmrControlPolicy.CastLimit(Call(maxCastTime)),
            XaiverBmrControlPolicy.HintCount(Call(forbiddenDirections)), Call(cleansePlayers));
        // If the provider disappears or changes module during sampling, discard the summary.
        if (Call(activeModule) == true &&
            string.Equals(name, ReadName(moduleName), StringComparison.Ordinal))
            hintState = state;

        var before = Call(nextDamageType);
        var seconds = Call(nextDamage);
        var after = Call(nextDamageType);
        Merge(0, XaiverEncounterTiming.Damage.Raidwide, raidwideHint);
        Merge(1, XaiverEncounterTiming.Damage.Tankbuster, tankbusterHint);
        if (XaiverBossModRoute.Resolve(providerInterface) != sampleProvider)
        {
            Reset();
            Array.Fill(samples, ("", float.NaN));
        }

        void Merge(int index, XaiverEncounterTiming.Damage kind, XaiverBossModReadGate<float> hint)
        {
            var forecast = XaiverEncounterTiming.Nearest(kind, samples[index].Seconds, Call(hint),
                before, seconds, after);
            if (forecast is not { } match)
            {
                samples[index] = (sources[index].Label, float.NaN);
                return;
            }
            var source = match.Source switch
            {
                XaiverEncounterTiming.Origin.Timeline => "時間軸",
                XaiverEncounterTiming.Origin.TypedHint => "分類提示",
                _ => "最近傷害",
            };
            samples[index] = ($"{sources[index].Label}（{source}）", match.Seconds);
        }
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
        var local = DrawLocalBomb();
        DrawNativeCasts();
        if (Plugin.SavedJobOptionConfiguration is { } config)
        {
            var gaze = config.StandaloneGazePreview;
            if (ImGui.Checkbox("獨立凝視轉身（試驗：闇之世界首領）", ref gaze))
            {
                config.StandaloneGazePreview = gaze;
                config.Save();
            }
            ImGui.TextDisabled(!XaiverBossModRoute.AbsentConfirmed(providerInterface) ? "BMR 已載入或來源未確認，獨立轉身不接管。" : "只在自動模式、指定首領的凝視讀條時生效。");
        }

        ImGui.Separator();
        DrawEmbeddedHazards();
        ImGui.Separator();
        ImGui.TextUnformatted("副本模組預測");
        if (!providerInstalled || !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning)
        {
            Reset();
            ImGui.TextWrapped("此處的副本倒數需要已載入的 BossModReborn。上方的敵方讀條與內建機制提示不需要另外安裝。");
            return;
        }

        var now = Environment.TickCount64;
        Sample(Plugin.ClientState.TerritoryType, now);
        if (active != true)
        {
            dmu.Reset();
            ImGui.TextDisabled(active == false ? "目前沒有運作中的副本模組。" : "BossModReborn 未提供副本模組資料。");
            return;
        }

        ImGui.TextWrapped(string.IsNullOrWhiteSpace(name) ? "副本模組運作中" : $"目前模組：{name}");
        DrawHintSummary();
        DrawDmuComparison(now, local);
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

    private void DrawHintSummary()
    {
        ImGui.TextUnformatted("BMR 即時機制提示（唯讀）");
        static string State(bool? value) => value switch
        {
            true => "是", false => "否", _ => "未知／未支援"
        };
        ImGui.TextWrapped($"移動／暫緩讀條：{State(hintState.Movement)}");
        ImGui.TextWrapped($"機制要求中斷讀條：{State(hintState.Mechanic)}；AI 要求中斷：{State(hintState.Ai)}");
        ImGui.TextWrapped($"讀條上限：{(hintState.CastLimit is { } limit ? $"{limit:F1} 秒" : "無有效上限／未知")}");
        ImGui.TextWrapped($"面向限制：{(hintState.Directions is { } directions ? directions.ToString() : "未知／未支援")}");
        ImGui.TextWrapped($"隊伍驅散提示：{State(hintState.Cleanse is { } mask ? mask != 0 : null)}");
        ImGui.TextDisabled("提示不代表本人必須受傷，不會新增自動停手、斷條、位移或驅散行為。");
    }

    private static LocalBomb DrawLocalBomb()
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.Transitioning || Plugin.ViewingCutscene) return default;
        uint zone = Plugin.ClientState.TerritoryType;
        if (zone is not (XaiverDmuBossModMonitor.Territory or LocalBomb.O4S)) return default;
        var player = Plugin.ObjectTable.LocalPlayer;
        var local = new LocalBomb(zone, player?.EntityId ?? 0);
        if (player is { CurrentHp: > 0 })
        {
            foreach (var status in player.StatusList)
                local = local.Add(status.StatusId, status.SourceId, status.RemainingTime);
        }
        else local = new LocalBomb(zone, 0);
        ImGui.TextWrapped(local.Describe()!);
        if (zone == LocalBomb.O4S) ImGui.TextDisabled("僅顯示本人狀態，不套用絕妖星動靜提示。");
        else if (local.ValidTimer && local.Remaining > 7) ImGui.TextDisabled("倒數 7 秒內才比對 BMR 提示。");
        ImGui.Separator();
        return local;
    }

    private void DrawDmuComparison(long now, LocalBomb local)
    {
        var zone = Plugin.ClientState.TerritoryType;
        var duty = Plugin.DutyState.ContentFinderCondition.RowId;
        if (!local.InWindow || local.Zone != zone)
        {
            dmu.Reset();
            return;
        }
        if (zone != XaiverDmuBossModMonitor.Territory || duty != XaiverDmuBossModMonitor.Duty ||
            Plugin.ViewingCutscene || !Plugin.Condition[ConditionFlag.InCombat] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player || player.EntityId != local.Player ||
            Plugin.PartyList.Length != 8 || Plugin.PartyList.IsAlliance)
        {
            dmu.Reset();
            ImGui.TextDisabled("BMR 對照：等待副本、戰鬥與八人小隊資料。");
            return;
        }
        var module = ReadName(moduleType);
        if (module != XaiverDmuBossModMonitor.Module)
        {
            dmu.Reset();
            ImGui.TextDisabled(string.IsNullOrWhiteSpace(module) ? "BMR 對照：無模組類別資料。" : "BMR 對照：目前不是絕妖星模組。");
            return;
        }

        var matches = 0;
        var slot = -1;
        uint actor = 0;
        for (var i = 0; i < 8; ++i)
        {
            if (Plugin.PartyList[i] is not { } member || member.EntityId != player.EntityId) continue;
            slot = i;
            actor = member.EntityId;
            ++matches;
        }
        var kefkaCount = 0;
        var neoCount = 0;
        uint kefka = 0, neo = 0;
        foreach (var entry in Plugin.ObjectTable)
        {
            if (entry is not IBattleNpc npc) continue;
            if (npc.BaseId == XaiverDmuBossModMonitor.Kefka)
            {
                ++kefkaCount;
                kefka = npc.EntityId;
            }
            else if (npc.BaseId == XaiverDmuBossModMonitor.Neo)
            {
                ++neoCount;
                neo = npc.EntityId;
            }
        }

        var mode = Call(specialMode);
        var countdown = Call(specialModeIn);
        var after = Call(specialMode);
        if (XaiverBossModRoute.Resolve(providerInterface) != sampleProvider) { dmu.Reset(); return; }
        var witness = new XaiverDmuBossModMonitor.Witness(player.EntityId, slot, actor, kefka, neo, local.Source, mode ?? 0);
        var line = dmu.Observe(new(now, zone, duty, module, witness, matches, kefkaCount, neoCount,
            local.Count, local.Remaining, countdown, after));
        if (line is not null) ImGui.TextWrapped(line);
        else if (matches != 1 || kefkaCount != 1 || neoCount != 1)
            ImGui.TextDisabled("BMR 對照：本人或機制角色未能唯一辨識。");
        else if (mode is null || countdown is null || after is null)
            ImGui.TextDisabled("BMR 對照：無法讀取模式或倒數。");
        else ImGui.TextDisabled("BMR 對照：等待來源與動靜倒數一致。");
    }

    private unsafe void DrawEmbeddedHazards()
    {
        ImGui.TextUnformatted("Xaiver 內建機制提示");
        if (DrawRaidMechanics(Environment.TickCount64)) return;
        var duty = Plugin.DutyState.ContentFinderCondition.RowId;
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || !XaiverEmbeddedEncounterHazards.IsSupported(duty))
        {
            ImGui.TextDisabled("此處僅支援伊弗利特、泰坦與迦樓羅普通討伐戰的部分範圍技。");
            return;
        }
        if (!Plugin.Condition[ConditionFlag.InCombat] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player)
        {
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
        if (observation.Read(Plugin.ClientState.TerritoryType, duty, playerId, Environment.TickCount64) is not { } status)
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

    private static T? Call<T>(XaiverBossModReadGate<T> ipc) where T : struct
    {
        if (!ipc.HasFunction) return null;
        try { return ipc.InvokeFunc(); }
        catch { return null; }
    }

    private static string? ReadName(XaiverBossModReadGate<string?> ipc)
    {
        if (!ipc.HasFunction) return null;
        try { return ipc.InvokeFunc(); }
        catch { return null; }
    }
}
