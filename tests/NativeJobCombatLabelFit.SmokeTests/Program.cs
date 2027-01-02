using System.Numerics;
using XaiverRotation.Engine;
using System.Text.RegularExpressions;
if (args.Length > 1 && args[0] == "--dump-dynamic")
{
    var names = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    foreach (var filename in new[]{"UiZhTw.cs","UiZhTw.OfficialActionNames.cs"})
        foreach(Match m in Regex.Matches(File.ReadAllText(Path.Combine(args[1],filename)),"\\[\"([^\"\\n]+)\"\\]\\s*=\\s*\"([^\"\\n]+)\""))
            names[m.Groups[1].Value]=m.Groups[2].Value;
    string Local(string s)=>names.GetValueOrDefault(s,s);
    foreach(var job in XaiverRoleLab.Jobs)
        for(uint level=1;level<=100;level++)
        {
            Console.WriteLine($"{job.Code}\t{XaiverPartyMitigationDisplay.Label(job.Row,level,Local)}");
            if(XaiverPartyMitigationPolicy.SplitSupported(job.Row))
                foreach(var action in XaiverPartyMitigationPolicy.Actions(job.Row)) Console.WriteLine($"{job.Code}\t{Local(action.Name)}");
            if(job.Row==19) Console.WriteLine($"{job.Code}\t{Local(XaiverPaladinBurstOverlay.Label(true,level))}");
        }
    return 0;
}
var prior = args.Length > 1 && args[1] == "old";
int count=0, failed=0, grids=0, enlarged=0;
float minScale=float.MaxValue,maxScale=0;
var labels=File.ReadLines(args[0]).Select(line=>line.Split('\t',5))
 .Select(x=>(Em:float.Parse(x[0]),Width:float.Parse(x[1]),Label:x[2],NewWidth:float.Parse(x[3]),Caption:x[4])).ToArray();
foreach(var x in labels) if(XaiverJobCombatWindowFit.OverlayCaption(x.Label)!=x.Caption) throw new Exception($"Alias measurement mismatch: {x.Label}");
if(labels.All(x=>x.Label==x.Caption)) throw new Exception("Missing long captions");
foreach(var font in labels.GroupBy(x=>x.Em))
{
 var em=font.Key;
 // Every measured caption against representative short, medium and long neighbors.
 var ordered=font.OrderBy(x=>x.NewWidth).ToArray();
 var oldReference=font.Max(x=>x.Width);
 foreach(var cellEm in new[]{4f,5f,6f,7f,8f,10f,12f})
 foreach(var item in ordered)
 {
   var group=new[]{ordered[0],item,ordered[ordered.Length/2],ordered[^1]};
   var pairs=group.Select((x,i)=>(Measured:new Vector2(x.NewWidth,em),
      Button:new Vector2(cellEm*em-((i%2)==0?1:0),XaiverJobCombatWindowFit.ButtonHeightEm*em))).ToArray();
   var allJobWidth=ordered[^1].NewWidth;
   var common=XaiverJobCombatWindowFit.UniformLabelScale(pairs,em,allJobWidth);grids++;
   var reversed=XaiverJobCombatWindowFit.UniformLabelScale(pairs.Reverse(),em,allJobWidth);
   if(common!=reversed||common<=0||common>XaiverJobCombatWindowFit.TankLabelScale+.001f)failed++;
   if(common>1.001f)enlarged++;
   var referenceOnly = pairs.Select(x => (Measured:new Vector2(ordered[0].NewWidth,em), x.Button));
   if (XaiverJobCombatWindowFit.UniformLabelScale(referenceOnly,em,allJobWidth)!=common) failed++;
   // Released .479 used the unabridged global caption width.
   var oldGrid=MathF.Min(1.10f,pairs.Min(x=>MathF.Min(
       (x.Button.X-2*MathF.Max(2,.12f*em))/oldReference,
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
// Exact reported 106×30px native cell, representative scale from user screen.
var reported=labels.Where(x=>x.Em==16).ToArray();
var button106=new Vector2(106,30);
var widest=reported.Max(x=>x.NewWidth);var oldWidest=reported.Max(x=>x.Width);
var reportedPairs=reported.Select(x=>(new Vector2(x.NewWidth,16),button106));
var fixedScale=XaiverJobCombatWindowFit.UniformLabelScale(reportedPairs,16,widest);
var releasedScale=XaiverJobCombatWindowFit.UniformLabelScale(reported.Select(x=>(new Vector2(x.Width,16),button106)),16,oldWidest);
Console.WriteLine($"106×30 target: old {16*releasedScale:F2}px / new {16*fixedScale:F2}px; old width {oldWidest} / new {widest}; gain={(fixedScale/releasedScale-1)*100:F1}%");
if((prior?releasedScale:fixedScale)*16<14 || fixedScale/releasedScale<1.3f) failed++;
if(XaiverJobCombatWindowFit.UniformLabelScale([(new(float.NaN,16),new(100,28))],16)!=0 ||
   XaiverJobCombatWindowFit.UniformLabelScale([],16)!=0)failed++;
Console.WriteLine($"captions={labels.Select(x=>x.Label).Distinct().Count()}, grids={grids}, cases={count}, enlarged grids={enlarged}, failed={failed}, scale={minScale:F2}–{maxScale:F2}");
return failed==0?0:1;
