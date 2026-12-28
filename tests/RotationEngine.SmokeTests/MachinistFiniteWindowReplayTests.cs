using XaiverRotation.Engine;
using XaiverRotation.Simulation;

namespace XaiverRotation.SmokeTests;

internal static class MachinistFiniteWindowReplayTests
{
    public static void Run()
    {
        MchReplayWindow Window(long stop, bool mechanic = false)
        {
            var anchor = new XaiverUcobActor(77, XaiverUcobRaidPreview.Bahamut, true, false, 9959, 1000, NativeCastLength: 4000);
            var frames = Enumerable.Range(0, (int)(stop / 100) + 1).Select(i => new MchReplayFrame(
                1000 + i * 100, 77, anchor.Oid, mechanic || i * 100 < stop, mechanic && i * 100 == stop)).ToArray();
            return new(733, 3, 1, anchor, frames, 1000, 100, Synthetic: true);
        }
        MchReplayAction[] actions =
        [
            new(7411,"Heated Split Shot",54,180,5,0,MchReplayCombo.None,MchReplayCombo.Split,0,0,400,650,false,5),
            new(7412,"Heated Slug Shot",60,260,5,0,MchReplayCombo.Split,MchReplayCombo.Slug,0,0,400,650,false,4),
            new(7413,"Heated Clean Shot",64,360,5,10,MchReplayCombo.Slug,MchReplayCombo.None,0,0,400,650,false,3),
            new(16498,"Drill",58,550,0,0,null,null,20000,1,400,650,false,0),
            new(2872,"Hot Shot",4,240,0,20,null,null,40000,1,400,650,false,1),
            new(2874,"Gauss Round",15,120,0,0,null,null,30000,2,250,650,true,0),
            new(2890,"Ricochet",50,100,0,0,null,null,30000,2,250,650,true,1)
        ];
        MchReplayState state = new(70,20,30,MchReplayCombo.Slug,1800,30000,2500,1000,1000,true,true,true,
            [new(16498,1,null),new(2872,1,null),new(2874,1,2000),new(2890,1,31000)]);
        void Check(bool ok, string label) { if (!ok) throw new Exception("MCH replay: "+label); }
        foreach (int t in new[] {3000,5000,10000})
        {
            var r = MachinistFiniteWindowReplay.Evaluate(Window(t), state, actions);
            Check(r.Available && r.Synthetic && r.SearchScore >= r.BaselineScore, $"bounded search {t}");
            Check(r.Search.All(h=> h.HitAt < r.LastSafeHitBefore), $"strict boundary {t}");
            Check(r.Search.Count(h=> !h.OffGcd)<=5, "depth");
            Check(r.Search.Count(h=>h.Row==16498)<=1 && r.Search.Count(h=>h.Row==2872)<=1 &&
                r.Search.Count(h=>h.Row==2874)<=2 && r.Search.Count(h=>h.Row==2890)<=1, "cooldown/charges");
            Console.WriteLine($"MCH synthetic {t/1000}s: baseline={r.BaselineScore}; search={r.SearchScore}");
        }
        var improved=MachinistFiniteWindowReplay.Evaluate(Window(5000),state,actions);
        Check(improved.SearchScore>improved.BaselineScore && improved.Search[0].Row==7413,"expiring combo salvaged");
        var early=MachinistFiniteWindowReplay.Evaluate(Window(400),state,actions);
        Check(early.Available && early.Search.Count==0,"early observed disappearance");
        var exact=MachinistFiniteWindowReplay.Evaluate(Window(600),state,actions);
        Check(exact.Available && exact.Search.Count==0,"hit exactly at safe end excluded");
        var late=MachinistFiniteWindowReplay.Evaluate(Window(700),state,actions);
        Check(late.Available && late.Search.Count==1,"late boundary narrowly admits direct hit");
        var stopped=MachinistFiniteWindowReplay.Evaluate(Window(400,true),state,actions);
        Check(stopped.Available && stopped.Search.Count==0,"mechanic stop wins even if targetable");
        var w=Window(5000);
        Check(!MachinistFiniteWindowReplay.Evaluate(w with { Frames=w.Frames.Take(w.Frames.Count-1).ToArray() },state,actions).Available,"no future observed boundary");
        Check(!MachinistFiniteWindowReplay.Evaluate(w with { Frames=w.Frames.Select((f,i)=>i==5?f with {Targetable=null}:f).ToArray() },state,actions).Available,"unknown observation");
        Check(!MachinistFiniteWindowReplay.Evaluate(w with { Frames=w.Frames.Skip(7).ToArray() },state,actions).Available,"missing anchor");
        Check(!MachinistFiniteWindowReplay.Evaluate(w with {Frames=w.Frames.Where((_,i)=>i<2 || i>9).ToArray()},state,actions).Available,"observation gap");
        Check(!MachinistFiniteWindowReplay.Evaluate(w with { Anchor=w.Anchor with { Instance=78 } },state,actions).Available,"different boss");
        Check(!MachinistFiniteWindowReplay.Evaluate(w with { Anchor=w.Anchor with { Cast=1 } },state,actions).Available,"wrong cast");
        Check(!MachinistFiniteWindowReplay.Evaluate(w,state with { Level=64 },actions).Available,"level-synced row scope");
        Check(!MachinistFiniteWindowReplay.Evaluate(w,state with { OtherEffectsAbsent=false },actions).Available,"unsupported effects");
        Check(!MachinistFiniteWindowReplay.Evaluate(w,state with { ReadySnapshotComplete=false },actions).Available,"unknown cooldown");
        Check(!MachinistFiniteWindowReplay.Evaluate(w,state with { Charges=state.Charges.Select(c=>c.Row==2874?c with { Charges=3 }:c).ToArray() },actions).Available,"overcap snapshot");
        var cap=MachinistFiniteWindowReplay.Evaluate(Window(10000),state with { Heat=100,Battery=100 },actions);
        Check(cap.Available && cap.Search.All(h=>h.Row is 16498 or 2874 or 2890),"no simulated gauge overflow");
        var blocked=MachinistFiniteWindowReplay.Evaluate(w,state with { InitialAnimationBusyUntil=1700 },actions);
        Check(blocked.Available && blocked.Search.Count==0,"no animation-lock bypass");
        Check(!MachinistFiniteWindowReplay.Evaluate(w,state,actions.Select(a=>a.Row==16498?a with { MaxCharges=2 }:a).ToArray()).Available,"no level-94 Drill charges");
        Check(!MachinistFiniteWindowReplay.Evaluate(w,state,actions.Select(a=>a.Row==7413?a with { BatteryGain=0 }:a).ToArray()).Available,"no invented resource delta");
        Console.WriteLine("PASS: finite-window replay scope, boundaries, resources, cooldowns, mechanics and synthetic distinction");
    }
}
