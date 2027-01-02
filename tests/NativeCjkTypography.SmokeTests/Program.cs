using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using DebuffBand.Drawing;
using Xaiver.Dalamud;

static void Check(bool value,string detail) { if(!value)throw new Exception(detail); }
static bool Covers(ushort[]? ranges, char c)
{
    if (ranges is null) return false;
    for (var i=0;i+1<ranges.Length && ranges[i]!=0;i+=2)
        if (c>=ranges[i]&&c<=ranges[i+1]) return true;
    return false;
}
const string chinese="戰鬥提示確認時間軸適用繁體";
var cases=0;
foreach (var scale in new[]{.5f,1f,1.5f,2f})
foreach (var usePreferred in new[]{false,true})
foreach (var failPreferred in new[]{false,true})
foreach (var failAxis in new[]{false,true})
{
    XaiverWindowsUiFont.Face=usePreferred?("test-font.otf",6):null;
    FakeToolkit.FailPreferred=failPreferred;
    FakeToolkit.FailAxis=failAxis;
    var builder=new FakeBuilder();
    using var fonts=new XaiverCjkBandFonts(builder,true);
    Check(!fonts.Ready && builder.Atlases.Count==0,"No atlas before visual use.");
    fonts.Use(scale);
    var a=builder.Atlases.Single();
    Check(fonts.Ready && a.Builds.Count==2 && a.GameFonts.Count==1,"Only two text builds plus one numeric face.");
    Check(a.GameFonts.Single()==new GameFontStyle(GameFontFamily.JupiterNumeric,40*scale),"Numeric face and scale unchanged.");
    for(var i=0;i<2;i++)
    {
        var t=a.Builds[i];var size=(i==0?24f:16f)*scale;
        Check(t.Axis.Single().Style==new GameFontStyle(GameFontFamily.Axis,size),"Original text size retained.");
        Check(chinese.All(c=>!Covers(t.Axis.Single().Ranges,c)) && Covers(t.Axis.Single().Ranges,'A') &&
            Covers(t.Axis.Single().Ranges,'9') && Covers(t.Axis.Single().Ranges,'あ'),"Axis retains Latin/Kana, no overlapping Han glyphs.");
        var fallback=t.Fallback.Single();
        Check(fallback.FontNo==3 && fallback.SizePx==size && chinese.All(c=>Covers(fallback.GlyphRanges,c)),
            "Traditional Chinese fallback covers representative text without shrinking.");
        Check(t.Font.Id==(failAxis?9:8) && (failAxis?fallback.MergeFont.IsNull:!fallback.MergeFont.IsNull),"Primary failure gets readable fallback.");
        Check(t.Preferred.Count==(usePreferred&&!failAxis?1:0),"Preferred Windows font only for CJK path.");
        if(t.Preferred.Count>0)Check(t.Preferred[0].FontNo==6 && t.Preferred[0].SizePx==size,"Preferred face index and size retained.");
    }
    fonts.Use(scale);
    Check(a.Builds.Count==2,"Unchanged scale does not rebuild.");
    fonts.Use(scale+.125f);
    Check(builder.Atlases.Count==1 && a.Builds.Count==4 && a.Handles.Take(3).All(x=>x.Disposed),"Scale change replaces old handles.");
    fonts.Dispose();
    Check(a.Disposed && a.Handles.All(x=>x.Disposed),"Atlas lifecycle released.");
    cases++;
}
{
    var builder=new FakeBuilder();
    using var original=new XaiverCjkBandFonts(builder,false);
    original.Use(1f);
    var a=builder.Atlases.Single();
    Check(a.Builds.Count==0 && a.GameFonts.SequenceEqual(new[]{
        new GameFontStyle(GameFontFamily.Axis,24),new GameFontStyle(GameFontFamily.Axis,16),
        new GameFontStyle(GameFontFamily.JupiterNumeric,40)}),"Non-CJK lane uses untouched original font provider.");
}
Console.WriteLine($"PASS: {cases} actual linked CJK font routes with Latin/Kana, numeric, preferred fallback, sizing and lifecycle; original lane.");
