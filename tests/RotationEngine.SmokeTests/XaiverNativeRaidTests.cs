using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Xaiver.Dalamud;

namespace FFXIVClientStructs.FFXIV.Client.Game
{
    internal enum ActionType : byte { Action = 1 }
}

namespace Dalamud.Bindings.ImGui
{
    internal static partial class ImGui
    {
        public static readonly List<string> Output = [];
        public static void TextWrapped(string message) => Output.Add(message);
        public static void TextDisabled(string message) => Output.Add(message);
    }
}

namespace Xaiver.Dalamud
{
    // Only the platform and surrounding window are fixtures. Link the production sampler and draw method.
    internal sealed partial class XaiverBossModEncounterPanel
    {
        private readonly XaiverEncounterObservation observation = new();
        internal string Render(long now, bool update = true, bool invalidated = false)
        {
            if (update) observation.Observe(now, invalidated);
            ImGui.Output.Clear();
            DrawRaidMechanics(now);
            return string.Join("\n", ImGui.Output);
        }
    }
}

namespace XaiverRotation.SmokeTests
{
    internal static class XaiverNativeRaidTests
    {
        private sealed record Boss(uint NameId, uint BaseId, ulong GameObjectId,
            uint CastActionId, float CurrentCastTime, float TotalCastTime) : IBattleNpc
        {
            public bool IsCasting => CastActionId != 0;
            public bool IsTargetable => false;
            public bool IsDead { get; init; }
            public byte CastActionType { get; init; } = 1;
            public ReplayStatus[] StatusList { get; init; } = [];
            public Vector3 Position => default;
            public float Rotation => 0;
            public float HitboxRadius => 0;
        }

        internal static void Run()
        {
            static void Check(bool ok, string label)
            {
                if (!ok) throw new InvalidOperationException("Raid UI: " + label);
            }
            var panel = new XaiverBossModEncounterPanel();
            var world = Plugin.ObjectTable;
            var client = Plugin.ClientState;
            var duty = Plugin.DutyState;
            var conditions = Plugin.Condition;
            var t = 1000L;
            string Step(params Boss[] actors)
            {
                world.Clear();
                world.AddRange(actors);
                return panel.Render(t += 125);
            }
            static bool Empty(string text) => !text.Contains("讀條剩");
            try
            {
                client.IsLoggedIn = true;
                client.TerritoryType = 698;
                duty.RowId = 259;
                world.LocalPlayer = new(100, 1234);
                conditions.Add(ConditionFlag.InCombat);
                var ex = new Boss(6052, 0, 0x40000001, 9211, 1, 3);
                var neo = new Boss(6055, 0, 0x40000002, 9259, 1, 5);
                var fire = Step(ex);
                Check(fire.Contains("O4S P1｜火：停止移動") && fire.Contains("遊戲讀條"), "fire");
                Check(Step(ex with { CastActionId = 9212 }).Contains("冰：保持移動"), "ice");
                Check(Step(ex with { CastActionId = 9213 }).Contains("雷：遠離"), "thunder");
                Check(Empty(Step(ex, ex with { GameObjectId = 0x40000004 })), "ambiguous actor");
                Check(Empty(Step(ex, neo)), "conflicting phases");
                Check(Empty(Step(ex with { CastActionType = 2 })) && Empty(Step(ex with { NameId = 6055 })) &&
                    Empty(Step(ex with { GameObjectId = 1234 })) && Empty(Step(ex with { IsDead = true })) &&
                    Empty(Step(ex with { CurrentCastTime = float.NaN })), "bad source/time");
                Check(Step(neo).Contains("O4S P2｜大十字 Alpha") &&
                    Step(neo with { CastActionId = 9260 }).Contains("大十字 Delta") &&
                    Step(neo with { CastActionId = 9261 }).Contains("大十字 Omega"), "phase 2");
                Check(Empty(panel.Render(t + 401, false)), "stale");
                var frozen = ex with { CurrentCastTime = 2.8f };
                Check(!Empty(Step(frozen)) && !Empty(Step(frozen)) && Empty(Step(frozen)), "no timer extension");
                Check(Empty(Step()) && !Empty(Step(ex)), "cancelled and recast");
                world.LocalPlayer = new(100, 4567);
                Check(Empty(panel.Render(t, false)), "no cross-player reuse");
                Check(!Empty(Step(ex)) && Empty(panel.Render(t, invalidated: true)), "wipe/completion");
                duty.RowId = 255;
                Check(Empty(Step(ex)), "normal duty excluded");
                client.TerritoryType = 1363;
                Check(Empty(Step(ex)), "wrong duty");
                duty.RowId = 1094;
                Check(Empty(Step(ex)) && Empty(Step(neo)), "cross-zone");
                var gc = neo with { BaseId = 0x4C36, CastActionId = 47892, TotalCastTime = 9,
                    StatusList = [new(2056, 1122, 5)] };
                var upsurge = ex with { BaseId = 0x482B, CastActionId = 49738, TotalCastTime = 5 };
                var both = Step(gc, upsurge);
                Check(both.Contains("絕妖星 P4｜大十字") && both.Contains("49738") &&
                    both.Contains("標記：真") && both.Contains("不是本人的動靜判定"), "two live channels");
                Check(!Step(gc with { StatusList = [] }).Contains("標記"), "no carried truth");
                Check(!Step(gc with { StatusList = [new(2056, 1121, 2), new(2056, 1122, 2)] }).Contains("標記"),
                    "overlapping truth");
                Check(Step(gc with { StatusList = [new(2056, 1121, .05f)] }).Contains("標記：假") &&
                    !panel.Render(t + 80, false).Contains("標記"), "truth expires independently");
                Check(Empty(Step(gc with { BaseId = 0x482B })), "wrong P4 source");
                Check(!Empty(Step(gc)) && Empty(panel.Render(t - 10)), "clock reversal");
                conditions.Add(ConditionFlag.Unconscious);
                Check(Empty(Step(gc)), "dead");
                conditions.Clear();
                Check(Empty(Step(gc)), "out of combat");
                conditions.Add(ConditionFlag.InCombat);
                client.IsPvP = true;
                Check(Empty(Step(gc)), "pvp");
                client.IsPvP = false;
                Plugin.Transitioning = true;
                Check(Empty(Step(gc)), "loading");
                Plugin.Transitioning = false;
                Plugin.ViewingCutscene = true;
                Check(Empty(Step(gc)), "cutscene");
                Plugin.ViewingCutscene = false;
                client.IsLoggedIn = false;
                Check(Empty(Step(gc)), "logout");
                Console.WriteLine("PASS: Xaiver native encounter observer through raid panel output, O4S and DMU.");
            }
            finally
            {
                world.Clear();
                world.LocalPlayer = null;
                client.IsPvP = client.IsLoggedIn = Plugin.Transitioning = Plugin.ViewingCutscene = false;
                duty.RowId = client.TerritoryType = 0;
                conditions.Clear();
                ImGui.Output.Clear();
            }
        }
    }
}
