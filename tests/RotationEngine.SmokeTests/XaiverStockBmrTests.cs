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
        CheckNativeFullPreference();
        CheckAnimationLockLease();

    }

    private static void CheckNativeFullPreference()
    {
        bool Ready(bool known=true, bool external=false, string? effective="Full", string? configured="Full",
            string? slot="0", string? focus="False", string? follow="True", string? paused="False",
            string? preset="", bool conflicting=false, int? recommendation=0, bool navigating=false,
            bool destination=false, int? zones=0, int? special=0, bool move=false, bool safe=true,
            string? goal="Rear", ulong target=42) =>
            XaiverStockBmrPosition.NativeFullPreferenceAllowed(known, external, effective, configured, slot,
                focus, follow, paused, preset, conflicting, recommendation, navigating, destination,
                zones, special, move, safe, goal, target);
        Check(Ready() && Ready(goal:"Flank"), "native Full valid passive hints");
        Check(!Ready(known:false) && !Ready(external:true) && !Ready(effective:"PositionalOnly") &&
            !Ready(configured:"PositionalOnly") && !Ready(configured:null) && !Ready(slot:"1") &&
            !Ready(focus:"True") && !Ready(follow:"False") && !Ready(follow:null) &&
            !Ready(paused:"True") && !Ready(preset:"P") && !Ready(conflicting:true) &&
            !Ready(recommendation:1) && !Ready(recommendation:null) && !Ready(navigating:true) &&
            !Ready(destination:true) && !Ready(zones:1) && !Ready(zones:null) && !Ready(special:1) &&
            !Ready(special:null) && !Ready(move:true) && !Ready(safe:false) && !Ready(goal:null) &&
            !Ready(target:0), "native Full preserve ownership, hazard, motion and uncertainty");
        // Exact independent token; clearing our temporary preference preserves another owner's
        // later replacement, which BMR's Config.ClearTemporary implements by owner stack.
        var passive = new XaiverStockBmrPosition(); var stock = new XaiverStockBmrPosition();
        Check(passive.Owner != stock.Owner, "native Full separate owner");
        string? selected = "Any"; int clears = 0;
        Check(passive.Acquire("Rear",42,1,()=>selected,(owner,goal)=>{ selected=goal; return owner==passive.Owner; },
            _=>-1), "native Full acquire preference");
        selected="Flank";
        Check(passive.Release(owner=>{ clears++; return owner==passive.Owner ? 1 : -1; }) &&
            selected=="Flank" && clears==1, "native Full never clears later owner");
        Console.WriteLine("PASS: native Full passive owner preference, hazard/manual/path/unknown guards and exact cleanup");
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
