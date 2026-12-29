using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

// A separate instance for each existing sender; switching paths cannot reuse old proof.
internal sealed class XaiverDrkSaltNative
{
    private readonly XaiverDrkSaltStability stability = new();
    internal void Reset() => stability.Reset();
    internal bool Observe(IPlayerCharacter? actor, IBattleNpc? requested, long now)
    {
        if (actor is not { CurrentHp: > 0 } || actor.ClassJob.RowId != 32 ||
            !Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.Transitioning || Plugin.ViewingCutscene || Plugin.IsTraining || Plugin.IsTeachingProbe ||
            !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            actor.Address == 0 || Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } local ||
            local.GameObjectId != actor.GameObjectId || local.Address != actor.Address ||
            requested is null || requested.Address == 0 ||
            Plugin.TargetManager.Target?.GameObjectId != requested.GameObjectId ||
            Plugin.ObjectTable.SearchById(requested.GameObjectId) is not IBattleNpc enemy ||
            enemy.Address != requested.Address || !XaiverPveTarget.CanDamage(enemy))
        { Reset(); return false; }

        bool settled = stability.Observe(new(actor.GameObjectId, Plugin.ClientState.TerritoryType,
            enemy.GameObjectId, (long)enemy.Address, enemy.Position, true), now);
        return settled && XaiverDrkSaltStability.InFieldRange(actor.Position, enemy.Position, enemy.HitboxRadius);
    }
}
