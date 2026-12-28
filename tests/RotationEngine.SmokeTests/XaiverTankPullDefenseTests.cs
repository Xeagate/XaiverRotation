using XaiverRotation.Engine;

internal static class XaiverTankPullDefenseTests
{
    internal static void Run()
    {
        static void Check(bool yes,string what){if(!yes)throw new Exception("pull defense: "+what);}
        var w=new XaiverTankPullWitness();
        var opt=new XaiverTankPullDefenseOptions(true,2,100);
        var pack=new XaiverTankPullEnemy[]{new(10,101,2,true,true),new(11,102,3,true,false)};
        var scope=new XaiverTankPullScope(9,19,970,789,10);
        foreach(uint role in new uint[]{19,21,32,37})
        {
            w.Reset();var c=scope with{Job=role};
            Check(w.Observe(c,opt,1000,1000,1000,pack)==null,"first full HP not hit evidence");
            Check(w.Observe(c,opt,1100,900,1000,pack)!=null,"two nearby mobs and observed loss");
            var p=w.Observe(c,opt,1200,1000,1000,pack);
            Check(p is {} proof && proof.Fresh(c,opt,1350,1000,1000) &&
                !proof.Fresh(c,opt,1351,1000,1000) && !proof.Fresh(c with{Selected=11},opt,1200,1000,1000) &&
                !proof.Fresh(c,opt,1200,999,1000),"heal back to 100, scope and freshness");
        }
        Check(XaiverTankPullDefenseOptions.Default.Enabled && new XaiverTankPullDefenseOptions(true,1,100).Normalize()==XaiverTankPullDefenseOptions.Disabled,"legacy configuration");
        void Reject(XaiverTankPullScope c,XaiverTankPullDefenseOptions o,XaiverTankPullEnemy[] e)
        {
            w.Reset();
            Check(w.Observe(c,o,1000,1000,1000,e)==null && w.Observe(c,o,1100,900,1000,e)==null,"invalid/unsupported candidate");
        }
        Reject(scope,opt with{Enabled=false},pack);Reject(scope,opt with{HpLimitPercent=70},pack);
        Reject(scope,opt with{MinimumEnemies=3},pack);Reject(scope,opt,[pack[0]]);
        Reject(scope,opt,[pack[0],pack[1] with{TargetsSelf=false}]);
        Reject(scope,opt,[pack[0],pack[1] with{Distance=3.01f}]);
        Reject(scope,opt,[pack[0] with{Damaged=false},pack[1]]);
        Reject(scope,opt,[pack[0],pack[1] with{Id=10}]);Reject(scope,opt,[pack[0],pack[1] with{BaseId=0}]);
        Reject(scope with{Selected=12},opt,pack);Reject(scope with{Actor=0},opt,pack);Reject(scope with{Job=24},opt,pack);
        Reject(scope,opt,[..pack,new(12,103,5,false,true),new(13,104,6,false,true),new(14,105,7,false,true),new(15,106,8,false,true),new(16,107,9,false,true)]);
        w.Reset();w.Observe(scope,opt,1000,1000,1000,pack);
        Check(w.Observe(scope,opt,1600,900,1000,pack)==null,"gap not evidence");
        Check(w.Observe(scope,opt,1700,800,1000,[pack[0],pack[1] with{BaseId=103}])==null,"actor reuse resets");
        Check(w.Observe(scope,opt,1800,700,1200,pack)==null,"max HP/pack change resets");
        w.Reset();w.Observe(scope,opt,1000,1000,1000,pack);w.Observe(scope,opt,1100,900,1000,pack);
        for(long tick=1200;tick<=9100;tick+=100)w.Observe(scope,opt,tick,1000,1000,pack);
        Check(w.Observe(scope,opt,9200,1000,1000,pack)==null,"HP proof expired");
        Check(!XaiverTankDefensePolicy.TrashPressure(2,1000,1000) && XaiverTankDefensePolicy.TrashPressure(3,700,1000) && !XaiverTankDefensePolicy.TrashPressure(3,701,1000),"old 3/70 exact");
        Console.WriteLine("PASS four-tank preventive default with existing opt-in, observed HP loss, healed 100%, exact scope/pack/count/ratio/freshness and legacy 3/70.");
    }
}
