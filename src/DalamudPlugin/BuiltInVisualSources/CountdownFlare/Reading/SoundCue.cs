using System;
using System.Diagnostics;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace CountdownFlare.Reading;

/// <summary>
/// 6秒より前の音を、いつ鳴らすかを決める。残りがちょうど1秒刻みになったときに1回ずつ。
/// 残り5秒からは、ゲームが標準の音を鳴らすので、こちらは鳴らさない。
/// </summary>
internal sealed class SoundCue
{
    /// <summary>これより小さい秒数では鳴らさない。</summary>
    public const int Last = 6;

    /// <summary>標準のカウントと同じ音の番号。</summary>
    private const uint Tick = 48;

    private int beat;

    /// <summary>毎フレーム呼ぶ。counting はカウント中か、left は残り秒数、from は数字を出し始める秒数。今鳴らすなら true。</summary>
    public bool Update(bool counting, float left, int from)
    {
        if (!counting || left <= 0f)
        {
            beat = 0;
            return false;
        }

        // 見始めたときと、残り時間が増えたとき(始め直し)は鳴らさない。
        var (before, now) = (beat, (int)MathF.Ceiling(left));
        beat = now;
        return before > now && now >= Last && now <= from;
    }

    /// <summary>音を鳴らし、かかった時間(ミリ秒)を返す。</summary>
    public static unsafe double Play()
    {
        var start = Stopwatch.GetTimestamp();
        UIGlobals.PlaySoundEffect(Tick);
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
}
