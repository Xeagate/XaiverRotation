using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Xaiver.Dalamud;

internal sealed class ActionHudWindow : Window
{
    private readonly XaiverAppearance appearance;
    private readonly Configuration configuration;
    private readonly CombatAutoRotation rotation;
    private bool locatePending;
    private long previewUntil;
    private bool offlineLocate;
    public ActionHudWindow(XaiverAppearance appearance, Configuration configuration, CombatAutoRotation rotation) : base("Xaiver 技能 HUD###XaiverActionHud")
    {
        this.appearance = appearance;
        this.configuration = configuration;
        this.rotation = rotation;
        Flags |= ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoCollapse;
        Size = new Vector2(300, 205);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    internal void Locate()
    {
        CancelLocatePreview();
        IsOpen = true;
        offlineLocate = XaiverOverlayVisibilityCondition.CanPreviewOffline;
        if (!offlineLocate && !XaiverOverlayVisibilityCondition.InGame) return;
        locatePending = true;
        previewUntil = System.Environment.TickCount64 + 8000;
    }

    public override void PreDraw()
    {
        if (!locatePending) return;
        var viewport = ImGui.GetMainViewport();
        var pos = viewport.WorkPos + new Vector2(viewport.WorkSize.X * .28f, viewport.WorkSize.Y * .40f);
        ImGui.SetNextWindowPos(pos, ImGuiCond.Always);
        ImGui.SetNextWindowFocus();
        locatePending = false;
    }

    private void CancelLocatePreview()
    {
        locatePending = false;
        previewUntil = 0;
        offlineLocate = false;
    }

    public override void OnClose() => CancelLocatePreview();

    public override bool DrawConditions()
    {
        var preview = System.Environment.TickCount64 < previewUntil;
        if (!IsOpen || !preview ||
            (offlineLocate ? !XaiverOverlayVisibilityCondition.CanPreviewOffline : !XaiverOverlayVisibilityCondition.InGame))
        {
            CancelLocatePreview();
            preview = false;
        }
        return XaiverOverlayVisibilityCondition.Allows(configuration.HudVisibility, IsOpen,
            preview: preview, offlinePreview: offlineLocate);
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        if (System.Environment.TickCount64 < previewUntil) ImGui.TextWrapped("技能 HUD｜定位預覽（不啟動循環）");
        if (!XaiverOverlayVisibilityCondition.InGame)
        {
            // Explicit offline positioning is a static placeholder, never a live player/rotation read.
            if (offlineLocate && XaiverOverlayVisibilityCondition.CanPreviewOffline &&
                System.Environment.TickCount64 < previewUntil)
                ControlWidgets.DisabledWrapped("尚未進入遊戲・僅定位，無即時技能資料");
            return;
        }
        ControlWidgets.GcdBar();
        if (configuration.HudShowNextAction)
        {
            ControlWidgets.DrawNextAction(rotation, traceTeachingHud: true);
            if (Plugin.IsTraining) ControlWidgets.DisabledWrapped("練習模式・只顯示建議");
            ImGui.Separator();
        }
        ControlWidgets.DrawTrace(compact: true, includeTraining: !configuration.HudShowNextAction);
        ControlWidgets.DisabledWrapped("HUD 只顯示資訊，不會啟動循環。");
    }
}
