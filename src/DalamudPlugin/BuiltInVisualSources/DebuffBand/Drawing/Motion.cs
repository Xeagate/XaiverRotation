using System;

namespace DebuffBand.Drawing;

/// <summary>動きの計算。どれも、経過時間だけで値が1つに決まる。</summary>
internal static class Motion
{
    /// <summary>from から to までの間を 0〜1 にする。</summary>
    public static float Part(double ms, double from, double to) => (float)Math.Clamp((ms - from) / (to - from), 0.0, 1.0);

    public static float OutCubic(float p) => 1f - MathF.Pow(1f - p, 3f);

    public static float OutQuint(float p) => 1f - MathF.Pow(1f - p, 5f);

    public static float InCubic(float p) => p * p * p;

    public static float InOutCubic(float p) => p < 0.5f ? 4f * p * p * p : 1f - (MathF.Pow((-2f * p) + 2f, 3f) / 2f);

    /// <summary>遅れて入ってくる文字のずれ。左から入るときは、アイコンに重ならないところまでにする。</summary>
    public static float TextSlip(int from, float right) => from > 0 ? right : -10f;

    /// <summary>少し行き過ぎてから戻る。</summary>
    public static float OutBack(float p) => 1f + (2.2f * MathF.Pow(p - 1f, 3f)) + (1.2f * MathF.Pow(p - 1f, 2f));
}
