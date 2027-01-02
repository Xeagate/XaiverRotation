"""Compile the actual three controller eligibility/dispatch gates, not a copied condition."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]
source = (root / "src/DalamudPlugin/PvE/CombatAutoRotation.cs").read_text(encoding="utf-8")


def section(start, end):
    i = source.index(start)
    return source[i:source.index(end, i)]


gate_start = source.index("    private static bool TankTargetlessEnabled(")
gate = source[gate_start:source.index(";", gate_start) + 1]
cold = section("            if (first == null && PickRotation(", "            var next = new XaiverAutoRun(")
assert cold.count("return;") == 1
cold = cold.replace("return;", "return false;")
activation = section("        if (current is null ? (!executor.AllowsTargetless", "        Plugin.Trace.Clear();")
warm = section("            else if (mitigationAnchor is not null && activeRotation == tank)", "            else if (supportSession)")
assert warm.count("else if") == 2
warm = warm.replace("else if", "if", 1)

harness = r'''
using XaiverRotation.Engine;

static class Plugin
{
    public static bool IsTraining, IsTeachingProbe;
    public static Settings? SavedJobOptionConfiguration = new();
}
sealed class Settings
{
    public HashSet<uint> AutoTankDefenseJobs = new();
    public HashSet<uint> Group = new(), Reprisal = new();
    public bool AutoTankRaidwideFor(uint job) => Group.Contains(job);
    public bool AutoReprisalFor(uint job) => Reprisal.Contains(job);
}
static class XaiverLiveDiagnostics
{
    public static void Record(uint job, XaiverDecisionStage stage, XaiverDecisionReason reason, string? detail = null) {}
}
sealed record NativeActor(ulong GameObjectId);
sealed class Adapter(bool allowsTargetless = false)
{
    public bool AllowsTargetless => allowsTargetless;
    public int MitigationCalls, OffensiveCalls;
    public NativeActor? LastTarget;
    public void Update(NativeActor actor, NativeActor? target, bool mitigationOnly = false)
    {
        LastTarget = target;
        if (mitigationOnly) MitigationCalls++; else OffensiveCalls++;
    }
}

sealed class Harness
{
    private readonly Adapter tank = new(), healer = new(true), melee = new();
    private Adapter activeRotation;
    private bool waitingForTarget;
    private string status = "";
    private readonly NativeActor actor = new(9);
    public Harness() { activeRotation = tank; }
    private Adapter PickRotation(uint job) => XaiverTankDefensePolicy.Supported(job) ? tank :
        job is 24 or 28 or 33 or 40 ? healer : melee;

    /*GATE*/

    private bool Cold(uint job, NativeActor? first)
    {
        var armed = new XaiverAutoRun(job, 9, 0, 986);
        waitingForTarget = false;
        /*COLD*/
        return !waitingForTarget;
    }

    private bool Activation(XaiverAutoRun candidate, NativeActor? current)
    {
        var executor = PickRotation(candidate.Job);
        /*ACTIVATION*/
        return true;
    }

    private bool Warm(uint job, NativeActor? mitigationAnchor = null)
    {
        var armed = new XaiverAutoRun(job, 9, 0, 986);
        activeRotation = PickRotation(job);
        tank.MitigationCalls = tank.OffensiveCalls = 0;
        tank.LastTarget = null;
        /*WARM*/
        Check(tank.OffensiveCalls == 0, "targetless controller never dispatches tank offense");
        Check(tank.MitigationCalls is 0 or 1, "at most one dispatch");
        if (tank.MitigationCalls == 1) Check(tank.LastTarget == mitigationAnchor, "no replacement target");
        return tank.MitigationCalls == 1;
    }

    static void Check(bool pass, string message)
    {
        if (!pass) throw new Exception(message);
        Console.WriteLine("PASS " + message);
    }

    public static void Main()
    {
        var h = new Harness();
        foreach (uint job in new uint[] {19, 21, 32, 37})
        {
            foreach (var mask in Enumerable.Range(0, 8))
            {
                var settings = Plugin.SavedJobOptionConfiguration = new();
                if ((mask & 1) != 0) settings.AutoTankDefenseJobs.Add(job);
                if ((mask & 2) != 0) settings.Group.Add(job);
                if ((mask & 4) != 0) settings.Reprisal.Add(job);
                // A different job's opted-in settings never grant the current actor permission.
                uint other = job == 19 ? 21u : 19u;
                settings.AutoTankDefenseJobs.Add(other); settings.Group.Add(other); settings.Reprisal.Add(other);
                bool expected = mask != 0;
                Check(TankTargetlessEnabled(job) == expected, $"policy job={job} mask={mask}");
                Check(h.Cold(job, null) == expected, $"cold targetless gate job={job} mask={mask}");
                Check(h.Activation(new(job, 9, 0, 986), null) == expected, $"activation job={job} mask={mask}");
                Check(h.Warm(job) == expected, $"warm targetless dispatch job={job} mask={mask}");
                // Existing selected-target route remains permitted even when defense switches are off.
                Check(h.Cold(job, new(12)) && h.Activation(new(job, 9, 12, 986), new(12)),
                    $"selected target unchanged job={job} mask={mask}");
            }
            Plugin.SavedJobOptionConfiguration = new() { Reprisal = new() { job } };
            Check(!h.Activation(new(job, 9, 2, 986), null) &&
                !h.Activation(new(job, 0, 0, 986), null) && !h.Activation(new(job, 9, 0, 0), null),
                $"invalid targetless identities job={job}");
            foreach (var training in new[] {true, false})
            {
                Plugin.IsTraining = training; Plugin.IsTeachingProbe = !training;
                Check(!TankTargetlessEnabled(job) && !h.Cold(job, null) && !h.Activation(new(job, 9, 0, 986), null) &&
                    !h.Warm(job), $"training/teaching remain blocked job={job} training={training}");
            }
            Plugin.IsTraining = Plugin.IsTeachingProbe = false;
            // Confirm an already-observed immune anchor keeps the existing mitigation-only route.
            Plugin.SavedJobOptionConfiguration = null;
            Check(!TankTargetlessEnabled(job) && !h.Cold(job, null) && !h.Warm(job), $"missing config job={job}");
            Check(h.Warm(job, new(12)), $"unchanged immune anchor job={job}");
        }
        Plugin.SavedJobOptionConfiguration = new() { Reprisal = new() {20, 24} };
        Check(!TankTargetlessEnabled(20) && !TankTargetlessEnabled(24), "non-tank settings cannot grant tank targetless");
        Check(!h.Cold(20, null) && !h.Activation(new(20, 9, 0, 986), null) && !h.Warm(20), "non-tank offense unchanged");
        Check(h.Cold(24, null) && h.Activation(new(24, 9, 0, 986), null), "healer support remains targetless");
        Console.WriteLine("PASS actual controller predicate, cold gate, activation and existing warm mitigation-only dispatch");
    }
}
'''
for token, body in {"/*GATE*/": gate, "/*COLD*/": cold, "/*ACTIVATION*/": activation, "/*WARM*/": warm}.items():
    assert harness.count(token) == 1
    harness = harness.replace(token, body)
with tempfile.TemporaryDirectory(prefix="tank-targetless-controller-") as d:
    p = Path(d)
    (p / "Program.cs").write_text(harness, encoding="utf-8")
    (p / "Controller.csproj").write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
        '<TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>'
        '<Nullable>enable</Nullable></PropertyGroup><ItemGroup>'
        f'<ProjectReference Include="{root / "src/RotationEngine/RotationEngine.csproj"}"/>'
        '</ItemGroup></Project>', encoding="utf-8")
    subprocess.run(["dotnet", "run", "--project", str(p / "Controller.csproj"), "--disable-build-servers"], check=True)
