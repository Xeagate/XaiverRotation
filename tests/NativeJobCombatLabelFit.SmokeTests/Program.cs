using System.Numerics;
using XaiverRotation.Engine;
var prior = args.Length > 1 && args[1] == "old";
int count=0, failed=0, grids=0, enlarged=0;
float minScale=float.MaxValue,maxScale=0;
var labels=File.ReadLines(args[0]).Select(line=>line.Split('\t',3))
 .Select(x=>(Em:float.Parse(x[0]),Width:float.Parse(x[1]),Label:x[2])).ToArray();
foreach(var font in labels.GroupBy(x=>x.Em))
{
 var em=font.Key;
 // Every measured caption against representative short, medium and long neighbors.
 var ordered=font.OrderBy(x=>x.Width).ToArray();
 foreach(var cellEm in new[]{4f,5f,6f,7f,8f,10f,12f})
 foreach(var item in ordered)
 {
   var group=new[]{ordered[0],item,ordered[ordered.Length/2],ordered[^1]};
   var pairs=group.Select((x,i)=>(Measured:new Vector2(x.Width,em),
      Button:new Vector2(cellEm*em-((i%2)==0?1:0),XaiverJobCombatWindowFit.ButtonHeightEm*em))).ToArray();
   var allJobWidth=ordered[^1].Width;
   var common=XaiverJobCombatWindowFit.UniformLabelScale(pairs,em,allJobWidth);grids++;
   var reversed=XaiverJobCombatWindowFit.UniformLabelScale(pairs.Reverse(),em,allJobWidth);
   if(common!=reversed||common<=0||common>XaiverJobCombatWindowFit.TankLabelScale+.001f)failed++;
   if(common>1.001f)enlarged++;
   var referenceOnly = pairs.Select(x => (Measured:new Vector2(ordered[0].Width,em), x.Button));
   if (XaiverJobCombatWindowFit.UniformLabelScale(referenceOnly,em,allJobWidth)!=common) failed++;
   // Prior .475 chose the per-job maximum up to 135%, even for the shortest job.
   var oldGrid=MathF.Min(1.35f,pairs.Min(x=>MathF.Min(
       (x.Button.X-2*MathF.Max(2,.12f*em))/x.Measured.X,
       (x.Button.Y-2*MathF.Max(1,.10f*em))/x.Measured.Y)));
   foreach(var pair in pairs)
   {
      var innerW=pair.Button.X-2*MathF.Max(2,.12f*em);var innerH=pair.Button.Y-2*MathF.Max(1,.10f*em);
      var scale=prior?oldGrid:common;
      if(MathF.Abs(scale-common)>.001f||scale*pair.Measured.X>innerW+.01f||scale*em>innerH+.01f)
          {if(failed++<4)Console.WriteLine($"FAIL uniform scale={scale} common={common}");}
      minScale=MathF.Min(minScale,scale);maxScale=MathF.Max(maxScale,scale);count++;
   }
 }
}
if(XaiverJobCombatWindowFit.UniformLabelScale([(new(float.NaN,16),new(100,28))],16)!=0 ||
   XaiverJobCombatWindowFit.UniformLabelScale([],16)!=0)failed++;
Console.WriteLine($"captions={labels.Select(x=>x.Label).Distinct().Count()}, grids={grids}, cases={count}, enlarged grids={enlarged}, failed={failed}, scale={minScale:F2}–{maxScale:F2}");
return failed==0?0:1;
