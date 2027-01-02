using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Read-only target selection; never changes the game's selected target.</summary>
internal static class XaiverTargetSelector
{
    internal static IBattleNpc? Select(IPlayerCharacter actor, XaiverTargetPriority priority, ulong previousTarget,
        bool dragonLine = false, bool area = false)
    {
        if (priority == XaiverTargetPriority.Manual)
            return Plugin.TargetManager.Target is IBattleNpc current &&
                   (previousTarget == 0 || current.GameObjectId == previousTarget || IsFighting(current)) &&
                   XaiverPveTarget.CanDamage(current) ? current : null;
        if (!Enum.IsDefined(priority))
            return null;

        var engagedTargets = new HashSet<ulong> { actor.GameObjectId };
        for (var i = 0; i < Plugin.PartyList.Length; i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0, Address: not 0, IsDead: false } member &&
                !XaiverTargetRanking.IsNoTarget(member.GameObjectId))
                engagedTargets.Add(member.GameObjectId);

        IBattleNpc? best = null;
        XaiverTargetSample bestSample = default;
        var ordinaryRange = EffectiveRange(actor);
        var hasMeleeAreaBand = area && XaiverMeleeUptime.RangedAnchor(actor.ClassJob.RowId) > 0;
        var maximumRange = MaximumRange(actor);
        var bestRangeBand = int.MaxValue;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { IsTargetable: true, CurrentHp: > 0 } enemy ||
                !IsFighting(enemy) || !engagedTargets.Contains(enemy.TargetObjectId))
                continue;
            var distance = Vector3.Distance(actor.Position, enemy.Position);
            if (!float.IsFinite(distance) || !float.IsFinite(enemy.HitboxRadius))
                continue;
            var toHitbox = Math.Max(0, distance - Math.Max(0, enemy.HitboxRadius));
            var sample = new XaiverTargetSample(enemy.GameObjectId, enemy.CurrentHp, enemy.MaxHp);
            var rangeBand = XaiverTargetRanking.RangeBand(toHitbox, ordinaryRange, hasMeleeAreaBand, dragonLine);
            var comparisonSample = rangeBand < bestRangeBand ? default : bestSample;
            if (toHitbox > maximumRange || rangeBand > bestRangeBand ||
                !XaiverTargetRanking.AllowsAutoCandidate(true, true, toHitbox) ||
                !XaiverTargetRanking.Prefers(priority, sample, comparisonSample, previousTarget) ||
                !XaiverPveTarget.CanDamage(enemy))
                continue;
            best = enemy;
            bestSample = sample;
            bestRangeBand = rangeBand;
        }
        // An explicitly selected striking dummy may not face or target any player.
        // Never scan for additional dummies and never treat a non-engaged target as engaged.
        if (best is null && Plugin.TargetManager.Target is IBattleNpc selected &&
            IsSelectedEngagedDummy(selected) && CanContinueAuto(actor, selected))
            return selected;
        return best;
    }

    internal static bool CanContinueAuto(IPlayerCharacter actor, IBattleNpc enemy)
    {
        if (!EligibleHostileInRange(actor, enemy)) return false;
        var attacked = enemy.TargetObjectId;
        if (XaiverTargetRanking.IsNoTarget(attacked)) return IsSelectedEngagedDummy(enemy);
        if (attacked == actor.GameObjectId) return true;
        for (var i = 0; i < Math.Min(Plugin.PartyList.Length, 8); i++)
            if (Plugin.PartyList[i]?.GameObject is IPlayerCharacter { CurrentHp: > 0, Address: not 0, IsDead: false } ally &&
                !XaiverTargetRanking.IsNoTarget(ally.GameObjectId) && ally.GameObjectId == attacked)
                return true;
        return false;
    }

    // Continuity is NOT a general engaged-candidate grant. Only the already
    // running session's same, previously eligible visible selection may retain
    // its target while the enemy's native target field is absent or points to a
    // verified living alliance member outside the local party. Do not use
    // this for new scanning, additional AoE hits or independent interrupts.
    internal static bool CanKeepObservedVisible(IPlayerCharacter actor, IBattleNpc enemy,
        ulong previouslyEligible, ulong activeSessionTarget)
    {
        var id = enemy.GameObjectId;
        return id != 0 && previouslyEligible == id && activeSessionTarget == id &&
            Plugin.Condition[ConditionFlag.InCombat] && !Plugin.ClientState.IsPvP && actor.CurrentHp > 0 &&
            Plugin.TargetManager.Target?.GameObjectId == id && EligibleHostileInRange(actor, enemy) &&
            (XaiverTargetRanking.IsNoTarget(enemy.TargetObjectId) || IsVerifiedAllianceMember(enemy.TargetObjectId));
    }

    // Dalamud's regular party collection is only the local group. A separate
    // alliance roster may establish continuity, but only with live matching
    // identity, territory and status. Never admit an unverified positive ID.
    private static bool IsVerifiedAllianceMember(ulong attacked)
    {
        if (XaiverTargetRanking.IsNoTarget(attacked) ||
            !(Plugin.Condition[ConditionFlag.BoundByDuty] || Plugin.Condition[ConditionFlag.BoundByDuty56] ||
                Plugin.Condition[ConditionFlag.BoundByDuty95]) ||
            Plugin.PartyList.GroupManagerAddress == 0 || !Plugin.PartyList.IsAlliance ||
            Plugin.ClientState.TerritoryType == 0 ||
            Plugin.ObjectTable.SearchById(attacked) is not IPlayerCharacter
                { CurrentHp: > 0, IsDead: false, EntityId: not 0 } ally ||
            ally.GameObjectId != attacked ||
            (ally.StatusFlags & (StatusFlags.AllianceMember | StatusFlags.Hostile)) != StatusFlags.AllianceMember)
            return false;
        var matches = 0;
        // API15 PartyList.AllianceLength = 20; unused slots have no identity.
        for (var i = 0; i < 20; i++)
        {
            var address = Plugin.PartyList.GetAllianceMemberAddress(i);
            if (address == 0 || Plugin.PartyList.CreateAllianceMemberReference(address) is not { } member ||
                member.EntityId != ally.EntityId) continue;
            if (++matches != 1 || member.ContentId == 0 || member.CurrentHP == 0 ||
                member.Territory.RowId != Plugin.ClientState.TerritoryType ||
                member.GameObject is not IPlayerCharacter { CurrentHp: > 0, IsDead: false } observed ||
                observed.GameObjectId != attacked || observed.EntityId != ally.EntityId)
                return false;
        }
        return matches == 1;
    }

    // No additional scanned enemy or extra AoE/interrupt target is authorized.
    // This is only the ordinary controller's one retained native loss receipt.
    internal static bool CanRecoverNativeReturn(IPlayerCharacter actor, IBattleNpc enemy,
        ulong temporaryUnavailableReceipt, ulong activeSessionTarget)
    {
        var id = enemy.GameObjectId;
        return id != 0 && temporaryUnavailableReceipt == id && activeSessionTarget == id &&
            Plugin.Condition[ConditionFlag.InCombat] && !Plugin.ClientState.IsPvP && actor.CurrentHp > 0 &&
            XaiverTargetRanking.IsNoTarget(Plugin.TargetManager.Target?.GameObjectId ?? 0) && XaiverTargetRanking.IsNoTarget(enemy.TargetObjectId) &&
            EligibleHostileInRange(actor, enemy);
    }

    private static bool EligibleHostileInRange(IPlayerCharacter actor, IBattleNpc enemy)
    {
        if (!IsFighting(enemy) || !XaiverPveTarget.CanDamage(enemy)) return false;
        var separation = Vector3.Distance(actor.Position, enemy.Position);
        var maximumRange = MaximumRange(actor);
        return float.IsFinite(separation) && float.IsFinite(enemy.HitboxRadius) &&
            Math.Max(0, separation - Math.Max(0, enemy.HitboxRadius)) <= maximumRange;
    }

    // Call only for a previously observed eligible *visible* enemy instance.
    // A manually cleared live NPC, unknown geometry, temporary loss of aggro
    // evidence or an invulnerability status alone does not authorize a UI retarget.
    internal static XaiverAutoTargetLoss ObserveSelectionLoss(IPlayerCharacter actor, ulong previouslyEligible, ulong currentSelection)
    {
        if (XaiverTargetRanking.IsNoTarget(currentSelection)) currentSelection = 0;
        if (XaiverTargetRanking.IsNoTarget(previouslyEligible) || (currentSelection != 0 && currentSelection != previouslyEligible))
            return XaiverAutoTargetLoss.None;
        var previous = Plugin.ObjectTable.SearchById(previouslyEligible);
        if (previous is null) return XaiverAutoTargetLoss.NativeUnavailable;
        if (previous is not IBattleNpc enemy || enemy.GameObjectId != previouslyEligible)
            return XaiverAutoTargetLoss.None;
        if (enemy.CurrentHp == 0 && enemy.MaxHp > 0)
            return XaiverAutoTargetLoss.NativeUnavailable;
        if (!enemy.IsTargetable)
            return enemy.CurrentHp > 0 ? XaiverAutoTargetLoss.NativeUntargetableAlive : XaiverAutoTargetLoss.NativeUnavailable;
        // Range loss justifies a replacement only while that old target is
        // still visibly selected; a deliberate clear of a live distant enemy wins.
        if (currentSelection != previouslyEligible)
            return XaiverAutoTargetLoss.None;
        var separation = Vector3.Distance(actor.Position, enemy.Position);
        var maximumRange = MaximumRange(actor);
        return float.IsFinite(separation) && float.IsFinite(enemy.HitboxRadius) &&
            Math.Max(0, separation - Math.Max(0, enemy.HitboxRadius)) > maximumRange
            ? XaiverAutoTargetLoss.Range : XaiverAutoTargetLoss.None;
    }

    private static float MaximumRange(IPlayerCharacter actor) => actor.ClassJob.RowId switch
    {
        19 => 25,           // Holy Spirit / Shield Lob
        21 or 32 or 37 => 20, // Tomahawk / Unmend / Lightning Shot
        var job when XaiverMeleeUptime.RangedAnchor(job) > 0 => XaiverMeleeUptime.RangedAnchor(job),
        _ => EffectiveRange(actor)
    };

    private static float EffectiveRange(IPlayerCharacter actor) =>
        XaiverMeleeUptime.RangedAnchor(actor.ClassJob.RowId) > 0
            ? XaiverMeleeUptime.MeleeReach
            : XaiverRoleLab.Find(actor.ClassJob.RowId).Role is "Melee" or "Tank" ? 5 : 25;

    private static bool IsSelectedEngagedDummy(IBattleNpc npc) =>
        XaiverTargetRanking.AllowsEngagedDummy(Plugin.Condition[ConditionFlag.InCombat] && !Plugin.ClientState.IsPvP,
            Plugin.TargetManager.Target?.GameObjectId == npc.GameObjectId,
            IsFighting(npc), npc.NameId, npc.TargetObjectId);

    private static bool IsFighting(IBattleNpc npc) => (npc.StatusFlags & StatusFlags.InCombat) != 0;
}
