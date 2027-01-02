using System.Numerics;
using XaiverRotation.Engine;
var old = args.Length > 1 && args[1] == "old";
int count=0, failed=0, feasible=0, achieved=0, heightLimited=0, enlarged=0;
float minScale=float.MaxValue,maxScale=0,minRatio=1,maxRatio=0;
HashSet<string> labels=[];
foreach(var line in File.ReadLines(args[0]))
{
    var fields=line.Split('\t',3);float em=float.Parse(fields[0]),width=float.Parse(fields[1]);labels.Add(fields[2]);
    var measured=new Vector2(width,em);
    foreach(var cellEm in new[]{4f,5f,6f,7f,8f,10f,12f})
    {
        var button=new Vector2(cellEm*em, XaiverJobCombatWindowFit.ButtonHeightEm*em);
        var innerX=button.X-2*MathF.Max(2,.12f*em);var innerY=button.Y-2*MathF.Max(1,.10f*em);
        var maximum=MathF.Min(innerX/width,innerY/em);
        var canFill=maximum*width >= .75f*button.X;
        var scale=old?1:XaiverJobCombatWindowFit.LabelScale(measured,button,em);
        var fraction=scale*width/button.X;
        count++;if(canFill)feasible++;else heightLimited++;
        if(scale>1.001f)enlarged++;
        if(canFill&&fraction>=.75f-.001f)achieved++;
        if(scale<=0||scale*width>innerX+.01f||scale*em>innerY+.01f||canFill&&fraction<.75f-.001f
            ||!canFill&&MathF.Abs(maximum-scale)>.001f||!old&&maximum>=1&&scale<1-.001f)
        {
            if(failed++<4)Console.WriteLine($"FAIL {fields[2]} em={em} cell={button.X} measured={width} scale={scale:F2} limit={maximum:F2}");
        }
        minScale=MathF.Min(minScale,scale);maxScale=MathF.Max(maxScale,scale);minRatio=MathF.Min(minRatio,fraction);maxRatio=MathF.Max(maxRatio,fraction);
    }
}
if(!old && (XaiverJobCombatWindowFit.LabelScale(new(float.NaN,16),new(100,28),16)!=0 || XaiverJobCombatWindowFit.LabelScale(new(30,16),new(0,28),16)!=0))failed++;
Console.WriteLine($"labels={labels.Count}, cases={count}, feasible={feasible}, achieved={achieved}, height-limited={heightLimited}, enlarged={enlarged}, failed={failed}, scale={minScale:F2}–{maxScale:F2}, width={minRatio:P0}–{maxRatio:P0}");
return failed==0?0:1;
