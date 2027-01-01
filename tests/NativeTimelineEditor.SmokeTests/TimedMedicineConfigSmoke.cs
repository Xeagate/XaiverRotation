using System.Text.Json;
using XaiverRotation.Engine;
using Xaiver.Dalamud;
internal static class TimedMedicineConfigSmoke
{
    public static void Run()
    {
        static void Need(bool value,string what){if(!value)throw new Exception("timed config "+what);}
        var cfg=JsonSerializer.Deserialize<Configuration>("{}")!;
        Need(!cfg.TimedMedicineFor(32)&&cfg.TimedMedicinePlanFor(32)==null,"legacy defaults to observed");
        cfg.TimedMedicineJobs.Add(32);cfg.TimedMedicinePlans[32]=new(10,280,550);
        cfg.TimedMedicineJobs.Add(31);cfg.TimedMedicinePlans[31]=new(0,270,-1);
        var copy=JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(cfg))!;
        Need(copy.TimedMedicineFor(32)&&copy.TimedMedicinePlanFor(32)==new XaiverTimedMedicinePlan(10,280,550),"three timestamps");
        Need(copy.TimedMedicineFor(31)&&copy.TimedMedicinePlanFor(31)==new XaiverTimedMedicinePlan(0,270,-1),"two timestamps");
        Need(!copy.TimedMedicineFor(19)&&copy.TimedMedicinePlanFor(19)==null,"per job independent");
        var nullOld=JsonSerializer.Deserialize<Configuration>("""{"TimedMedicineJobs":null,"TimedMedicinePlans":null}""")!;
        Need(!nullOld.TimedMedicineFor(32)&&nullOld.TimedMedicinePlanFor(32)==null,"null safe");
        Need(cfg.MedicineTimingFor(19)==XaiverMedicineTiming.Burst,"legacy burst mode");
        cfg.SetMedicineTiming(32,XaiverMedicineTiming.CooldownReady);
        Need(cfg.CooldownMedicineFor(32)&&!cfg.TimedMedicineFor(32)&&cfg.TimedMedicinePlanFor(32)!=null,"cooldown selected; saved elapsed plan retained");
        copy=JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(cfg))!;
        Need(copy.MedicineTimingFor(32)==XaiverMedicineTiming.CooldownReady&&copy.MedicineTimingFor(31)==XaiverMedicineTiming.Elapsed,"mode persisted per job");
        copy.SetMedicineTiming(32,XaiverMedicineTiming.Elapsed);
        Need(copy.TimedMedicineFor(32)&&!copy.CooldownMedicineFor(32),"elapsed replaces cooldown");
        copy.SetMedicineTiming(32,XaiverMedicineTiming.Burst);
        Need(!copy.TimedMedicineFor(32)&&!copy.CooldownMedicineFor(32),"burst replaces both");
        copy.SetMedicineTiming(36,XaiverMedicineTiming.CooldownReady);
        Need(!copy.CooldownMedicineFor(36),"limited job rejected");
        nullOld.SetMedicineTiming(32,XaiverMedicineTiming.CooldownReady);
        Need(nullOld.CooldownMedicineFor(32),"null legacy migration");
        nullOld.TimedMedicineJobs.Add(32);Need(!nullOld.CooldownMedicineFor(32),"malformed overlap conservatively keeps existing elapsed mode");
        Console.WriteLine("PASS timed medicine actual config legacy default, 2/3 timestamps, per job, null roundtrip.");
    }
}
