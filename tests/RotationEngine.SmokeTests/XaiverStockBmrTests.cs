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
        CheckAnimationLockLease();

    }

    private static void CheckAnimationLockLease()
    {
        var owner = new XaiverBmrAnimationLockLease();
        var other = new XaiverBmrAnimationLockLease();
        bool? effective = true;
        var sets = 0; var clears = 0;
        bool Set(string who) { Check(who == owner.Owner, "animation lock exact set owner"); sets++; effective = true; return true; }
        int Clear(string who) { Check(who == owner.Owner, "animation lock exact clear owner"); clears++; effective = false; return 1; }
        Check(owner.Owner != other.Owner && !owner.Pending && !owner.Active, "session default off and separate owner");
        Check(!owner.Acquire(() => effective, Set, Clear) && sets == 0 && clears == 0, "external enabled is read-only");
        effective = null;
        Check(!owner.Acquire(() => effective, Set, Clear) && sets == 0 && clears == 0, "unknown effective is read-only");
        effective = false;
        Check(owner.Acquire(() => effective, Set, Clear) && owner.Active && owner.Pending && sets == 1, "own temporary receipt");
        Check(!owner.Acquire(() => effective, Set, Clear) && sets == 1, "no repeated enable");
        Check(!owner.Release(_ => throw new Exception()) && owner.Pending && !owner.Active, "cleanup pending if provider unavailable");
        Check(!owner.Acquire(() => false, Set, Clear), "no reacquire while cleanup pending");
        Check(owner.Release(Clear) && !owner.Pending && !owner.Active && clears == 1, "exact clear retry");
        effective = false;
        Check(!owner.Acquire(() => effective, _ => { effective = true; throw new Exception(); }, _ => -1)
            && owner.Pending && !owner.Active, "uncertain setter receipt must retain pending cleanup");
        Check(!owner.Release(_ => -1) && owner.Pending, "failed cleanup retains own token");
        Check(owner.Release(Clear) && !owner.Pending && clears == 2, "uncertain setter eventual owner cleanup");
        effective = false;
        Check(owner.Acquire(() => effective, Set, Clear), "explicit reacquire after clean release");
        owner.ForgetProvider();
        Check(!owner.Active && !owner.Pending, "confirmed provider unload removes temporary receipt");
        Check(XaiverBmrAnimationLockLease.ValidDelay("20", out var min) && min == 20 &&
            XaiverBmrAnimationLockLease.ValidDelay("50", out var max) && max == 50 &&
            !XaiverBmrAnimationLockLease.ValidDelay("19", out _) &&
            !XaiverBmrAnimationLockLease.ValidDelay("0", out _) &&
            !XaiverBmrAnimationLockLease.ValidDelay("NaN", out _), "retain upstream configured delay boundary");
        Check(XaiverBmrAnimationLockLease.IsCompetingName("No Clippy") &&
            XaiverBmrAnimationLockLease.IsCompetingName("XivAlexander") &&
            !XaiverBmrAnimationLockLease.IsCompetingName("BossModReborn"), "known conflict inventory only");
        Console.WriteLine("PASS: stock BMR animation-lock opt-in, external true untouched, exact receipt/cleanup, valid delay and conflict names");
    }

    private static void Check(bool pass, string reason)
    {
        if (!pass) throw new Exception("Stock BMR: " + reason);
    }
}
