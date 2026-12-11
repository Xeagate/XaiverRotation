using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverTopRaidPreview;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTopRaidPreviewTests
{
    public static void Run()
    {
        HelloWorldReplay();
        SuccessAndStaleEvents();
        FailureIsTerminal();
    }

    private static void Assert(bool value, string name)
    {
        if (!value) throw new Exception("TOP: " + name);
    }

    private static void HelloWorldReplay()
    {
        var runner = new Replay();
        Assert(!runner.Preview.BeginPull(733, 1), "wrong territory is refused");
        runner.Begin(1);
        Assert(runner.Cast(901, OmegaP3, HelloWorld) is null, "an unbound P3 actor must not start Hello World");
        runner.Target(901, OmegaP3, true);
        Assert(runner.Cast(902, OmegaP3, HelloWorld) is null, "wrong P3 instance");
        Assert(runner.Cast(901, OmegaP3, HelloWorld)?.Label == "Hello, World", "P3 opening cue");
        Assert(runner.Cast(901, OmegaP3, HelloWorld) is null, "duplicate P3 cast");
        Assert(runner.Cast(77, OmegaP3, TowerRed) is null, "tower source must be helper");
        Assert(runner.Cast(77, Helper, TowerRed)?.Action == TowerRed, "red tower actual cast");
        Assert(runner.Cast(78, Helper, TowerBlue)?.Action == TowerBlue, "blue tower actual cast");
        Assert(runner.Cast(77, Helper, RotRed) is null, "instant rot is not a cast start");
        Assert(runner.Effect(77, Helper, RotRed)?.Action == RotRed, "red rot actual effect");
        runner.ChangePlayer(true);
        Assert(runner.Effect(77, Helper, RotBlue) is null, "dead player receives no rot cue");
        runner.ChangePlayer(false);
        Assert(runner.Effect(77, Helper, RotBlue) is null, "revival does not replay consumed rot cue");
        Assert(runner.Cast(901, OmegaP3, CriticalError)?.Action == CriticalError && runner.Preview.HelloWorldActive,
            "critical cast marks observed reading; it is not effect resolution");
        runner.Effect(901, OmegaP3, CriticalError);
        Assert(!runner.Preview.HelloWorldActive, "actual Critical Error effect closes Hello World");
    }

    private static void SuccessAndStaleEvents()
    {
        var runner = new Replay();
        runner.Begin(3);
        runner.Trios();
        Assert(runner.Target(1003, AlphaOmega, true) is null, "early alpha must not prove P6");
        Assert(runner.Cast(501, OmegaP5, BlindFaith)?.Action == BlindFaith, "body cast is not pass");
        Assert(runner.Cast(501, OmegaP5, BlindFaithPass) is null, "pass action from wrong source ignored");
        Assert(runner.Cast(801, Helper, BlindFaithPass)?.Action == BlindFaithPass, "helper pass while body casting");
        Assert(runner.Preview.Stage == XaiverTopStage.WaitingForAlpha, "helper pass is not targetability");
        Assert(runner.Cast(1003, AlphaOmega, CosmoMemory) is null, "Cosmo before explicit targetability");
        Assert(runner.Target(1003, AlphaOmega, true) is null, "repeat of early targetability is not new evidence");
        runner.Target(1003, AlphaOmega, false);
        Assert(runner.Target(1003, AlphaOmega, true)?.Label == "P6 阿爾法歐米茄可打" &&
            runner.Preview.AlphaInstance == 1003, "new selectable state binds P6");
        Assert(runner.Target(1003, AlphaOmega, true) is null, "no repeated P6 ready cue");
        Assert(runner.Cast(1004, AlphaOmega, CosmoMemory) is null, "same OID but wrong actor");
        Assert(runner.Cast(1003, AlphaOmega, CosmoMemory)?.Action == CosmoMemory, "Cosmo from bound actor");
        Assert(runner.Cast(801, Helper, BlindFaithFail) is null &&
            runner.Preview.Stage == XaiverTopStage.Alpha, "delayed fail does not revert P6");
        runner.Preview.Stop();
        Assert(!runner.Preview.BeginPull(Territory, 3), "confirmed wipe requires strictly newer generation");
        runner.Begin(4);
        Assert(runner.Preview.Observe(new(3, 999, XaiverTopEventKind.Targetability, 1003, AlphaOmega, Targetable: true)) is null,
            "previous-pull event cannot mutate new run");
        runner.Trios();
        runner.Cast(501, OmegaP5, BlindFaith);
        runner.Cast(801, Helper, BlindFaithPass);
        Assert(runner.Target(1050, AlphaOmega, true) is not null, "fresh run arms and detects P6 normally");
    }

    private static void FailureIsTerminal()
    {
        var runner = new Replay();
        runner.Begin(1);
        runner.Trios();
        runner.Cast(501, OmegaP5, BlindFaith);
        Assert(runner.Cast(801, Helper, BlindFaithFail)?.Action == BlindFaithFail, "helper fail recorded");
        Assert(runner.Cast(801, Helper, BlindFaithPass) is null && runner.Target(1003, AlphaOmega, true) is null &&
            runner.Preview.Stage == XaiverTopStage.TransitionFailed, "fail cannot be overridden by stale pass/selectability");
    }

    private sealed class Replay
    {
        public XaiverTopRaidPreview Preview { get; } = new();
        private ulong pull, sequence;
        public void Begin(ulong next)
        {
            Assert(Preview.BeginPull(Territory, next), "begin pull");
            pull = next;
            sequence = 0;
        }
        public XaiverTopSignal? Target(ulong actor, uint oid, bool targetable) =>
            Preview.Observe(new(pull, ++sequence, XaiverTopEventKind.Targetability, actor, oid, Targetable: targetable));
        public XaiverTopSignal? Cast(ulong actor, uint oid, uint aid) =>
            Preview.Observe(new(pull, ++sequence, XaiverTopEventKind.CastStarted, actor, oid, aid));
        public XaiverTopSignal? Effect(ulong actor, uint oid, uint aid) =>
            Preview.Observe(new(pull, ++sequence, XaiverTopEventKind.Effect, actor, oid, aid));
        public void ChangePlayer(bool down) => Preview.Observe(new(pull, ++sequence,
            down ? XaiverTopEventKind.PlayerDown : XaiverTopEventKind.PlayerUp));
        public void Trios()
        {
            Target(301, OmegaP3, true);
            Target(501, OmegaP5, true);
            Assert(Cast(501, OmegaP5, Sigma) is null, "Sigma cannot precede Delta");
            foreach (var aid in new uint[] { Delta, Sigma, Omega })
            {
                Assert(Cast(501, OmegaP5, aid)?.Action == aid, "each ordered trio starts by seen cast");
                Assert(Cast(501, OmegaP5, aid) is null, "duplicate trio cast");
                var next = aid == Delta ? Sigma : aid == Sigma ? Omega : BlindFaith;
                Assert(Cast(501, OmegaP5, next) is null, "next trio/finish can’t skip its prior blackout");
                Target(501, OmegaP5, false);
                Assert(!Preview.P5Targetable, "blackout is not a pull reset");
                Assert(Target(999, OmegaP5, true) is null && !Preview.P5Targetable, "other actor cannot return P5");
                Assert(Target(501, OmegaP5, true) is not null && Preview.P5Targetable, "same P5 object truly returned");
            }
            Assert(Preview.Observe(new(pull, sequence - 1, XaiverTopEventKind.CastStarted, 501, OmegaP5, BlindFaith)) is null,
                "stale source sequence ignored");
        }
    }
}
