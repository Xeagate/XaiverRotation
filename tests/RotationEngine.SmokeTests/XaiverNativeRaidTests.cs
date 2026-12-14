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
                // Feed the real local sampler and the actual native view. No IPC/ACT fixture.
                var local = world.LocalPlayer = new(100, 4567);
                var phaseBoss = upsurge with { CastActionId = 0 };
                var afterCast = gc with { CastActionId = 0, StatusList = [] };
                const uint actor = 0x40000002;
                static bool Seen(string output) => output.Contains("本人 5546 連續觀察");
                static ReplayStatus Bomb(float left, uint src = 0x40000002) => new(5546, 0, left, src);
                string Tick(float cast, params ReplayStatus[] list)
                {
                    local.StatusList = list;
                    return Step(gc with { CurrentCastTime = cast }, phaseBoss);
                }
                void Baseline()
                {
                    // End the previous fixture cast. Rewinding Elapsed on a continuous actor
                    // must not extend its cast deadline to keep successive cases alive.
                    local.StatusList = [];
                    Step(afterCast, phaseBoss);
                    Tick(1);
                    Tick(1.125f);
                }
                void Track()
                {
                    Baseline();
                    Check(!Seen(Tick(1.25f, Bomb(7.125f))), "single positive not enough");
                    var view = Tick(1.375f, Bomb(7));
                    Check(view.Contains("本人 5546 連續觀察：已進入最後 7 秒") &&
                        view.Contains("首次見到時，Neo 讀條標記：真（僅同期）") &&
                        view.Contains("未確認本人動靜或解除") && !view.Contains("同期提示："), "local observation only: " + view);
                }
                Check(!Seen(Tick(0, Bomb(8))) && !Seen(Tick(.125f, Bomb(7.875f))), "late attach");
                Track();
                local.StatusList = [Bomb(6.875f)];
                Check(Seen(Step(afterCast, phaseBoss)), "local continuity independent of cast end");
                var recast = Tick(1.5f, Bomb(6.75f));
                Check(Seen(recast) && !recast.Contains("首次見到時"), "later cast cannot inherit the prior observation tag");
                local.StatusList = [];
                var missing = Step(afterCast, phaseBoss);
                Check(!Seen(missing) && !missing.Contains("已解除") && !missing.Contains("成功"), "absence is not a removal");
                Check(!Seen(Tick(2, Bomb(10))) && !Seen(Tick(2.125f, Bomb(9.875f))), "one-frame gap");
                Baseline();
                Tick(1.25f, Bomb(76, 0));
                var anonymous = Tick(1.375f, Bomb(75.875f, 0));
                Check(anonymous.Contains("尚未進入最後 7 秒") && anonymous.Contains("遊戲未提供來源") &&
                    !anonymous.Contains("首次見到時"), "long anonymous timer without attribution");
                Check(!Seen(Tick(1.5f, Bomb(75.75f))) && !Seen(Tick(1.625f, Bomb(75.625f))), "changed source");
                Baseline();
                Tick(1.25f, Bomb(7, 0x40000004));
                Check(!Seen(Tick(1.375f, Bomb(6.875f, 0x40000004))), "other source");
                Plugin.PartyList = [new(new Plugin.ReplayActor(100, 44) { StatusList = [Bomb(7)] })];
                Baseline();
                Check(!Seen(Tick(1.25f, new ReplayStatus(5545, 0, 6))), "party only or another SID");
                Plugin.PartyList = [];
                foreach (var malformed in new ReplayStatus[][] {
                    [Bomb(6.875f), Bomb(6.875f)], [Bomb(6.875f), Bomb(6.875f, 0)],
                    [Bomb(float.NaN)], [Bomb(0)], [Bomb(7)], [Bomb(10)], [Bomb(2)], [new(5546, 1, 6.875f, actor)]
                })
                {
                    Track();
                    Check(!Seen(Tick(1.5f, malformed)) && !Seen(Tick(1.625f, Bomb(6.75f))),
                        "ambiguous or changed sample stays suppressed");
                }
                Track();
                Check(!Seen(Step(gc, gc, phaseBoss)), "duplicate actor");
                Track();
                Check(!Seen(Step(gc, phaseBoss, phaseBoss with { BaseId = 0x4C37, GameObjectId = 0x40000009 })), "P5");
                Track();
                local.StatusList = [Bomb(6.875f)];
                Check(!Seen(Step(gc, phaseBoss with { GameObjectId = 0x40000009 })), "new actor");
                Track();
                local.StatusList = [Bomb(6.875f)];
                Check(!Seen(Step(phaseBoss)), "no Neo");
                Track();
                Check(!Seen(panel.Render(t + 401, false)), "stale observation");
                Track();
                local.StatusList = [];
                Check(!Seen(panel.Render(t + 5, false)), "UI veto before next sample");
                Track();
                Check(!Seen(panel.Render(t + 1, invalidated: true)) && !Seen(Tick(1.5f, Bomb(6.875f))), "reset");
                Track();
                conditions.Add(ConditionFlag.Unconscious);
                Check(!Seen(Tick(1.5f, Bomb(6.875f))), "dead self");
                conditions.Remove(ConditionFlag.Unconscious);
                Check(!Seen(Tick(1.625f, Bomb(6.75f))), "no post-death reuse");
                Track();
                world.LocalPlayer = new(100, 5678) { StatusList = [Bomb(6.875f)] };
                Check(!Seen(Step(gc, phaseBoss)), "different player");
                world.LocalPlayer = local;
                Track();
                duty.RowId = 111;
                Check(!Seen(Tick(1.5f, Bomb(6.875f))), "wrong content");
                duty.RowId = 1094;
                Baseline();
                Tick(1.25f, Bomb(.25f));
                Check(Seen(Tick(1.375f, Bomb(.125f))) && !Seen(panel.Render(t + 125, false)), "deadline, not removal");
                Baseline();
                Tick(1.25f, Bomb(10));
                local.StatusList = [Bomb(9.875f)];
                var conflicting = Step(gc with { CurrentCastTime = 1.375f, StatusList = [new(2056, 1121, 5)] }, phaseBoss);
                Check(Seen(conflicting) && !conflicting.Contains("首次見到時"), "conflicting actor tag not persisted");
                Console.WriteLine("PASS: native DMU self 5546 continuity through framework sampler and raid panel.");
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

                client.IsLoggedIn = true;
                client.TerritoryType = 887;
                duty.RowId = 694;
                var finalWord = new Boss(0, 0x2C55, 0x40000401, 18557, .125f, 4);
                var motion = finalWord with { CastActionId = 18558 };
                var still = finalWord with { CastActionId = 18559 };
                var idle = finalWord with { CastActionId = 0 };
                void Arm()
                {
                    panel.Render(t, invalidated: true);
                    Check(Empty(Step(finalWord)) && Empty(Step(idle)), "TEA context only");
                }
                Check(Empty(Step(motion)), "TEA late attach");
                Arm();
                Check(Step(motion).Contains("絕亞歷山大 P4 開場｜動劍：保持移動"), "TEA motion");
                Check(Empty(Step(idle)) && Step(still).Contains("靜劍：停止移動與攻擊"), "TEA stillness");
                Check(Empty(Step(idle)) && Empty(Step(motion)), "TEA third cast excluded");
                Arm();
                Check(!Empty(Step(still)) && Empty(Step(idle)) &&
                    !Empty(Step(still)), "TEA same type in separate windows");
                Check(Empty(panel.Render(t + 401, update: false)), "TEA stale display");
                t += 401;
                Check(Empty(Step(still)), "TEA stale context");
                Arm();
                Check(Empty(Step(motion with { GameObjectId = 0x40000777 })), "TEA wrong actor");
                Arm();
                Check(Empty(Step(motion, idle with { GameObjectId = 0x40000777 })), "TEA ambiguity");
                Arm();
                Check(Empty(Step(motion with { BaseId = 0x2C9F })), "TEA cutscene actor");
                Arm();
                Check(!Empty(Step(still with { CurrentCastTime = .375f })) &&
                    Empty(Step(still)), "TEA rewind");
                Arm();
                Check(Empty(Step(still with { CastActionId = 18584 })) &&
                    Empty(Step(idle)) && Empty(Step(still)), "TEA Alpha is not an opening cue");
                Arm();
                conditions.Add(ConditionFlag.Unconscious);
                Check(Empty(Step(motion)), "TEA local death");
                conditions.Remove(ConditionFlag.Unconscious);
                Check(Empty(Step(still)), "TEA no post-death reuse");
                Arm();
                duty.RowId = 695;
                Check(Empty(Step(motion)), "TEA wrong duty");
                duty.RowId = 694;
                Check(Empty(Step(motion)), "TEA no post-duty reuse");
                Console.WriteLine("PASS: native TEA opening Motion/Stillness through sampler and raid panel.");
                Console.WriteLine("PASS: Xaiver native encounter observer through raid panel output, O4S and DMU.");
            }
            finally
            {
                world.Clear();
                world.LocalPlayer = null;
                Plugin.PartyList = [];
                client.IsPvP = client.IsLoggedIn = Plugin.Transitioning = Plugin.ViewingCutscene = false;
                duty.RowId = client.TerritoryType = 0;
                conditions.Clear();
                ImGui.Output.Clear();
            }
        }
    }
}
