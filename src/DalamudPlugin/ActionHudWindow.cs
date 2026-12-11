using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Windowing;

namespace Xaiver.Dalamud;

internal sealed class ActionHudWindow : Window
{
    private readonly XaiverAppearance appearance;
    private readonly Configuration configuration;
    private readonly CombatAutoRotation rotation;
    public ActionHudWindow(XaiverAppearance appearance, Configuration configuration, CombatAutoRotation rotation) : base("Xaiver 技能 HUD###XaiverActionHud")
    {
        this.appearance = appearance;
        this.configuration = configuration;
        this.rotation = rotation;
        Flags |= ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoCollapse;
        Size = new Vector2(300, 205);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override bool DrawConditions() =>
        !configuration.HudCombatOnly ||
        (Plugin.ClientState.IsLoggedIn && Plugin.Condition[ConditionFlag.InCombat]);

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        ControlWidgets.GcdBar();
        if (configuration.HudShowNextAction)
        {
            ControlWidgets.DrawNextAction(rotation, traceTeachingHud: true);
            if (Plugin.IsTraining) ImGui.TextDisabled("練習模式・只顯示建議");
            ImGui.Separator();
        }
        ControlWidgets.DrawTrace(compact: true, includeTraining: !configuration.HudShowNextAction);
        ImGui.TextDisabled("HUD 只顯示資訊，不會啟動循環。");
    }
}
