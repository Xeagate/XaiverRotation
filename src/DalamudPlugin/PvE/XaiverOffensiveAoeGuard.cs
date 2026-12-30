using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace Xaiver.Dalamud;

internal static class XaiverOffensiveAoeGuard
{
    [ThreadStatic] private static Frame? current;
    [ThreadStatic] private static MonkRangedClaim? monkRanged;
    internal sealed record MonkRangedClaim(Frame? Frame, IPlayerCharacter Actor, IBattleNpc Target, bool AreaPermission);

    // Lifetime is one explicit far-Chakra selection and submission; no
    // ordinary AoE lane, timeline, rotation, or other row inherits permission.
    internal static MonkRangedScope BeginMonkRangedChakra(IPlayerCharacter actor, IBattleNpc target, bool areaPermission)
    {
        var previous = monkRanged;
        monkRanged = new(current, actor, target, areaPermission);
        return new(previous);
    }
    internal readonly struct MonkRangedScope(MonkRangedClaim? previous) : IDisposable
    {
        public void Dispose() => monkRanged = previous;
    }

    private static bool ScopedMonkRow(uint row) =>
        monkRanged is not null && XaiverMonkRangedChakra.IsRow(row);

    private static bool AllowScopedMonk(uint row, ulong target)
    {
        bool Reject(XaiverDecisionReason reason)
        {
            XaiverLiveDiagnostics.Candidate(reason, row);
            return false;
        }
        if (monkRanged is not { } claim || claim.Frame is null || claim.Frame != current ||
            claim.Frame.Target?.GameObjectId != target || claim.Target.GameObjectId != target)
            return Reject(XaiverDecisionReason.MonkRangedScopeMissing);
        if (!Plugin.MeleeQuickOptions(XaiverMonkRangedChakra.Job).Has(XaiverMeleeQuickOption.MonkRangedChakra))
            return Reject(XaiverDecisionReason.SkillDisabled);
        if (!XaiverMonkRangedChakraNative.ValidNow(claim.Actor, claim.Target, row)) return false;

        // A permitted 3-target attack uses the existing exact footprint,
        // never a new threshold. The explicit solo exception is restricted to
        // the already visible target and no possible additional victim.
        var origin = ToPlane(claim.Actor.Position);
        // Missing-flag evidence may retain only the exact selected solo Chakra
        // exception. It is never counted as an additional ordinary group target.
        var alternateSolo = XaiverVisibleRangedEngagement.Active &&
            !XaiverTargetSelector.CanContinueAuto(claim.Actor,claim.Target) &&
            XaiverVisibleRangedEngagement.RangedEngaged(claim.Actor,claim.Target);
        var potentialCount = 0;
        var engaged = new List<XaiverAoeEnemy>();
        var ids = new HashSet<ulong>();
        // Deliberately resample rather than reusing the frame's earlier AoE cache.
        // If a nearby unknown/unengaged NPC appears before submit, revoke the scope.
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc other || other.CurrentHp == 0) continue;
            if (!XaiverMonkRangedChakra.PotentialCollateral(origin, claim.Target.HitboxRadius,
                ToPlane(other.Position), other.HitboxRadius)) continue;
            if (alternateSolo && (other.GameObjectId != target || other.Address != claim.Target.Address))
                return Reject(XaiverDecisionReason.MonkRangedCollateral);
            if ((!XaiverTargetSelector.CanContinueAuto(claim.Actor, other) &&
                 !(alternateSolo && XaiverVisibleRangedEngagement.RangedEngaged(claim.Actor,other))) || other.GameObjectId == 0 ||
                !float.IsFinite(other.HitboxRadius) || other.HitboxRadius < 0 ||
                !float.IsFinite(other.Position.X) || !float.IsFinite(other.Position.Z))
                return Reject(XaiverDecisionReason.MonkRangedCollateral);
            if (!ids.Add(other.GameObjectId)) continue;
            engaged.Add(new(other.GameObjectId, ToPlane(other.Position), other.HitboxRadius));
            if (other.GameObjectId != target) potentialCount++;
        }
        if (!ids.Contains(target)) return Reject(XaiverDecisionReason.MonkRangedTargetUnconfirmed);
        var group = !alternateSolo && claim.AreaPermission && XaiverOffensiveAoePolicy.Allows(row, origin,
            ToPlane(claim.Target.Position), CollectionsMarshal.AsSpan(engaged));
        if (group || potentialCount == 0 && Plugin.TargetManager.Target?.GameObjectId == target) return true;
        return Reject(potentialCount == 0 ? XaiverDecisionReason.MonkRangedSelectionMissing : XaiverDecisionReason.MonkRangedCollateral);
    }

    internal static Scope Begin(IPlayerCharacter actor, IBattleNpc? target, bool paladinRotation = false, bool gunbreakerRotation = false, bool darkKnightRotation = false,
        bool machinistRotation = false, bool astrologianRotation = false, bool blackMageFlareBridge = false, bool smartAuto = false)
    {
        var previous = current;
        current = new Frame(actor, target, paladinRotation && actor.ClassJob.RowId == 19,
            gunbreakerRotation && actor.ClassJob.RowId == 37, darkKnightRotation && actor.ClassJob.RowId == 32,
            machinistRotation && actor.ClassJob.RowId == 31, astrologianRotation && actor.ClassJob.RowId == 33,
            blackMageFlareBridge && actor.ClassJob.RowId == 25,
            !Plugin.IsTraining && !Plugin.IsTeachingProbe && (smartAuto || previous?.SmartAuto == true));
        return new Scope(previous);
    }

    internal readonly struct Scope(Frame? previous) : IDisposable
    {
        public void Dispose() => current = previous;
    }

    internal static bool CandidateAllowed(uint row) =>
        ScopedMonkRow(row) ? AllowScopedMonk(row, monkRanged!.Target.GameObjectId) :
        current is not { } frame || (frame.SmartAuto ? frame.Allows(row, frame.CandidateAim(row, frame.Target))
            : frame.Allows(row, frame.Target));

    // Resolve the exact hostile row BEFORE native readiness. Never reinterpret an
    // explicit target, a self/ground action, a timeline target, or a manual-mode aim.
    internal static ulong ResolveTarget(uint row, ulong preferred) =>
        ScopedMonkRow(row) ? preferred :
        current is { SmartAuto: true } frame && frame.Target is { } target && target.GameObjectId == preferred
            ? frame.CandidateAim(row, target)?.GameObjectId ?? preferred : preferred;

    internal static bool TrySmartCount(uint row, ulong preferred, out int count)
    {
        count = 0;
        if (current is not { SmartAuto: true } frame || frame.Target is not { } target || target.GameObjectId != preferred)
            return false;
        frame.CandidateAim(row, target);
        return frame.TryCount(row, preferred, out count);
    }

    internal static bool SubmissionAllowed(uint row, ulong target) =>
        ScopedMonkRow(row) ? AllowScopedMonk(row, target) : OrdinarySubmissionAllowed(row, target);

    private static bool OrdinarySubmissionAllowed(uint row, ulong target)
    {
        if (current is not { } frame || XaiverOffensiveAoePolicy.Footprint(row) is not { } footprint) return true;
        // Candidate scoring is cached within the dispatch, but no cached victim
        // can authorize a final three-hit action after death, movement or lost engagement.
        // Re-observe only the already chosen native target; never retarget at submission.
        var aim = frame.Target?.GameObjectId == target ? frame.Target : Plugin.ObjectTable.SearchById(target) as IBattleNpc;
        if (footprint.Shape is not (XaiverAoeShape.SelfCircle or XaiverAoeShape.Unverified))
        {
            if (aim is null || aim.Address == 0 || Plugin.ObjectTable.SearchById(target) is not IBattleNpc freshAim ||
                freshAim.GameObjectId != target || freshAim.Address != aim.Address) return false;
            aim = freshAim;
        }
        return (!frame.SmartAuto || frame.Target?.GameObjectId == target || footprint.Shape is XaiverAoeShape.SelfCircle or XaiverAoeShape.Unverified ||
            XaiverNativeHostileRange.Allows(row, target)) && frame.Allows(row, aim, fresh: true);
    }

    internal static unsafe bool AreaRoute(uint job, byte level)
    {
        if (current is null || !Plugin.Condition[ConditionFlag.InCombat]) return false;
        // Do not enter a group lane merely because three nearby enemies exist. A
        // dedicated starter must be learned, enabled and match its actual footprint.
        var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        return XaiverOffensiveAoePolicy.AreaRoute(job, level, row =>
        {
            if (!sheet.TryGetRow(row, out var skill) || skill.IsPvP || skill.ClassJobLevel > level ||
                XaiverLocalActionRows.Key(skill) is null) return false;
            var unlock = skill.UnlockLink.RowId;
            if (unlock != 0 && (UIState.Instance() == null ||
                !UIState.Instance()->IsUnlockLinkUnlockedOrQuestCompleted(unlock))) return false;
            if (current is not { SmartAuto: true }) return Plugin.AllowsSkill(row) && CandidateAllowed(row);
            var manager = ActionManager.Instance();
            if (manager == null) return false;
            var adjusted = manager->GetAdjustedActionId(row);
            if (adjusted == 0 || XaiverOffensiveAoePolicy.Footprint(adjusted) is null ||
                !sheet.TryGetRow(adjusted, out var adjustedSkill) || adjustedSkill.IsPvP || adjustedSkill.ClassJobLevel > level ||
                XaiverLocalActionRows.Key(adjustedSkill) is null) return false;
            return Plugin.AllowsSkill(row, adjusted) && CandidateAllowed(adjusted);
        });
    }

    internal sealed class Frame(IPlayerCharacter actor, IBattleNpc? target, bool paladinRotation, bool gunbreakerRotation, bool darkKnightRotation,
        bool machinistRotation, bool astrologianRotation, bool blackMageFlareBridge, bool smartAuto)
    {
        internal IBattleNpc? Target => target;
        internal bool SmartAuto => smartAuto;
        private List<XaiverAoeEnemy>? enemies;
        private Dictionary<(uint Row, ulong Preferred), (IBattleNpc? Aim, int Count)>? aimCache;

        internal bool TryCount(uint row, ulong preferred, out int count)
        {
            count = 0;
            if (aimCache is null || !aimCache.TryGetValue((row, preferred), out var result)) return false;
            count = result.Count;
            return true;
        }

        internal IBattleNpc? CandidateAim(uint row, IBattleNpc? preferred)
        {
            // Mudra/TCJ result selection is committed to the sequence's original target.
            if (!smartAuto || preferred is null || row is 2266 or 2269 or 16491 or 18876 or 18879 ||
                XaiverOffensiveAoePolicy.Footprint(row) is not
                { Shape: XaiverAoeShape.TargetCircle or XaiverAoeShape.Line or XaiverAoeShape.Cone } ||
                !Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(row, out var action) ||
                action.IsPvP || !action.CanTargetHostile || action.TargetArea || action.ActionCategory.RowId is not (2 or 3 or 4)) return preferred;
            // AllowsSkill itself calls CandidateAllowed; never recurse into it here.
            // The ordinary caller still validates the adjusted row's skill switch and resources.
            aimCache ??= new();
            var key = (row, preferred.GameObjectId);
            if (aimCache.TryGetValue(key, out var cached)) return cached.Aim;
            EnsureEnemies();
            IBattleNpc? best = null;
            var bestCount = 0;
            var origin = ToPlane(actor.Position);
            foreach (var candidate in enemies!)
            {
                // Count every engaged hit first, then ask native range/LoS only for
                // candidates that can improve the current winner. No visible target writes.
                var count = XaiverOffensiveAoePolicy.CountSmartHits(row, origin, candidate.Center,
                    CollectionsMarshal.AsSpan(enemies));
                if (!XaiverOffensiveAoePolicy.PreferSmartAim(candidate.Id, count, best?.GameObjectId ?? 0,
                        bestCount, preferred.GameObjectId) ||
                    Plugin.ObjectTable.SearchById(candidate.Id) is not IBattleNpc aim ||
                    !XaiverTargetSelector.CanContinueAuto(actor, aim) || !XaiverNativeHostileRange.Allows(row, candidate.Id)) continue;
                best = aim;
                bestCount = count;
            }
            // No three-hit legal replacement: keep the original target; the ordinary
            // final footprint check can still reject this attack and use single-target.
            var result = (best ?? preferred, bestCount);
            aimCache[key] = result;
            return result.Item1;
        }

        private List<XaiverAoeEnemy> SampleEnemies()
        {
            var sampled = new List<XaiverAoeEnemy>();
            if (Plugin.Condition[ConditionFlag.InCombat])
            {
                var ids = new HashSet<ulong>();
                foreach (var obj in Plugin.ObjectTable)
                    if (obj is IBattleNpc enemy && XaiverTargetSelector.CanContinueAuto(actor, enemy) && ids.Add(enemy.GameObjectId))
                        sampled.Add(new XaiverAoeEnemy(enemy.GameObjectId, ToPlane(enemy.Position), enemy.HitboxRadius));
            }
            return sampled;
        }

        private void EnsureEnemies() => enemies ??= SampleEnemies();

        internal bool Allows(uint row, IBattleNpc? aim, bool fresh = false)
        {
            if (XaiverOffensiveAoePolicy.Footprint(row) is not { } footprint) return true;
            if (footprint.Shape is XaiverAoeShape.Unverified ||
                footprint.Shape is not XaiverAoeShape.SelfCircle &&
                (aim is null || !XaiverTargetSelector.CanContinueAuto(actor, aim))) return false;
            var cohort = fresh ? SampleEnemies() : enemies ??= SampleEnemies();
            if (fresh && footprint.Shape != XaiverAoeShape.SelfCircle &&
                !cohort.Exists(member => member.Id == aim!.GameObjectId)) return false;
            return XaiverOffensiveAoePolicy.Allows(row, ToPlane(actor.Position),
                aim != null ? ToPlane(aim.Position) : null, CollectionsMarshal.AsSpan(cohort), paladinRotation, gunbreakerRotation, darkKnightRotation,
                machinistRotation, astrologianRotation, blackMageFlareBridge);
        }
    }

    private static Vector2 ToPlane(Vector3 position) => new(position.X, position.Z);
}
