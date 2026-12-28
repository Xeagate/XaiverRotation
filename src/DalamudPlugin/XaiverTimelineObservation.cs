using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverTimelineObservation
{
    private static Dictionary<ulong, CastSample> last = new();
    private static Dictionary<ulong, CastSample> current = new();
    private static long nextPoll, nextTeaPrepullPoll, nextDsrPrepullPoll;
    private static readonly List<XaiverUcobActor> ucobActors = new(3);
    private static readonly List<XaiverUwuActor> uwuActors = new(8);
    private static readonly List<XaiverTeaActor> teaActors = new(6);
    private static readonly List<XaiverTopActor> topActors = new(12);
    private static readonly List<XaiverDsrActor> dsrActors = new(12);
    private static readonly List<XaiverFruActor> fruActors = new(8);
    private readonly record struct CastSample(uint Action, uint NpcNameId, float Time, bool Selected);

    internal static XaiverTimelineContext Context(bool requireAlive = true)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP ||
            Plugin.ObjectTable.LocalPlayer is not { } actor || (requireAlive && actor.CurrentHp == 0))
            return default;
        return new(actor.GameObjectId, actor.ClassJob.RowId, Plugin.ClientState.TerritoryType);
    }

    internal static void ResetCastSamples()
    {
        last.Clear();
        current.Clear();
        ucobActors.Clear();
        uwuActors.Clear();
        teaActors.Clear();
        dsrActors.Clear();
        topActors.Clear();
        fruActors.Clear();
        nextPoll = 0;
    }

    internal static void Update(XaiverTimelinePlayback playback, long now, bool isPlayerDead, bool ucobCutscene = false)
    {
        ucobCutscene &= Plugin.ClientState.IsLoggedIn && !Plugin.ClientState.IsPvP &&
            ((Plugin.ClientState.TerritoryType == XaiverUcobRaidPreview.Territory && playback.Plan?.IsUcobRaidPreview == true) ||
             (Plugin.ClientState.TerritoryType == XaiverTeaRaidPreview.Territory && (playback.Plan?.IsTeaRaidPreview == true || playback.Plan?.HasNativeTeaEventIntents == true)) ||
             (Plugin.ClientState.TerritoryType == XaiverFruRaidObserver.Territory && (playback.Plan?.IsFruRaidPreview == true || playback.Plan?.HasNativeFruEventIntents == true)) ||
             (Plugin.ClientState.TerritoryType == XaiverDsrRaidPreview.Territory && (playback.Plan?.IsDsrRaidPreview == true || playback.Plan?.HasNativeDsrEventIntents==true)));
        if (playback.IsArmed || playback.IsAutoFollowEnabled)
            playback.Observe(Context(requireAlive: false), Plugin.Condition[ConditionFlag.InCombat], now, isPlayerDead, ucobCutscene);
        if (!playback.InProgress || playback.Plan is not { } plan)
        {
            if(playback.IsArmed && playback.Plan?.HasNativeTeaEventIntents==true)
            {
                var unsafeState=Plugin.Condition[ConditionFlag.InCombat]||ucobCutscene||isPlayerDead||Plugin.Transitioning||Plugin.ViewingCutscene;
                if(unsafeState||now>=nextTeaPrepullPoll)
                {
                    nextTeaPrepullPoll=now+80;
                    if(!unsafeState)ReadTeaActors(0);
                    playback.ObserveTeaPrepull(unsafeState?Array.Empty<XaiverTeaActor>():teaActors,now,unsafeState);
                }
            }
            else nextTeaPrepullPoll=0;
            if(playback.IsArmed && playback.Plan?.HasNativeDsrEventIntents==true)
            {
                var unsafeState=Plugin.Condition[ConditionFlag.InCombat]||ucobCutscene||isPlayerDead||Plugin.Transitioning||Plugin.ViewingCutscene;
                if(unsafeState||now>=nextDsrPrepullPoll)
                {
                    nextDsrPrepullPoll=now+80;
                    if(!unsafeState)ReadDsrActors(0);
                    playback.ObserveDsrPrepull(unsafeState?Array.Empty<XaiverDsrActor>():dsrActors,now,unsafeState);
                }
            }
            else nextDsrPrepullPoll=0;
            ResetCastSamples();
            return;
        }
        if (now < nextPoll) return;
        nextPoll = now + 80;
        if (plan.IsUcobRaidPreview || plan.HasNativeUcobEventIntents)
        {
            ObserveUcobRaid(playback, ucobCutscene);
            if (plan.IsUcobRaidPreview || !playback.InProgress) return;
        }
        if (plan.IsUwuRaidPreview || plan.HasNativeUwuEventIntents)
        {
            ObserveUwuRaid(playback);
            if(plan.IsUwuRaidPreview || !playback.InProgress) return;
        }
        if (plan.IsTeaRaidPreview || plan.HasNativeTeaEventIntents)
        {
            ObserveTeaRaid(playback, ucobCutscene || plan.HasNativeTeaEventIntents&&(Plugin.Transitioning||Plugin.ViewingCutscene));
            return;
        }
        if (plan.IsDsrRaidPreview || plan.HasNativeDsrEventIntents)
        {
            ObserveDsrRaid(playback, ucobCutscene || plan.HasNativeDsrEventIntents&&(Plugin.Transitioning||Plugin.ViewingCutscene));
            return;
        }
        if (plan.IsFruRaidPreview || plan.HasNativeFruEventIntents)
        {
            ObserveFruRaid(playback, ucobCutscene);
            return;
        }
        if (plan.IsTopRaidPreview || plan.HasNativeTopEventIntents)
        {
            ObserveTopRaid(playback);
            if(plan.IsTopRaidPreview || !playback.InProgress) return;
        }
        var target = Plugin.TargetManager.Target as IBattleNpc;
        var selected = target is { IsCasting: true } && plan.WatchesCast(target.NameId, target.CastActionId, selected: true) &&
            XaiverPveTarget.IsAttackable(target);
        if (selected) ObserveCast(target!, true, playback, now);

        // Without an explicit pair of NPC name row and action row, do not inspect
        // other objects. Across target changes only this read-only, positive-hostility
        // path applies; friendly, unknown, and dead entities do not synthesize events.
        if (plan.WatchedNpcCasts.Count != 0)
            foreach (var obj in Plugin.ObjectTable)
            {
                if (obj is not IBattleNpc { IsCasting: true, CurrentHp: > 0, GameObjectId: not 0 } npc ||
                    (selected && target!.GameObjectId == npc.GameObjectId) ||
                    !plan.WatchedNpcCasts.Contains((npc.NameId, npc.CastActionId)))
                    continue;
                var flags = npc.StatusFlags;
                if ((flags & StatusFlags.Hostile) == 0 ||
                    (flags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
                    continue;
                ObserveCast(npc, false, playback, now);
            }
        (last, current) = (current, last);
        current.Clear();
        playback.Process();
    }

    private static void ObserveUcobRaid(XaiverTimelinePlayback playback, bool cutscene)
    {
        ucobActors.Clear();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { GameObjectId: not 0 } npc || !XaiverUcobRaidPreview.ObservesActor(npc.BaseId))
                continue;
            var flags = npc.StatusFlags;
            if ((flags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
                continue;
            var castTime = npc.IsCasting ? npc.CurrentCastTime : -1;
            var observable = npc.IsCasting && float.IsFinite(castTime) && castTime is >= 0 and <= 60 &&
                (playback.Plan?.HasNativeUcobEventIntents != true ||
                 npc.CastActionType == (byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action);
            ucobActors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsTargetable, npc.IsDead,
                observable ? npc.CastActionId : 0, observable ? playback.Elapsed - (long)(castTime * 1000) : -1,
                NativeCastTarget: observable && npc.CastActionType == (byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action
                    ? npc.CastTargetObjectId : 0,
                NativeCastLength: observable && float.IsFinite(npc.TotalCastTime) && npc.TotalCastTime is > 0 and <= 60
                    ? (long)(npc.TotalCastTime * 1000) : 0,
                NativeActionCast: observable && npc.CastActionType == (byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action,
                DamageObservation: ObserveUcobDamageGate(npc)));
        }
        bool downForCount = false;
        if (Plugin.ObjectTable.LocalPlayer is { } player)
            foreach (var status in player.StatusList)
                if (status.StatusId == 783)
                {
                    downForCount = true;
                    break;
                }
        playback.ObserveUcobRaid(ucobActors, downForCount, cutscene);
    }

    // A known-immune target is not the same as a nonselectable actor. This
    // projection is only for the UCoB P3 display and cannot suppress any action.
    private static XaiverNativeDamageObservation ObserveUcobDamageGate(IBattleNpc npc)
    {
        if(npc.BaseId!=XaiverUcobRaidPreview.Bahamut||npc.IsDead||npc.CurrentHp==0)
            return XaiverNativeDamageObservation.Unknown;
        if(!npc.IsTargetable)return XaiverNativeDamageObservation.Untargetable;
        if(!XaiverPveTarget.IsAttackable(npc))return XaiverNativeDamageObservation.Unknown;
        return XaiverPveTarget.HasConfirmedInvulnerability(npc)
            ?XaiverNativeDamageObservation.ConfirmedImmune:XaiverNativeDamageObservation.Eligible;
    }

    private static void ObserveUwuRaid(XaiverTimelinePlayback playback)
    {
        uwuActors.Clear();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { GameObjectId: not 0 } npc || !XaiverUwuRaidPreview.ObservesActor(npc.BaseId))
                continue;
            if ((npc.StatusFlags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
                continue;
            var castTime = npc.IsCasting ? npc.CurrentCastTime : -1;
            var observed = npc.IsCasting && npc.CastActionType == (byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action &&
                float.IsFinite(castTime) && castTime is >= 0 and <= 60;
            uwuActors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsTargetable, npc.IsDead, npc.CurrentHp,
                observed ? npc.CastActionId : 0, observed ? playback.Elapsed - (long)(castTime * 1000) : -1,
                NativeCastLength: observed && float.IsFinite(npc.TotalCastTime) && npc.TotalCastTime is > 0 and <= 60
                    ? (long)(npc.TotalCastTime * 1000) : 0,
                NativeCastTarget: observed ? npc.CastTargetObjectId : 0));
        }
        playback.ObserveUwuRaid(uwuActors);
    }

    private static void ObserveTeaRaid(XaiverTimelinePlayback playback, bool cutscene)
    {
        ReadTeaActors(playback.Elapsed);
        playback.ObserveTeaRaid(teaActors, cutscene);
    }

    // Same object-table sampler for both normal preview and the explicit TEA
    // pre-pull witness; the latter has no runtime elapsed clock yet.
    private static void ReadTeaActors(long elapsed)
    {
        teaActors.Clear();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { GameObjectId: not 0 } npc || !XaiverTeaRaidPreview.ObservesActor(npc.BaseId))
                continue;
            var flags = npc.StatusFlags;
            if ((flags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
                continue;
            var castTime = npc.IsCasting ? npc.CurrentCastTime : -1;
            var observed = npc.IsCasting && float.IsFinite(castTime) && castTime is >= 0 and <= 60;
            var typedLength=observed && npc.CastActionType==(byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action &&
                !npc.IsCastInterruptible && float.IsFinite(npc.TotalCastTime) && npc.TotalCastTime>castTime && npc.TotalCastTime<=60
                ? (long)(npc.TotalCastTime*1000) : 0L;
            teaActors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsTargetable, npc.IsDead, npc.CurrentHp, npc.MaxHp,
                npc.IsCasting, observed ? npc.CastActionId : 0, observed ? elapsed - (long)(castTime * 1000) : -1,
                NativeCombat:(flags&StatusFlags.InCombat)!=0,NativeCastLength:typedLength,NativeCastTarget:npc.CastTargetObjectId,
                NativeSampleValid:(flags&StatusFlags.Hostile)!=0&&(!npc.IsCasting||observed&&typedLength>0)));
        }
    }

    private static void ObserveDsrRaid(XaiverTimelinePlayback playback, bool cutscene)
    {
        ReadDsrActors(playback.Elapsed);
        playback.ObserveDsrRaid(dsrActors,cutscene);
    }

    private static void ReadDsrActors(long elapsed)
    {
        dsrActors.Clear();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { GameObjectId: not 0 } npc ||
                !XaiverDsrRaidPreview.ObservesActor(npc.BaseId) ||
                (npc.StatusFlags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
                continue;
            var castTime = npc.IsCasting && !npc.IsDead ? npc.CurrentCastTime : -1;
            var observed = float.IsFinite(castTime) && castTime is >= 0 and <= 60;
            var flags=npc.StatusFlags;
            var typedLength=observed && npc.CastActionType==(byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action &&
                !npc.IsCastInterruptible && float.IsFinite(npc.TotalCastTime) && npc.TotalCastTime>castTime && npc.TotalCastTime<=60
                ? (long)(npc.TotalCastTime*1000) : 0L;
            dsrActors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsDead, observed ? npc.CastActionId : 0,
                observed ? elapsed - (long)(castTime * 1000) : -1,
                Targetable: npc.IsTargetable, NativeSnapshot: true, Hp:npc.CurrentHp,MaxHp:npc.MaxHp,IsCasting:npc.IsCasting,
                NativeCombat:(flags&StatusFlags.InCombat)!=0,NativeCastLength:typedLength,NativeCastTarget:npc.CastTargetObjectId,
                NativeSampleValid:(flags&StatusFlags.Hostile)!=0&&(!npc.IsCasting||observed&&typedLength>0)));
        }
    }

    private static void ObserveFruRaid(XaiverTimelinePlayback playback, bool cutscene)
    {
        fruActors.Clear();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { GameObjectId: not 0 } npc || !XaiverFruRaidObserver.ObservesActor(npc.BaseId))
                continue;
            if ((npc.StatusFlags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
                continue;
            var castTime = npc.IsCasting ? npc.CurrentCastTime : -1;
            var observed = npc.IsCasting && float.IsFinite(castTime) && castTime is >= 0 and <= 60;
            var typedLength=observed && npc.CastActionType==(byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action &&
                !npc.IsCastInterruptible && float.IsFinite(npc.TotalCastTime) && npc.TotalCastTime>castTime && npc.TotalCastTime<=60
                ? (long)(npc.TotalCastTime*1000) : 0L;
            fruActors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsTargetable, npc.IsDead,
                observed ? npc.CastActionId : 0, observed ? playback.Elapsed - (long)(castTime * 1000) : -1,
                Hp:npc.CurrentHp,NativeCastLength:typedLength,NativeCastTarget:npc.CastTargetObjectId,
                NativeSampleValid:!npc.IsCasting||observed&&typedLength>0));
        }
        playback.ObserveFruRaid(fruActors, cutscene);
    }

    private static void ObserveTopRaid(XaiverTimelinePlayback playback)
    {
        topActors.Clear();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { GameObjectId: not 0 } npc || !XaiverTopLiveObservation.ObservesActor(npc.BaseId))
                continue;
            if ((npc.StatusFlags & (StatusFlags.PartyMember | StatusFlags.AllianceMember | StatusFlags.Friend)) != 0)
                continue;
            var castTime = npc.IsCasting && !npc.IsDead ? npc.CurrentCastTime : -1;
            var observed = float.IsFinite(castTime) && castTime is >= 0 and <= 60;
            var native=observed && npc.CastActionType==(byte)FFXIVClientStructs.FFXIV.Client.Game.ActionType.Action && float.IsFinite(npc.TotalCastTime) && npc.TotalCastTime>0;
            topActors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsTargetable,
                observed ? npc.CastActionId : 0, observed ? playback.Elapsed - (long)(castTime * 1000) : -1,
                Dead: npc.IsDead,NativeCastLength:native?(long)(npc.TotalCastTime*1000):0,NativeCastTarget:native?npc.CastTargetObjectId:0,Hp:npc.CurrentHp));
        }
        playback.ObserveTopRaid(topActors);
    }

    private static void ObserveCast(IBattleNpc npc, bool selected, XaiverTimelinePlayback playback, long now)
    {
        var caster = npc.GameObjectId;
        var time = npc.CurrentCastTime;
        if (caster == 0 || !float.IsFinite(time) || time < 0) return;
        var sample = new CastSample(npc.CastActionId, npc.NameId, time, selected);
        if (!last.TryGetValue(caster, out var previous) || sample.Action != previous.Action ||
            sample.NpcNameId != previous.NpcNameId || time + .15f < previous.Time || (selected && !previous.Selected))
            playback.RecordCast(sample.Action, now - (long)(Math.Min(time, 60f) * 1_000), caster, sample.NpcNameId, selected);
        current[caster] = sample;
    }
}
