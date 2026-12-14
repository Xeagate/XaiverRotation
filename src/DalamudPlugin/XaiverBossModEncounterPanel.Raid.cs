using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Raid = XaiverRotation.Engine.XaiverRaidMechanics;

namespace Xaiver.Dalamud;

internal sealed partial class XaiverBossModEncounterPanel
{
    private bool DrawRaidMechanics(long now)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene) return false;
        uint zone = Plugin.ClientState.TerritoryType;
        var duty = Plugin.DutyState.ContentFinderCondition.RowId;
        if (!Raid.Supports(zone, duty)) return false;
        if (!Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } player)
        {
            ImGui.TextDisabled("等待進入戰鬥。");
            return true;
        }
        var scope = new Raid.Scope(zone, duty, player.GameObjectId);
        var (a, b) = observation.ReadRaid(scope, now);
        if (a is { } one) Show(one);
        if (b is { } two) Show(two);
        if (observation.ReadBomb(scope, now) is { } bomb)
        {
            var window = bomb.Seconds <= 7 ? "已進入最後 7 秒" : "尚未進入最後 7 秒";
            var context = bomb.ConcurrentTag != null ? $"首次見到時，Neo 讀條標記：{bomb.ConcurrentTag}（僅同期）。"
                : bomb.Anonymous ? "遊戲未提供來源。" : "無可靠的同期讀條標記。";
            ImGui.TextWrapped($"絕妖星 P4｜本人 5546 連續觀察：{window}。{context}未確認本人動靜或解除。");
        }
        else if (a == null && b == null)
            ImGui.TextDisabled(zone == Raid.O4s
                ? "等待 O4S 強化火冰雷或大十字讀條。"
                : zone == Raid.Tea ? "等待絕亞歷山大 P4 開場動靜劍（僅觀察）。"
                    : "等待絕妖星 P4 大十字或全隊傷害讀條。");
        return true;
    }

    private static void Show(Raid.Cue cue)
    {
        var phase = cue.Phase switch
        {
            Raid.Stage.O4sExdeath => "O4S P1",
            Raid.Stage.O4sNeo => "O4S P2",
            Raid.Stage.TeaP4FinalWord => "絕亞歷山大 P4 開場",
            _ => "絕妖星 P4",
        };
        ImGui.TextWrapped($"{phase}｜{cue.Message}　讀條剩 {cue.Seconds:F1} 秒（遊戲讀條）");
        if (cue.ActorTag is { } tag)
            ImGui.TextWrapped($"Neo 目前的真假標記：{tag}。這不是本人的動靜判定。");
    }
}
