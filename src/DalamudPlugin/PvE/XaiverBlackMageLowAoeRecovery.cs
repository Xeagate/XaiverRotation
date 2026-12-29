using System;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace Xaiver.Dalamud;

/// <summary>Scoped, native-confirmed low-level recovery only; never sends an action.</summary>
internal sealed class XaiverBlackMageLowAoeRecovery
{
    internal const uint Transpose = 149, Manafont = 158, Blizzard = 142, BlizzardII = 25793;
    internal enum Decision { Existing, Hold, UseTranspose, UseManafont }
    internal readonly record struct Scope(ulong Actor,uint Territory,uint Duty,uint Level);
    private Scope scope;
    private long pendingUntil, rejectedTransposeUntil, rejectedManafontUntil;
    private uint pendingRow;
    internal void Reset(){scope=default;pendingUntil=rejectedTransposeUntil=rejectedManafontUntil=0;pendingRow=0;}

    internal static bool Starved(uint level, bool area, bool inCombat, bool downtime,
        bool astral, bool umbral, int mp) =>
        level is >=18 and <35 && area && inCombat && !downtime && astral && !umbral && mp is >=0 and <800;

    internal Decision Decide(Scope context,long now,bool starved,bool idle,bool weave,bool queue,
        bool manafontPending,bool manafontReady,bool transposeReady)
    {
        if(!starved || context.Actor is 0 or 0xE0000000 || context.Territory==0 || context.Level is <18 or >=35 || now<0)
        {Reset();return Decision.Existing;}
        if(scope!=context){Reset();scope=context;}
        if(manafontPending || (pendingRow!=0 && now<pendingUntil))return Decision.Hold;
        if(pendingRow!=0){pendingRow=0;pendingUntil=0;}
        if(manafontReady && now>=rejectedManafontUntil)
            return queue || !idle&&!weave ? Decision.Hold : Decision.UseManafont;
        if(transposeReady && now>=rejectedTransposeUntil)
            return queue || !idle&&!weave ? Decision.Hold : Decision.UseTranspose;
        return Decision.Existing;
    }

    internal void Accepted(Scope context,uint row,long now,int castMs)
    {
        if(scope!=context || now<0 || castMs is <0 or >4000 ||
            row is not (Transpose or Manafont or Blizzard or BlizzardII))return;
        if(row is Transpose or Manafont && castMs!=0)return;
        pendingRow=row;
        // Blizzard can be queued just before its public cooldown. Keep the
        // actual cast length plus a bounded allowance for GCD handoff/gauge update.
        pendingUntil=now+(row==Manafont?600:row==Transpose?1200:castMs+1700);
    }

    internal void Rejected(Scope context,uint row,long now)
    {
        if(scope!=context || now<0)return;
        if(row==Transpose)rejectedTransposeUntil=now+500;
        if(row==Manafont)rejectedManafontUntil=now+500;
    }

    internal static unsafe bool NativeReady(ActionManager* manager,uint row,uint level,ulong target,
        bool exactEnabledAndUnlocked)
    {
        if(manager==null || target!=0xE0000000 || !exactEnabledAndUnlocked || level is <18 or >=35 ||
            row is not (Transpose or Manafont) || row==Manafont && level<30 ||
            manager->ActionQueued || !float.IsFinite(manager->AnimationLock) || manager->AnimationLock!=0 ||
            manager->GetAdjustedActionId(row)!=row ||
            ActionManager.GetAdjustedCastTime(ActionType.Action,row,applyProcs:true)!=0 ||
            manager->IsRecastTimerActive(ActionType.Action,row))return false;
        return manager->GetActionStatus(ActionType.Action,row,target)==0;
    }
}
