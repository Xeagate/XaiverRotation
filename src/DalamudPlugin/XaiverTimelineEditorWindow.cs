using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Windowing;

namespace Xaiver.Dalamud;

internal sealed class XaiverTimelineEditorWindow : Window
{
    private readonly XaiverAppearance appearance;
    private readonly Action<FileDialogManager> drawEditor;
    private readonly FileDialogManager dialogs = new();
    private bool focusOnOpen;

    internal XaiverTimelineEditorWindow(XaiverAppearance appearance, Action<FileDialogManager> drawEditor)
        : base("Xaiver 時間軸編輯器###XaiverTimelineEditor")
    {
        this.appearance = appearance;
        this.drawEditor = drawEditor;
        Flags |= ImGuiWindowFlags.NoBackground;
        Size = new Vector2(1160, 670);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(560, 400),
            MaximumSize = new Vector2(2400, 1600),
        };
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    internal void Open()
    {
        focusOnOpen = true;
        IsOpen = true;
    }

    public override void PreDraw()
    {
        if (!focusOnOpen)
            return;

        ImGui.SetNextWindowFocus();
        focusOnOpen = false;
    }

    public override void Draw()
    {
        if ((Flags & ImGuiWindowFlags.NoBackground) != 0)
            XaiverWindowSurface.DrawGlass(appearance, 0.75f);
        dialogs.Draw();
        drawEditor(dialogs);
    }
}
