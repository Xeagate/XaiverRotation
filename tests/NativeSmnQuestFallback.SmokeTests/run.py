from pathlib import Path
import tempfile, subprocess
root=Path(__file__).resolve().parents[2]
s=(root/"src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text()
def section(a,b):
 start=s.index(a);return s[start:s.index(b,start)]
h=(Path(__file__).parent/"Harness.cs.template").read_text()
h=h.replace("/*ACTUAL_CASE*/",section("case 27:\n","case 35:").replace("return;","return 0;"))
h=h.replace("/*ACTUAL_OWN*/",section("float OwnTime(uint status)", "bool IsAdjusted(string root"))
h=h.replace("/*ACTUAL_ROOT*/",section("var singleRoot = job == 27","var referenceName = job == 35"))
h=h.replace("/*ACTUAL_FINAL*/",section("if (smnQuestRuinFallback && choice.Row == 172","if (!choice.Valid || !Plugin.AllowsSkill(choice.Row)").replace("return;","return 0;"))
h=h.replace("/*ACTUAL_HELPERS*/",section("private unsafe bool SummonerQuestFallback","private readonly record struct Spell"))
with tempfile.TemporaryDirectory(prefix="smn-quest-") as d:
 p=Path(d)
 p.joinpath("Program.cs").write_text(h)
 project=root/"src/RotationEngine/RotationEngine.csproj"
 p.joinpath("Audit.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><ProjectReference Include="{project}" /></ItemGroup></Project>')
 subprocess.run(["dotnet","run","--project",str(p/"Audit.csproj"),"--disable-build-servers"],check=True)
