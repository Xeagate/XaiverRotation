using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Draws the on-demand result; never sends movement or action input.</summary>
internal sealed class XaiverDummyTerrainPreview
{
    private XaiverDummyRoutePlanner.Route? route;
    private XaiverPositionalRouteProgress? progress;
    private (XaiverPositionalRouteScope Scope, Vector3 Target, float Rotation, long At)? snapshot;
    private string? result;

    internal void Reset() { snapshot = null; route = null; progress = null; result = null; }

    internal void Draw()
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning || Plugin.ViewingCutscene ||
            Plugin.Condition[ConditionFlag.Mounted] || Plugin.Condition[ConditionFlag.InFlight] ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor ||
            !XaiverManualPositionalPreview.IsMelee(actor.ClassJob.RowId) ||
            Plugin.TargetManager.Target is not IBattleNpc { NameId: 541, IsTargetable: true, CurrentHp: > 0 } dummy)
        {
            Reset();
            return;
        }

        var now = Environment.TickCount64;
        var player = actor.Position;
        var target = dummy.Position;
        var heading = dummy.Rotation;
        var scope = new XaiverPositionalRouteScope(Plugin.ClientState.TerritoryType, actor.GameObjectId, dummy.GameObjectId);
        if (snapshot is { } old &&
            (old.Scope != scope ||
             Vector3.DistanceSquared(old.Target, target) is not <= .025f ||
             MathF.Abs(old.Rotation - heading) is not <= .05f || now - old.At > 6_000))
            Reset();

        if (progress is { } tracking)
        {
            var state = tracking.Observe(scope, player, now, safe: true);
            if (state != XaiverPositionalRouteState.Following)
            {
                route = null;
                progress = null;
                result = state == XaiverPositionalRouteState.Arrived ? "已到達預覽路線終點。" : "已偏離預覽路線，請重新預覽。";
            }
        }

        ImGui.TextUnformatted("Xaiver 木人路線預覽");
        if (ImGui.SmallButton("預覽側面路線")) Plan(XaiverPositionalNeed.Flank);
        ImGui.SameLine();
        if (ImGui.SmallButton("預覽背面路線")) Plan(XaiverPositionalNeed.Rear);
        ImGui.TextWrapped("只檢查短距離地形，不判定副本機制，也不會自動移動。");
        if (result is not null) ImGui.TextWrapped(result);
        if (route is { } sample)
        {
            var draw = ImGui.GetBackgroundDrawList();
            var previous = player + new Vector3(0, .12f, 0);
            for (var i = progress?.Next ?? 0; i < sample.Points.Length; i++)
            {
                var next = sample.Points[i] + new Vector3(0, .12f, 0);
                if (Plugin.GameGui.WorldToScreen(previous, out var a) && Plugin.GameGui.WorldToScreen(next, out var b))
                    draw.AddLine(a, b, ImGui.GetColorU32(new Vector4(.2f, .86f, 1f, .9f)), 2.5f);
                previous = next;
            }
        }

        void Plan(XaiverPositionalNeed need)
        {
            snapshot = (scope, target, heading, now);
            route = TryPlan(player, target, heading, dummy.HitboxRadius, need);
            progress = route is { } planned && planned.Points.Length > 0 ? new(scope, player, planned.Points, now) : null;
            result = route is not { } found ? "沒有找到通過地形檢查的短路線。" :
                found.Points.Length == 0 ? "目前已在這個身位。" :
                $"找到地形候選路線：{found.Length:F1} yalms，{found.Points.Length} 個路點。";
        }
    }

    private static unsafe XaiverDummyRoutePlanner.Route? TryPlan(Vector3 player, Vector3 target, float rotation,
        float radius, XaiverPositionalNeed need)
    {
        var framework = Framework.Instance();
        if (framework == null || framework->BGCollisionModule == null) return null;
        try
        {
            return XaiverDummyRoutePlanner.Plan(player, target, rotation, radius, need, Ground, Clear);
        }
        catch { return null; }
    }

    private static Vector3? Ground(Vector3 point)
    {
        var origin = point + new Vector3(0, .60f, 0);
        if (!BGCollisionModule.RaycastMaterialFilter(origin, -Vector3.UnitY, out var hit, 1.25f) ||
            !float.IsFinite(hit.Point.Y) || !(hit.Normal.Y >= .7f))
            return null;
        return new Vector3(point.X, hit.Point.Y, point.Z);
    }

    private static bool Clear(Vector3 a, Vector3 b)
    {
        var middle = Vector3.Lerp(a, b, .5f);
        if (Ground(middle) is not { } floor || MathF.Abs(floor.Y - middle.Y) > .20f) return false;
        var delta = b - a;
        var length = delta.Length();
        if (!float.IsFinite(length) || length <= .01f || length > .75f) return false;
        var cross = new Vector3(delta.Z, 0, -delta.X);
        if (cross.LengthSquared() <= .0001f) return false;
        cross = Vector3.Normalize(cross) * .2f;
        return Trace(-cross, .25f) && Trace(Vector3.Zero, .65f) && Trace(cross, .25f);
        bool Trace(Vector3 side, float height) =>
            !BGCollisionModule.RaycastMaterialFilter(a + side + new Vector3(0, height, 0), delta / length, out _, length);
    }
}
