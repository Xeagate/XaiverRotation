using System.Numerics;
using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;
internal static class XaiverDrkSaltStabilityTests
{
    internal static void Run()
    {
        static void Check(bool result,string why) { if(!result)throw new Exception("DRK ground field: "+why); }
        var track=new XaiverDrkSaltStability();
        var sample=new XaiverDrkSaltStability.Sample(11,733,21,33,new(0,0,0),true);
        // Illustrative P1 44–45 s, never a schedule predicate.
        for(long t=36_000;t<=44_000;t+=100)
            Check(!track.Observe(sample with {Position=new((t-36_000)*.002f,0,0)},t),"moving through burst");
        var settled=sample with {Position=new(16,0,0)};
        for(long t=44_100;t<44_900;t+=100)Check(!track.Observe(settled,t),"hold until continuous settled");
        Check(track.Observe(settled,44_900),"900 ms after last motion (not fixed P1 deadline)");
        Check(!track.Observe(settled with {Position=new(16.3f,0,0)},45_000),"movement before send cancels");
        track.Reset();
        for(long t=0;t<=900;t+=100)
            Check(track.Observe(sample with {Position=new(t*.0002f,0,0)},t)==false,"slow cumulative crawl");
        track.Reset();
        for(long t=0;t<=900;t+=100)
            Check(track.Observe(sample with {Position=new(t%200==0?.01f:0,0,0)},t)==(t==900),"small sample jitter");
        Check(!track.Observe(sample with {Target=22},1000),"target moved to new identity");
        Check(!track.Observe(sample with {Target=22,Instance=34},1100),"native instance changed");
        Check(!track.Observe(sample with {Target=22,Instance=34,Attackable=false},1200),"dead or invulnerable target");
        Check(!track.Observe(sample,1300),"valid after reset not immediately eligible");
        Check(!track.Observe(sample,1600),"missing/stale sample resets");
        Check(!track.Observe(sample with {Position=new(float.NaN,0,0)},1700),"invalid coordinates");
        Check(!track.Observe(sample,1800),"valid coordinates cannot inherit prior proof");
        Check(!track.Observe(sample with {Position=new(100,0,0)},1900),"teleport reset");
        Check(!track.Observe(sample,1850),"clock regression reset");
        Check(!track.Observe(sample with {Actor=12},1950),"player change reset");
        Check(!track.Observe(sample with {Territory=1},2050),"territory change reset");
        Check(XaiverDrkSaltStability.InFieldRange(new(0,0,0),new(7,0,0),2),"boss hitbox reaches actual field");
        Check(!XaiverDrkSaltStability.InFieldRange(new(0,0,0),new(7.01f,0,0),2),"beyond actual field");
        Check(!XaiverDrkSaltStability.InFieldRange(new(0,0,0),new(0,0,0),float.NaN),"invalid hitbox");
        Check(XaiverDrkSaltStability.IsPlacement(3639,3639)&& XaiverDrkSaltStability.IsPlacement(3639,0)&&
            !XaiverDrkSaltStability.IsPlacement(3639,25755)&&!XaiverDrkSaltStability.IsPlacement(3617,3617),"only placement, not transformed follow-up or GCD");
        Console.WriteLine("PASS DRK ground-field continuous target stability, motion/stale/identity/dead/range resets, follow-up isolation.");
    }
}
