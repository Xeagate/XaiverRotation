namespace FFXIVClientStructs.FFXIV.Client.Game;
public enum ActionType { Action=1 }
public unsafe struct ActionManager
{
    public int DrillCurrent, BioCurrent, Max, DrillGroup, BioGroup, Shared, FormMismatch, MissingGroup;
    public int GetRecastGroup(int type,uint row) => row == 16498 ? DrillGroup : row == 16499 ? BioGroup : Shared;
    public int GetAdditionalRecastGroup(ActionType type,uint row) => Shared;
    public uint GetAdjustedActionId(uint row) => FormMismatch == row ? 1u : row;
    public int GetCurrentCharges(uint row) => row==16498?DrillCurrent:BioCurrent;
    public int* GetRecastGroupDetail(int group) => MissingGroup==group?null:(int*)1;
    public static int OverrideMax;
    public static uint GetMaxCharges(uint row,uint level) => (uint)(OverrideMax<0?(level>=94?2:1):OverrideMax);
}
