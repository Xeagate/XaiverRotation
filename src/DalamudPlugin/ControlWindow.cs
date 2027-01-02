using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Interface.Windowing;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class ControlWindow : Window
{
    private readonly Configuration configuration;
    private readonly CombatAutoRotation rotation;
    private readonly XaiverAppearance appearance;
    private readonly Action openWorkspace;
    private readonly XaiverSkillPanel skillPanel = new();
    private readonly RangedLivePreview rangedPreview = new();
    internal Action? ToggleHud { get; set; }
    internal Action? OpenShortcuts { get; set; }

    public ControlWindow(Configuration configuration, CombatAutoRotation rotation, XaiverAppearance appearance, Action openWorkspace)
        : base("Xaiver 小型控制###XaiverControlWindow")
    {
        this.configuration = configuration;
        this.rotation = rotation;
        this.appearance = appearance;
        this.openWorkspace = openWorkspace;
        Size = new Vector2(460, 355);
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(380, 275), MaximumSize = new Vector2(740, 570) };
        SizeCondition = ImGuiCond.FirstUseEver;
        Flags |= ImGuiWindowFlags.NoBackground;
    }

    public override bool DrawConditions() => XaiverOverlayVisibilityCondition.Allows(configuration.ControlVisibility, IsOpen);

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        ControlWidgets.Header(rotation);
        if (ImGui.BeginTabBar("XaiverQuickTabs"))
        {
            try
            {
                DrawTab("基本", DrawBasic);
                DrawTab("技能", () => skillPanel.Draw(configuration));
                DrawTab("資源", DrawResources);
                DrawTab("判定", () => XaiverDecisionPanel.Draw(rotation));
            }
            finally { ImGui.EndTabBar(); }
        }
        ImGui.Separator();
        if (ImGui.Button("主視窗")) openWorkspace();
        ImGui.SameLine();
        if (ImGui.Button("技能 HUD")) ToggleHud?.Invoke();
        ImGui.SameLine();
        if (ImGui.Button("快捷列巨集")) OpenShortcuts?.Invoke();
    }

    private void DrawBasic()
    {
        if (configuration.QuickShowCooldown) ControlWidgets.GcdBar();
        ControlWidgets.DrawMode(rotation, configuration);
        ImGui.TextWrapped(rotation.Status);
        if (configuration.QuickShowTrace)
        {
            ImGui.Separator();
            ControlWidgets.DrawTrace(compact: true);
        }
        ControlWidgets.DisabledWrapped("關閉所有控制視窗即可停止循環。");
    }

    private void DrawResources()
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.ObjectTable.LocalPlayer is not { } player)
        {
            ImGui.TextWrapped("登入並進入非 PvP 區域後才顯示角色資源。");
            return;
        }

        ImGui.TextUnformatted("即時資源（唯讀）");
        ImGui.TextUnformatted($"HP：{player.CurrentHp} / {player.MaxHp}　MP：{player.CurrentMp}");
        var job = player.ClassJob.RowId;
        if (job == 31)
        {
            var gauge = Plugin.JobGauges.Get<MCHGauge>();
            if (gauge.Heat <= 100 && gauge.Battery <= 100)
            {
                XaiverWindowSurface.ResourceBar(gauge.Heat / 100f, $"熱量 {gauge.Heat} / 100");
                XaiverWindowSurface.ResourceBar(gauge.Battery / 100f, $"電量 {gauge.Battery} / 100");
                ImGui.TextUnformatted($"過熱中：{UiZhTw.YesNo(gauge.IsOverheated)}");
            }
        }
        else if (job is 23 or 38)
        {
            rangedPreview.Refresh(rotation.IsRunning ? rotation.AreaMode : configuration.AreaFor(job));
            ImGui.TextWrapped(rangedPreview.Gauge);
        }
        ImGui.TextWrapped("這裡只顯示遊戲讀值，不會啟動循環或施放技能。");
    }

    private static void DrawTab(string title, Action draw)
    {
        if (!ImGui.BeginTabItem(title)) return;
        try
        {
            if (!Plugin.UsesNativeGlass) { draw(); return; }
            var visible = XaiverWindowSurface.BeginRegion("##QuickBody", new Vector2(0, -ImGui.GetFrameHeight() - 24), true, 0.38f);
            try { if (visible) draw(); }
            finally { ImGui.EndChild(); }
        }
        finally { ImGui.EndTabItem(); }
    }
}
