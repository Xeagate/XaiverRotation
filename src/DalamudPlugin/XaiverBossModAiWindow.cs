using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Localized front end to public BossModReborn controls; no patches to the upstream windows.</summary>
internal sealed class XaiverBossModAiWindow(XaiverBossModPositionBridge bossMod, XaiverAppearance appearance, Configuration configuration, XaiverEncounterObservation observation)
    : Window("BossMod Reborn｜繁中控制窗###XaiverBossModAi")
{
    private static readonly string[] Fields =
    [
        "MovementMode", "FollowSlot", "DesiredPositional", "ForbidMovement",
        "FollowTarget", "ForbidAIMovementMounted", "ForbidActions", "ManualTarget", "DisableObstacleMaps",
        "MaxDistanceToTarget", "MinDistance", "MaxDistanceToSlot", "PreferredDistance", "MoveDelay",
    ];
    private static readonly string[] FollowValues = ["0", "1", "2", "3", "4", "5", "6", "7"];
    private static readonly string[] FollowLabels = ["自己", "隊伍第 2 位", "隊伍第 3 位", "隊伍第 4 位",
        "隊伍第 5 位", "隊伍第 6 位", "隊伍第 7 位", "隊伍第 8 位"];
    private static readonly string[] MovementValues = ["PositionalOnly", "Full"];
    private static readonly string[] MovementLabels = ["只走身位", "完整移動"];
    private static readonly string[] PositionValues = ["Any", "Flank", "Rear", "Front"];
    private static readonly string[] PositionLabels = ["不限", "側面", "背面", "正面"];
    private static readonly (string Field, string Label)[] DisplayOptions =
    [
        ("EnableRadar", "啟用副本雷達"),
        ("ShowDemo", "顯示測試雷達與提示"),
        ("ShowMechanicTimers", "顯示機制順序與倒數"),
        ("ShowGlobalHints", "顯示全隊機制提示"),
        ("ShowPlayerHints", "顯示個人提示與警告"),
        ("HintsInSeparateWindow", "提示另開視窗"),
        ("ShowWaymarks", "顯示場地標記"),
    ];
    private readonly Dictionary<string, bool?> displayOptions = new(StringComparer.Ordinal);
    private long displayRefreshAt;
    private string? displayNotice;

    private readonly Dictionary<string, string> fields = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> drafts = new(StringComparer.Ordinal);
    private readonly XaiverDummyTerrainPreview terrainPreview = new();
    private readonly XaiverBossModEncounterPanel encounterPanel = new(Plugin.PluginInterface, observation);
    private readonly XaiverEncounterListsPanel encounterLists = new(configuration);
    private long refreshAt, navigationRefreshAt;
    private string navigationStatus = "";
    private string? preset;
    private string presetInput = "";
    private string? notice;
    private Vector3? destination;
    private enum Pane { None, Radar, Movement, Encounter, Windows }
    private enum NativeWindow { Settings, Rotation, Ai, Replay }
    private string? windowsNotice;
    private Pane requestedPane;
    private bool connection;
    private XaiverBossModPositionBridge.EncounterHints encounter;

    internal void ToggleDisplay()
    {
        if (IsOpen) { IsOpen = false; return; }
        requestedPane = Pane.Radar;
        IsOpen = true;
    }

    internal void OpenMovement()
    {
        requestedPane = Pane.Movement;
        IsOpen = true;
    }

    public override void OnOpen()
    {
        Size = new Vector2(460, 530);
        SizeCondition = ImGuiCond.FirstUseEver;
        navigationRefreshAt = refreshAt = 0;
        notice = displayNotice = windowsNotice = null;
        displayRefreshAt = 0;
        displayOptions.Clear();
        drafts.Clear();
        encounterPanel.Reset();
        terrainPreview.Reset();
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, .78f);
        if (!ImGui.BeginTabBar("##XaiverBossModAiTabs")) return;
        try
        {
            if (ImGui.BeginTabItem("雷達與提示", requestedPane == Pane.Radar ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None))
            {
                if (requestedPane == Pane.Radar) requestedPane = Pane.None;
                try { DrawNativeDisplay(); }
                finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("移動與身位", requestedPane == Pane.Movement ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None))
            {
                if (requestedPane == Pane.Movement) requestedPane = Pane.None;
                try { DrawMovement(); }
                finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("副本機制", requestedPane == Pane.Encounter ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None))
            {
                if (requestedPane == Pane.Encounter) requestedPane = Pane.None;
                try
                {
                    DrawMitigationLeadControls();
                    DrawMitigationJournal();
                    encounterPanel.Draw(bossMod.Installed);
                    encounterLists.Draw();
                }
                finally { ImGui.EndTabItem(); }
            }
            if (ImGui.BeginTabItem("功能視窗", requestedPane == Pane.Windows ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None))
            {
                if (requestedPane == Pane.Windows) requestedPane = Pane.None;
                try { DrawWindowsDirectory(); }
                finally { ImGui.EndTabItem(); }
            }
        }
        finally { ImGui.EndTabBar(); }
    }

    private static void DrawMitigationJournal()
    {
        if (!ImGui.CollapsingHeader("本場敵方技能與減傷判斷紀錄")) return;
        ImGui.TextWrapped("各副本、各職業共用的唯讀讀條與實際自動減傷提交紀錄。未分類不會自行當作團傷；只看到讀條不代表已觸發。同副本、同職業保留最近一場直到下次進戰。");
        var rows=XaiverMitigationObservation.Journal.Snapshot();
        if(rows.Length==0){ImGui.TextDisabled("本場尚未觀察到敵方讀條或減傷判斷。");return;}
        ImGui.TextDisabled($"最近 {rows.Length} 筆（最多 64 筆），同一讀條會更新而非重複累計。");
        foreach(var row in rows)
        {
            var state=row.State switch
            {
                XaiverMitigationJournal.Decision.Accepted=>"已提交",
                XaiverMitigationJournal.Decision.Rejected=>"提交未接受",
                XaiverMitigationJournal.Decision.Skipped=>"略過",
                XaiverMitigationJournal.Decision.Selected=>"已確認候選",
                XaiverMitigationJournal.Decision.Deferred=>"本次條件未滿（未選招）",
                _=>"僅觀察"
            };
            var reason=XaiverMitigationJournal.DiagnosticText(row.Reason);
            ImGui.TextWrapped($"{row.Kind}｜{XaiverMitigationJournal.ActionText(row)}｜{state}{XaiverMitigationJournal.SkillText(row)}{(reason.Length==0?"":$"｜{reason}")}：{row.Detail}");
            ImGui.TextWrapped($"{XaiverMitigationJournal.ActorText(row)}｜{(row.Source==0?"BMR受擊":"原生讀條目標")}：{XaiverMitigationJournal.TargetText(row)}");
        }
        ImGui.Separator();
    }

    private void DrawMitigationLeadControls()
    {
        ImGui.TextUnformatted("Xaiver 自動減傷提前量");
        ImGui.TextWrapped("只影響已逐職開啟的本人／團傷自動減傷，不會啟用循環、BMR 移動或變更原生設定。本人死刑須由已知敵方讀條或 BMR 同一筆受擊預測確認命中本人，單純倒數不會觸發。");
        var raid = XaiverBmrControlPolicy.RaidwideLead(configuration.BmrRaidwideLeadSeconds);
        var buster = XaiverBmrControlPolicy.SelfBusterLead(configuration.NativeSelfBusterLeadSeconds);
        ImGui.BeginDisabled(Plugin.ClientState.IsPvP || Plugin.Condition[global::Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]);
        try
        {
            if (ImGui.SliderFloat("全隊傷害提前（秒）", ref raid, .6f, 5f, "%.1f"))
            {
                configuration.BmrRaidwideLeadSeconds = XaiverBmrControlPolicy.RaidwideLead(raid);
                configuration.Save();
            }
            if (ImGui.SliderFloat("本人死刑提前（秒）", ref buster, .6f, 3.5f, "%.1f"))
            {
                configuration.NativeSelfBusterLeadSeconds = XaiverBmrControlPolicy.SelfBusterLead(buster);
                configuration.Save();
            }
        }
        finally { ImGui.EndDisabled(); }
        ImGui.TextDisabled("預設 5 / 3.5 秒。保留最小 0.6 秒、合法插技、技能就緒、效果/事件去重及既有時間軸限制。");
        ImGui.Separator();
    }

    private void DrawWindowsDirectory()
    {
        ImGui.TextUnformatted("Xaiver 繁體中文功能");
        if (ImGui.Button("雷達與機制提示")) requestedPane = Pane.Radar;
        if (ImGui.Button("移動與身位控制")) requestedPane = Pane.Movement;
        if (ImGui.Button("副本機制與倒數")) requestedPane = Pane.Encounter;

        ImGui.Separator();
        ImGui.TextUnformatted("BossMod Reborn 原生視窗");
        var installed = bossMod.Installed;
        ImGui.TextDisabled(installed ? "BossMod Reborn 已載入。" : "未偵測到已載入的 BossMod Reborn。");
        ImGui.TextWrapped("入口為繁體中文；另外開啟的原生視窗與原始提示由 BossMod Reborn 決定語言。");
        DrawNativeWindowButton("開啟原生設定", NativeWindow.Settings, installed);
        DrawNativeWindowButton("顯示／隱藏循環與戰鬥預設", NativeWindow.Rotation, installed);
        DrawNativeWindowButton("顯示／隱藏 AI 控制", NativeWindow.Ai, installed);
        DrawNativeWindowButton("顯示／隱藏錄影回放管理", NativeWindow.Replay, installed);
        ImGui.TextWrapped("副本個別設定與技能冷卻計畫：原生設定 → 支援的副本（Supported Fights），點該副本的齒輪或剪貼簿。只在上游支援時顯示。");
        ImGui.TextDisabled("這些入口只開啟或切換視窗，不啟用 AI、套用預設或開始錄影。");
        if (windowsNotice is not null) ImGui.TextWrapped(windowsNotice);
    }

    private void DrawNativeWindowButton(string label, NativeWindow window, bool installed)
    {
        // Fixed UI routes only. The replay route deliberately has no recording arguments.
        var provider = bossMod.ProviderId;
        var main = provider is null ? "" : XaiverBossModRoute.Command(provider, false);
        var ai = provider is null ? "" : XaiverBossModRoute.Command(provider, true);
        var route = window switch
        {
            NativeWindow.Settings => (main, main),
            NativeWindow.Rotation => (main, main + " ar ui"),
            NativeWindow.Ai => (ai, ai + " ui"),
            NativeWindow.Replay => (main, main + " r"),
            _ => throw new ArgumentOutOfRangeException(nameof(window)),
        };
        var available = installed && provider is not null && Plugin.CommandManager.Commands.ContainsKey(route.Item1);
        ImGui.BeginDisabled(!available);
        try
        {
            if (!ImGui.Button(label) || !available) return;
            var sent = false;
            try { if (bossMod.ProviderId == provider) sent = Plugin.CommandManager.ProcessCommand(route.Item2); }
            catch { /* BMR may unload after the availability check. */ }
            windowsNotice = sent ? "已送出切換視窗的指令。" : "未能送出視窗指令。請確認 BossMod Reborn 仍在載入。";
        }
        finally { ImGui.EndDisabled(); }
    }

    private void DrawNativeDisplay()
    {
        if (!bossMod.Installed)
        {
            ImGui.TextWrapped("請先安裝並啟用 BossMod Reborn。此頁使用它的原生雷達與副本模組，不會另啟一份。");
            return;
        }

        var now = Environment.TickCount64;
        if (now >= displayRefreshAt)
        {
            displayRefreshAt = now + 700;
            foreach (var (field, _) in DisplayOptions)
                displayOptions[field] = bossMod.ReadDisplayOption(field);
        }

        ImGui.Separator();
        ImGui.TextUnformatted("副本顯示設定");
        foreach (var (field, label) in DisplayOptions)
        {
            var observed = displayOptions.GetValueOrDefault(field);
            var next = observed ?? false;
            ImGui.BeginDisabled(observed is null || Plugin.ClientState.IsPvP ||
                field == "ShowDemo" && displayOptions.GetValueOrDefault("EnableRadar") != true);
            try
            {
                if (ImGui.Checkbox($"{label}##BmrDisplay{field}", ref next))
                {
                    var saved = bossMod.TryWriteDisplayOption(field, next);
                    displayNotice = saved ? $"已確認：{label}{(next ? "已開啟" : "已關閉")}。" :
                        $"BossMod Reborn 未確認「{label}」的變更。";
                    displayOptions[field] = bossMod.ReadDisplayOption(field);
                    displayRefreshAt = 0;
                }
            }
            finally { ImGui.EndDisabled(); }
        }
        ImGui.TextWrapped("非副本時可開啟測試雷達預覽。這一頁只調整顯示，不會開啟移動或代放技能。");
        if (ImGui.Button("查看所有功能視窗入口")) requestedPane = Pane.Windows;
        if (displayOptions.GetValueOrDefault("EnableRadar") is null)
            ImGui.TextWrapped("無法讀取部分原生設定。請確認 BossMod Reborn 已更新；必要時可用下方的相容性入口。");
        if (ImGui.CollapsingHeader("相容性備援：原生設定"))
        {
            ImGui.TextWrapped("常用設定可直接在此使用。下方只供相容性備援，另外開啟的視窗與原始機制提示由 BossMod Reborn 決定語言。");
            if (ImGui.Button("開啟 BossMod Reborn 原生設定"))
                displayNotice = Plugin.TryOpenBossModNativeSettings()
                    ? "已送出開啟原生設定的指令。" : "找不到可用的 BossMod Reborn 設定指令。";
        }
        if (Plugin.ClientState.IsPvP) ImGui.TextDisabled("PvP 場景只顯示狀態，不更改設定。");
        if (displayNotice is not null) ImGui.TextWrapped(displayNotice);
    }

    private void DrawMovement()
    {
        DrawIndependentControls();
        DrawDummyGeometry();
        terrainPreview.Draw();
        var fallback = configuration.VnavPositionalFallback;
        if (ImGui.Checkbox("MappingTheRealm 木人走位備援", ref fallback))
        {
            configuration.VnavPositionalFallback = fallback;
            configuration.Save();
        }
        ImGui.TextWrapped("預設關閉。僅在訓練木人、BossModReborn 沒有路徑時，才透過 MappingTheRealm 的相容介面找路；仍支援舊版 vnavmesh 單獨載入。");
        var now = Environment.TickCount64;
        if (now >= navigationRefreshAt)
        {
            navigationStatus = XaiverVnavPositionalFallback.ReadConnectionStatus(Plugin.PluginInterface);
            navigationRefreshAt = now + 500;
        }
        ImGui.TextWrapped($"尋路插件：{navigationStatus}");
        if (!bossMod.Installed)
        {
            ImGui.TextWrapped("未載入 BossModReborn 時，仍可用 Xaiver 的身位提示和真北備援。沒有可確認的安全路徑時，不會自動走路。");
            return;
        }

        ImGui.Separator();
        ImGui.TextUnformatted("BossModReborn 移動設定");
        Refresh();
        if (!connection)
        {
            ImGui.TextWrapped("無法讀取 BossModReborn 的設定。請確認插件已載入並支援設定介面。");
            return;
        }

        ImGui.TextUnformatted(destination is { } end ? $"移動中：目的地 {end.X:F1}、{end.Z:F1}" : "目前沒有移動路徑");
        ImGui.TextWrapped($"Xaiver 身位：{bossMod.Status}");
        if (encounter.CurrentPositionSafe == false)
            ImGui.TextWrapped("BossMod 判定目前位置不適合規劃身位路線。");
        if (encounter.Raidwide is { } groupHit) ImGui.TextUnformatted($"預計團傷：{groupHit:F1} 秒");
        if (encounter.Tankbuster is { } tankHit) ImGui.TextUnformatted($"預計坦克重擊：{tankHit:F1} 秒");
        if (encounter.Raidwide.HasValue || encounter.Tankbuster.HasValue)
            ImGui.TextDisabled("倒數只供提示，不會代替玩家施放減傷。");
        ImGui.BeginDisabled(Plugin.ClientState.IsPvP);
        try
        {
            if (ImGui.Button("啟用自動移動")) Send("on", "已送出啟用自動移動的指令。");
            ImGui.SameLine();
            if (ImGui.Button("停用自動移動")) Send("off", "已送出停用自動移動的指令。");
            Choice("跟隨對象", "FollowSlot", FollowValues, FollowLabels);
            Choice("移動模式", "MovementMode", MovementValues, MovementLabels);
            var full = Read("MovementMode") == "Full";
            ImGui.TextWrapped(full ? "完整移動可能跟隨目標及規避機制；Xaiver 的 AI身位只接管「只走身位」。" :
                "只在近戰範圍內調整側面或背面，不會追怪或代替你閃避機制。");

            ImGui.Separator();
            ImGui.TextUnformatted($"戰鬥預設：{(string.IsNullOrEmpty(preset) ? "未選擇" : preset)}");
            ImGui.InputText("既有預設名稱", ref presetInput, 160);
            if (ImGui.Button("套用已存在的預設"))
            {
                var name = presetInput.Trim();
                Result(name.Length > 0 && bossMod.TrySetPanelPreset(name), "已套用指定預設。",
                    "找不到這個預設，或 BossModReborn 未接受。");
            }
            ImGui.SameLine();
            if (ImGui.Button("清除戰鬥預設"))
                Result(bossMod.TrySetPanelPreset(""), "已清除戰鬥預設。");
            ImGui.TextWrapped("使用 Xaiver 控制身位時請留空。");
            ImGui.Spacing();
            ImGui.TextWrapped("選擇預設可能使 BossModReborn 依該預設使用技能。");

            ImGui.Separator();
            ImGui.TextUnformatted("快速設定");
            Flag("暫停移動", "ForbidMovement");
            Flag("跟隨目前目標", "FollowTarget", full);
            Flag("騎乘時停止移動", "ForbidAIMovementMounted");
            Flag("禁止使用技能", "ForbidActions");
            Flag("手動選擇目標", "ManualTarget");
            var positionalsUsed = !full || Read("FollowTarget") == "True";
            Choice("指定身位", "DesiredPositional", PositionValues, PositionLabels, positionalsUsed);

            if (ImGui.CollapsingHeader("距離與移動時機"))
            {
                Slider("跟隨敵人的最遠距離", "MaxDistanceToTarget", 30, full && Read("FollowTarget") == "True");
                Slider("跟隨敵人的最近距離", "MinDistance", 25, full && Read("FollowTarget") == "True");
                Slider("跟隨隊友的距離", "MaxDistanceToSlot", 30, full);
                Slider("與危險區的額外距離", "PreferredDistance", 3, true);
                Slider("移動反應延遲", "MoveDelay", 2, true, "%0.2f 秒");
                Flag("不載入障礙地圖", "DisableObstacleMaps");
            }
        }
        finally { ImGui.EndDisabled(); }
        if (Plugin.ClientState.IsPvP) ImGui.TextDisabled("PvP 場景不提供設定操作。");
        if (notice is not null) ImGui.TextWrapped(notice);
    }

    // This is geometry only, not a route or a request to move.
    private static void DrawDummyGeometry()
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player ||
            !XaiverManualPositionalPreview.IsMelee(player.ClassJob.RowId) ||
            Plugin.TargetManager.Target is not IBattleNpc { NameId: 541, IsTargetable: true, CurrentHp: > 0 } dummy)
            return;

        if (XaiverMeleeFacing.Read(player, dummy) == XaiverEnemyArc.Any)
        {
            ImGui.TextDisabled("木人身位判定：真北生效中，或目標不需要身位。");
            return;
        }
        var position = player.Position;
        var target = dummy.Position;
        var heading = dummy.Rotation;
        if (!XaiverBossModPositionalPolicy.HasUsableGeometry(position, target, heading)) return;
        var offset = new Vector2(position.X - target.X, position.Z - target.Z);
        var flank = XaiverBmrPositionalGeometry.Score(offset, heading, XaiverPositionalNeed.Flank, dummy.HitboxRadius);
        var rear = XaiverBmrPositionalGeometry.Score(offset, heading, XaiverPositionalNeed.Rear, dummy.HitboxRadius);
        var state = flank == 2 ? "已在側面" : rear == 2 ? "已在背面" :
            flank == 0 ? "超出走位判定範圍" : "目前不在側面或背面";
        ImGui.TextWrapped($"木人身位判定：{state}（只判讀位置，不確認路徑）");
    }

    private void DrawIndependentControls()
    {
        ImGui.TextUnformatted("Xaiver 獨立身位");
        var job = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        if (!XaiverManualPositionalPreview.IsMelee(job))
        {
            ImGui.TextDisabled("請切換至近戰職業以調整獨立身位。");
            return;
        }
        ImGui.BeginDisabled(Plugin.ClientState.IsPvP);
        try
        {
            var flags = configuration.MeleeQuickOptionsFor(job);
            var guidance = flags.Has(XaiverMeleeQuickOption.Position);
            if (ImGui.Checkbox("顯示下一招身位", ref guidance))
            {
                configuration.MeleeQuickOptionsByJob ??= new();
                configuration.MeleeQuickOptionsByJob[job] = XaiverMeleeQuickPolicy.Toggle(flags, XaiverMeleeQuickOption.Position);
                configuration.Save();
            }
            var north = configuration.TrueNorthFor(job);
            if (ImGui.Checkbox("身位不符時允許循環使用真北", ref north))
                configuration.SetTrueNorthFor(job, north);
        }
        finally { ImGui.EndDisabled(); }
        ImGui.TextDisabled("關閉循環時只提示，不會代按真北。");
    }

    private void Refresh()
    {
        var now = Environment.TickCount64;
        if (now < refreshAt) return;
        refreshAt = now + 600;
        connection = bossMod.ReadPanel(Fields, fields, out preset, out destination);
        encounter = connection ? bossMod.ReadEncounterHints(Plugin.ObjectTable.LocalPlayer?.Position) : default;
    }

    private string? Read(string field) => fields.GetValueOrDefault(field);

    private void Choice(string label, string field, string[] values, string[] labels, bool enabled = true)
    {
        var index = Array.IndexOf(values, Read(field));
        ImGui.BeginDisabled(!enabled || index < 0);
        try
        {
            ImGui.SetNextItemWidth(166);
            if (ImGui.Combo($"{label}##{field}", ref index, labels, labels.Length) && index >= 0 && index < values.Length)
                Write(field, values[index]);
        }
        finally { ImGui.EndDisabled(); }
    }

    private void Flag(string label, string field, bool enabled = true)
    {
        var haveValue = bool.TryParse(Read(field), out var value);
        ImGui.BeginDisabled(!enabled || !haveValue);
        try { if (ImGui.Checkbox($"{label}##{field}", ref value)) Write(field, value.ToString()); }
        finally { ImGui.EndDisabled(); }
    }

    private void Slider(string label, string field, float max, bool enabled, string format = "%.1f 碼")
    {
        var haveValue = float.TryParse(Read(field), NumberStyles.Float, CultureInfo.CurrentCulture, out var value) &&
            float.IsFinite(value);
        if (drafts.TryGetValue(field, out var draft)) value = draft;
        ImGui.BeginDisabled(!enabled || !haveValue);
        try
        {
            ImGui.SetNextItemWidth(168);
            if (ImGui.SliderFloat($"{label}##{field}", ref value, 0, max, format))
                drafts[field] = value;
            if (ImGui.IsItemDeactivatedAfterEdit() && drafts.Remove(field, out draft) && float.IsFinite(draft))
            {
                var text = Math.Clamp(draft, 0, max).ToString("0.##", CultureInfo.CurrentCulture);
                if (field == "MoveDelay") Send($"movedelay {text}", "已送出移動延遲設定。");
                else Write(field, text);
            }
        }
        finally { ImGui.EndDisabled(); }
    }

    private void Write(string field, string value) =>
        Result(bossMod.TryWritePanelField(field, value), "已儲存 BossModReborn 設定。");

    private void Send(string command, string message) =>
        Result(Plugin.SendBossModAiCommand(command), message);

    private void Result(bool ok, string success, string failure = "BossModReborn 未接受這項設定。")
    {
        notice = ok ? success : failure;
        refreshAt = 0;
    }
}
