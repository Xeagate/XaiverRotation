from pathlib import Path
import csv,json,sys,tempfile,subprocess
root=Path(__file__).resolve().parents[2]
s=(root/'src/DalamudPlugin/Plugin.cs').read_text()
if len(sys.argv)>3 and sys.argv[3]=='old':
    s=subprocess.check_output(['git','show','ffe52a34:src/DalamudPlugin/Plugin.cs'],cwd=root,text=True)
a=s.index('private static bool BmrMechanicBlocksSubmission(')
b=s.index('private static bool OwnNativeStatusBlocksSubmission(',a)
gate=s[a:b]
# These genuine rows are pinned in the existing exact Action identity catalogue.
actions={9:19,25748:19,16465:21,36928:32,16147:37,25769:20,16479:22,2267:30,
         25782:34,36973:39,34608:41,36976:23,36981:31,36984:38,25797:25,
         25823:27,7529:35,34651:42,37009:24,37012:28,24314:40,25784:23,37015:28,7444:33,25808:27}
fixture=Path(sys.argv[2]) if len(sys.argv)>2 else Path(__file__).parent/'action-fixture.csv'
with fixture.open() as f:
    rows={int(r['#']):r for r in csv.DictReader(f) if int(r['#']) in actions}
data=[]
for row,job in actions.items():
    r=rows[row]
    def b(k):return r[k].lower()
    data.append(f'new Case({job}u,new Data({row}u,new Ref({r["ClassJob"]}u),new Ref({r["ClassJobCategory"]}u),new Ref({r["ActionCategory"]}u),{r["ClassJobLevel"]}u,{b("IsPlayerAction")},{b("IsRoleAction")},{b("IsPvP")}))')
template=(Path(__file__).parent/'Harness.cs.template').read_text()
bridge=(root/'src/DalamudPlugin/PvE/XaiverBossModPositionBridge.cs').read_text()
route=bridge[bridge.index('internal static class XaiverBossModRoute'):bridge.index('/// <summary>Switch provider only after cleanup')]
h=template.replace('/*GATE*/',gate).replace('/*ROWS*/',','.join(data)).replace('/*ACTUAL_ROUTE*/',route)
with tempfile.TemporaryDirectory(prefix='stock-bmr-morph-') as d:
 p=Path(d);p.joinpath('Program.cs').write_text(h)
 p.joinpath('Audit.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><Compile Include="{root}/src/DalamudPlugin/PvE/XaiverStockBmrActionHold.cs" Link="Native/XaiverStockBmrActionHold.cs"/><ProjectReference Include="{root}/src/RotationEngine/RotationEngine.csproj" /></ItemGroup></Project>')
 subprocess.run([sys.argv[1] if len(sys.argv)>1 else 'dotnet','run','--project',str(p/'Audit.csproj'),'-c','Release','--disable-build-servers'],check=True)
