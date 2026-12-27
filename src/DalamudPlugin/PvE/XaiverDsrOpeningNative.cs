using System.Linq;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using XaiverRotation.Engine;
namespace Xaiver.Dalamud;

/// <summary>DSR specific paired actor proof refreshed at dispatch. Other typed scopes unchanged.</summary>
internal static class XaiverDsrOpeningNative
{
    internal static bool StillValid(XaiverUcobGigaflareLease lease)
    {
        if(lease.Territory!=968)return true;
        if(lease.Companion==0||lease.Companion==lease.Boss)return false;
        var rows=Plugin.ObjectTable.OfType<IBattleNpc>().Where(n=>XaiverDsrRaidPreview.ObservesActor(n.BaseId)).ToArray();
        var g=rows.Where(n=>n.BaseId==XaiverDsrRaidPreview.Grinnaux).Take(2).ToArray();
        var c=rows.Where(n=>n.BaseId==XaiverDsrRaidPreview.Charibert).Take(2).ToArray();
        return g.Length==1&&g[0].GameObjectId==lease.Companion&&g[0].CurrentHp>1&&!g[0].IsDead&&
            XaiverPveTarget.IsAttackable(g[0])&&(g[0].StatusFlags&StatusFlags.InCombat)!=0&&!g[0].IsCasting&&
            c.Length<=1&&c.All(n=>!n.IsTargetable&&!n.IsCasting&&n.GameObjectId!=0&&n.GameObjectId!=lease.Boss&&n.GameObjectId!=lease.Companion)&&
            !rows.Any(n=>n.BaseId!=XaiverDsrRaidPreview.Adelphel&&n.BaseId!=XaiverDsrRaidPreview.Grinnaux&&n.BaseId!=XaiverDsrRaidPreview.Charibert&&n.IsTargetable&&!n.IsDead);
    }
}
