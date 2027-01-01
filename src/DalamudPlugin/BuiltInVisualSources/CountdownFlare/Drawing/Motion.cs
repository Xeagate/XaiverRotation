using System;

namespace CountdownFlare.Drawing;

/// <summary>動きの計算。どれも、経過時間だけで値が1つに決まる。見本のページと同じ式を使う。</summary>
internal static class Motion
{
    public const float Tau = MathF.PI * 2f;
    public const float Degree = MathF.PI / 180f;

    /// <summary>時計の12時の向き。</summary>
    public const float Top = -MathF.PI / 2f;

    /// <summary>from から to までの間を 0〜1 にする。</summary>
    public static float Part(float value, float from, float to) => Math.Clamp((value - from) / (to - from), 0f, 1f);

    public static float Lerp(float a, float b, float p) => a + ((b - a) * p);

    public static float OutCubic(float p) => 1f - MathF.Pow(1f - p, 3f);

    public static float OutQuint(float p) => 1f - MathF.Pow(1f - p, 5f);

    public static float OutExpo(float p) => p >= 1f ? 1f : 1f - MathF.Pow(2f, -10f * p);

    public static float InCubic(float p) => p * p * p;

    /// <summary>少し行き過ぎてから戻る。</summary>
    public static float OutBack(float p) => 1f + (2.4f * MathF.Pow(p - 1f, 3f)) + (1.4f * MathF.Pow(p - 1f, 2f));

    /// <summary>番号から決まる、0〜1 のばらばらな値。同じ番号なら、いつも同じ値になる。</summary>
    public static float Scatter(double n)
    {
        var v = Math.Sin((n * 127.1) + 11.7) * 43758.5453;
        return (float)(v - Math.Floor(v));
    }
}
