"""Compile actual low-BLM selection and final recheck blocks with synthetic native state."""
from pathlib import Path
import tempfile, subprocess
root=Path(__file__).resolve().parents[2]
s=(root/"src/DalamudPlugin/PvE/CasterAutoRotation.cs").read_text()
def section(a,b):
    start=s.index(a)
    return s[start:s.index(b,start)]
h=(Path(__file__).parent/"RouteHarness.cs.template").read_text()
h=h.replace("/*ACTUAL_SELECTION*/",section("blackRecoveryScope=new(actor.GameObjectId","else if (gcd)\n                {\n                    var polyglot").replace("return;","return (0, true);"))
h=h.replace("/*ACTUAL_FINAL*/",section("if (lowBlackStarved && choice.Row is XaiverBlackMageLowAoeRecovery.Transpose","var lowBlackCastMs").replace("return;","return (0, true);"))
native=root/"src/DalamudPlugin/PvE/XaiverBlackMageLowAoeRecovery.cs"
stubs=Path(__file__).parent/"NativeStubs.cs"
policy=root/"src/RotationEngine/RotationEngine.csproj"
with tempfile.TemporaryDirectory(prefix="blm-low-aoe-") as d:
    p=Path(d)
    p.joinpath("Program.cs").write_text(h)
    p.joinpath("Audit.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks></PropertyGroup><ItemGroup><Compile Include="{native}"/><Compile Include="{stubs}"/><ProjectReference Include="{policy}"/></ItemGroup></Project>')
    subprocess.run(["dotnet","run","--project",str(p/"Audit.csproj"),"--disable-build-servers"],check=True)
