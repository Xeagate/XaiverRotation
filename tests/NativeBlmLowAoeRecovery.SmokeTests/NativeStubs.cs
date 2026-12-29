namespace FFXIVClientStructs.FFXIV.Client.Game;
public enum ActionType { Action=1 }
public unsafe struct ActionManager
{
    public bool ActionQueued,Active;
    public float AnimationLock;
    public uint BadForm,Status;
    public static int CastMs;
    public uint GetAdjustedActionId(uint row)=>row==BadForm?1u:row;
    public static int GetAdjustedCastTime(ActionType kind,uint row,bool applyProcs=true)=>CastMs;
    public bool IsRecastTimerActive(ActionType kind,uint row)=>Active;
    public uint GetActionStatus(ActionType kind,uint row,ulong target)=>Status;
}
