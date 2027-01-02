using System;

namespace CountdownFlare.Drawing;

/// <summary>数字の動かし方。Y は数字の大きさに対する比で、下が正。</summary>
internal readonly record struct Pose(float Y, float Scale, float Opacity);

/// <summary>輪の中に収まる大きさの、平らな数字。前の数字と今の数字を入れ替える。</summary>
internal sealed class PlainNumbers
{
    /// <summary>大きさの基準に対する、数字の大きさ。</summary>
    public const float Size = 0.80f;

    private readonly NumberLine now = new();
    private readonly NumberLine old = new();

    /// <summary>room は、輪の中で数字が使える幅。leaving は前の数字の、entering は今の数字の動かし方。</summary>
    public void Draw(Ink ink, GlyphWidth[] widths, in Scene scene, float s, float room, in Pose leaving, in Pose entering)
    {
        if (scene.Old is { } last)
        {
            old.Set(widths, last.Label, scene.Decimals);
            var size = Fit(old, s, room);

            // START に変わるときは、小数も一緒に消す。
            ink.Put(scene.IsStart ? old.All : old.Integers, size, scene.IsStart ? 0f : old.IntegerX * size, leaving.Y * size, leaving.Scale, leaving.Opacity, 0.25f);
        }

        if (scene.IsStart) return;
        now.Set(widths, scene.Label, scene.Decimals);
        var big = Fit(now, s, room);
        if(scene.LiveCurrentOnly)
        {
            var livePose=scene.HasBeat?entering:new Pose(0f,1f,1f);
            ink.DrawLiveNumber(now,big,.3f,y:livePose.Y*big,scale:livePose.Scale);
            return;
        }
        var appear = Motion.Part(scene.IntroMs, 60f, 320f);
        var pose = scene.Old is null ? new Pose(0f, 1f, appear) : entering;
        ink.Put(now.Integers, big, now.IntegerX * big, pose.Y * big, pose.Scale, pose.Opacity, 0.3f);
        ink.Stamp(now.Decimals, Coat.Body, big, appear);
    }

    public static float Fit(NumberLine line, float s, float room) => Math.Min(s * Size, s * room / line.Width);
}
