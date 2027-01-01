using System;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace DebuffBand.Reading;

/// <summary>自分に付いているデバフを読む。値を読むだけで、何も書き換えない。</summary>
internal sealed class DebuffReader(DebuffBook book)
{
    private readonly SeenDebuff[] buffer = new SeenDebuff[64];

    /// <summary>返した内容は、次に呼ぶまで有効。</summary>
    public ReadOnlySpan<SeenDebuff> Read(IPlayerCharacter me)
    {
        var count = 0;
        var list = me.StatusList;
        for (var i = 0; i < list.Length && count < buffer.Length; i++)
        {
            if (list[i] is not { StatusId: not 0 } status || book.Find(status.StatusId) is not { } info) continue;

            // 時間の決まっていないものは 0 や負の値になることがある。
            var remaining = float.IsFinite(status.RemainingTime) ? Math.Max(0f, status.RemainingTime) : 0f;
            buffer[count++] = new SeenDebuff(info.Id, status.SourceId, remaining, status.Param, info.MaxStacks > 1 ? status.Param & 0xFF : 0);
        }

        return buffer.AsSpan(0, count);
    }
}
