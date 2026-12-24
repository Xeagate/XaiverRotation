using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverStockBmrTests
{
    public static void Run()
    {
        var config = new Dictionary<string,string> {
            ["MovementMode"]="PositionalOnly", ["FollowSlot"]="0", ["FocusTargetMaster"]="false",
            ["AllowActions"]="false", ["ForbidMovement"]="false", ["FollowRSRDesiredPositional"]="false"
        };
        string? Read(string k) => config.GetValueOrDefault(k);
        bool Ready(string? mode = "PositionalOnly", bool? ov = false, string? preset = "", int? rec = 0, bool rsr = true)
            => XaiverStockBmrPosition.Configured(Read, mode, ov, preset, rec, "Rear", rsr);
        Check(Ready() && Ready(rec:2) && !Ready(rec:1) && !Ready(rec:null) && !Ready(ov:true) &&
            !Ready(ov:null) && !Ready(mode:"Full") && !Ready(preset:"Test"), "native guards");
        foreach (var key in new[] { "FocusTargetMaster", "AllowActions", "ForbidMovement", "FollowRSRDesiredPositional" })
        {
            config[key] = "true"; Check(!Ready(), key); config[key] = "False"; Check(Ready(), "case " + key);
        }
        config["FollowSlot"] = "1"; Check(!Ready(), "self follow"); config["FollowSlot"]="0";
        config["MovementMode"] = "Full"; Check(!Ready(), "configured mode"); config["MovementMode"]="PositionalOnly";
        config.Remove("AllowActions"); Check(!Ready(), "missing actions value");
        var lease = new XaiverStockBmrPosition();
        string? value = "Flank"; int writes = 0, clears = 0;
        bool Set(string owner, string v) { Check(owner == lease.Owner,"owner set"); writes++; value=v; return true; }
        int Clear(string owner) { Check(owner == lease.Owner, "owner clear"); clears++; value = value == "Rear" ? "Any" : value; return 1; }
        Check(!lease.Acquire("Rear", 1, 0, ()=>value, Set, Clear) && writes==0, "external preference");
        value="Any";
        Check(lease.Acquire("Rear", 1, 1, ()=>value, Set, Clear) && lease.Pending && lease.Target==1 && writes==1,"acquire");
        Check(!lease.Acquire("Flank", 2, 2, ()=>value, Set, Clear), "no overwrite while held");
        value="Front";
        Check(lease.Release(Clear) && !lease.Pending && value=="Front" && clears==1,"external value preserved");
        value="Any";
        Check(!lease.Acquire("Rear", 1, 1, ()=>value, (_,_)=>false, Clear) && !lease.Pending && clears==2,"reject cleanup");
        Check(!lease.Acquire("Rear", 1, 1, ()=>value, (_,_)=>throw new Exception(), _=>throw new Exception()) && lease.Pending,"uncertain write pending cleanup");
        Check(!lease.Release(_=>throw new Exception()) && lease.Pending,"failed cleanup retains receipt");
        Check(lease.Release(Clear) && !lease.Pending,"retry owner cleanup");
        value="Any"; Check(lease.Acquire("Rear", 1, 1, ()=>value, Set, Clear),"reacquire");
        lease.ForgetProvider(); Check(!lease.Pending,"confirmed unload");
        Console.WriteLine("PASS: stock BMR owner-scoped configuration, fail-closed recommendation, cleanup and no overwrite");
    }

    private static void Check(bool pass, string reason)
    {
        if (!pass) throw new Exception("Stock BMR: " + reason);
    }
}
