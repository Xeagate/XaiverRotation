using System;
using Dalamud.Bindings.ImGui;

namespace Xaiver.Dalamud;

internal static class XaiverManualMacroQueuePanel
{
    internal static void Draw(bool enabled, bool unavailable, Action<bool> setEnabled)
    {
        if (ImGui.Checkbox("手動技能巨集使用遊戲佇列（試驗性）", ref enabled))
            setEnabled(enabled);
        ImGui.TextWrapped("讓手動按下的 /ac 技能巨集使用遊戲原本的佇列。只支援 PvE 的一般技能，不改冷卻、動畫鎖或優先順序。建議每個巨集只放一行 /ac，並關閉其他插件的巨集佇列功能。");
        if (unavailable)
            ImGui.TextWrapped("目前無法啟用巨集佇列，已保留遊戲原本的操作。");
    }
}
