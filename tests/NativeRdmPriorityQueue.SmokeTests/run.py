from pathlib import Path
import tempfile,subprocess,sys
root=Path(__file__).resolve().parents[2]
args=sys.argv[2:]
if '--baseline-root' in args:
    i=args.index('--baseline-root');root=Path(args[i+1]).resolve();del args[i:i+2]
s=(root/'src/DalamudPlugin/PvE/CasterAutoRotation.cs').read_text()
def section(a,b):
    start=s.index(a);return s[start:s.index(b,start)]
h=(Path(__file__).parent/'Route.cs.template').read_text()
h=h.replace('/*ACTUAL_RED*/',section('case 35:\n','                else\n                {\n                    var embolden = Around("Embolden");').replace('return;','return 0;')+'break;')
h=h.replace('/*ACTUAL_HELPERS*/',section('    private bool RowMatches(', '    private readonly record struct Spell'))
h=h.replace('/*ACTUAL_OWN*/',section('        float OwnTime(uint status)', '        float? EnabledRecast('))
h=h.replace('/*ACTUAL_TO*/',section('        Spell To(string a,', '        var mp ='))
with tempfile.TemporaryDirectory(prefix='rdm-priority-audit-') as d:
    p=Path(d);p.joinpath('Program.cs').write_text(h)
    p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><AllowUnsafeBlocks>true</AllowUnsafeBlocks><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj" /></ItemGroup></Project>')
    subprocess.run([sys.argv[1],'run','--project',str(p/'Audit.csproj'),'-c','Release','--',str(Path(__file__).parent/'admitted.tsv'),*args],check=True)
