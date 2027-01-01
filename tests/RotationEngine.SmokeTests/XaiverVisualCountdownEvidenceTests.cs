using XaiverRotation.Engine;
namespace XaiverRotation.SmokeTests;
internal static class XaiverVisualCountdownEvidenceTests
{
    internal static void Run()
    {
        void Need(bool ok,string why){if(!ok)throw new Exception("Visual countdown: "+why);}
        var e=new XaiverVisualCountdownEvidence();
        Need(e.Read(true,true,false,0,0,12,13,1000).Active,"native active");
        Need(e.Read(true,false,true,20,30,12,12.5f,1100).Active,"party visible native decrease");
        Need(!e.Read(true,false,true,0,30,12,12.5f,1200).Active,"missing addon");
        Need(!e.Read(true,false,true,20,0,12,12.5f,1300).Active,"missing initiator");
        e.Reset();
        Need(!e.Read(true,false,true,20,30,29,30-0f+99,2000).Active,"first ambiguous sample");
        Need(e.Read(true,false,true,20,30,28.9f,129,2050).Active,"native consecutive motion");
        Need(!e.Read(true,false,true,20,30,28.9f,129,2501).Active,"stalled motion expires");
        Need(!e.Read(true,false,true,21,30,28.5f,129,2550).Active,"changed addon resets");
        Need(!e.Read(true,false,true,21,31,28.4f,129,2600).Active,"changed initiator resets");
        Need(!e.Read(true,false,false,21,31,28.3f,28.4f,2650).Active,"hidden native stale data refused");
        Need(!e.Read(false,false,false,0,0,0,0,2700).Available,"missing native not idle proof");
        Need(e.Read(true,false,true,0,0,float.NaN,0,2750).NativeBusy,"unknown visible not idle proof");
        Need(!e.Read(true,false,false,0,0,0,0,2800).NativeBusy,"actual idle arms");
        Console.WriteLine("PASS display-only active and proven visible party countdown, 13 scope/sample cases.");
    }
}
