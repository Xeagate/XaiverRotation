from pathlib import Path
p=Path(__file__).resolve().parent
s=(p/'../../src/DalamudPlugin/SettingsWindow.cs').read_text()
a=s.index('                var timing=configuration.MedicineTimingFor(previewJob);')
b=s.index('                if(timing==XaiverMedicineTiming.CooldownReady)',a)
(p/'RouteHarness.generated.cs').write_text('using Xaiver.Dalamud;\nusing XaiverRotation.Engine;\ninternal static partial class RouteHarness { internal static void Draw(Configuration configuration,uint previewJob){\n'+s[a:b]+'\nImGui.EndDisabled();\n}}\n')
s=(p/'../../src/DalamudPlugin/XaiverMachinistMedicine.cs').read_text()
u=s.index('    internal static IEnumerable<uint> AvailableRows(')
v=s.index('    // Check the actual effective 120 option',u)
x=s.index('    internal static bool BurstMode(')
y=s.index('    internal static bool TimedDue(',x)
a=s.index('    internal static unsafe bool CooldownDue(')
b=s.index('    internal static void AcceptedWindow',a)
(p/'NativeHarness.generated.cs').write_text('using Xaiver.Dalamud;\nusing XaiverRotation.Engine;\ninternal static partial class NativeHarness {\n'+s[u:v]+s[x:y]+s[a:b]+'}\n')
