using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

internal static class UcobOutputWindowSmoke
{
    static void Check(bool v,string message){if(!v)throw new InvalidOperationException(message);}
    internal static void Run()
    {
        var(draft,_)=ReadDraftFile(Path.Combine(AppContext.BaseDirectory,"drk-v3-layout.json"));
        var plan=draft.Validate();
        var untouched=draft.ToJson();
        const ulong self=9,twin=101,nael=102,baha=103;
        const uint T=XaiverUcobRaidPreview.Twintania,N=XaiverUcobRaidPreview.Nael,B=XaiverUcobRaidPreview.Bahamut;
        const long origin=1_000_000;
        var context=new XaiverTimelineContext(self,32,733);
        foreach(long delay in new long[]{0,95_000})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);Check(pb.Arm(context,false),"Original V3 arm read-only.");
            long at=0;
            XaiverUcobActor Boss(XaiverNativeDamageObservation gate= XaiverNativeDamageObservation.Eligible,uint cast=0,long onset=-1,bool action=true,ulong instance=baha)
                =>new(instance,B,gate!=XaiverNativeDamageObservation.Untargetable,false,cast,onset,NativeCastLength:cast==0?0:4000,
                    NativeActionCast:cast!=0&&action,DamageObservation:gate);
            void Frame(params XaiverUcobActor[] actors)
            {
                pb.Observe(context,true,origin+at);pb.ObserveUcobRaid(actors,false,false);pb.Process();at+=100;
                Check(pb.NextLiveSkill() is null&&pb.UcobOutputWindow.RemainingUntilStopMs is null,"Do not grant or forecast a live action.");
            }
            Frame(new XaiverUcobActor(twin,T,true,false,0,-1));Frame(new XaiverUcobActor(nael,N,true,false,0,-1));
            for(long i=0;i<delay;i+=100)Frame(new XaiverUcobActor(nael,N,true,false,0,-1));
            long open=at;Frame(Boss());
            Check(pb.UcobOutputWindow.OpenedAt==open&&pb.UcobOutputWindow.Current==XaiverUcobObservedOutputWindow.Status.Eligible,"Actual P3 entrance, not first FF Logs action.");
            long onset=at;
            for(int i=0;i<42;i++)Frame(Boss(cast:9954,onset:onset));
            long stop=at;Frame(Boss(XaiverNativeDamageObservation.Untargetable));
            Check(pb.UcobOutputWindow.History.Single() is { } first&&first.OpenedAt==open&&
                first.LastEligibleAt==stop-100&&first.StopObservedAt==stop&&first.Trio?.Cast==9954&&
                first.StopKind==XaiverUcobObservedOutputWindow.Status.VerifiedTrioUntargetable&&first.ReturnedAt is null,
                "Only the actual observed stop establishes a bounded historical interval after exact trio.");
            for(int i=0;i<100;i++)Frame(Boss(XaiverNativeDamageObservation.Untargetable));
            long back=at;Frame(Boss());
            Check(pb.UcobOutputWindow.History.Single().ReturnedAt==back&&pb.UcobOutputWindow.OpenedAt==back,
                "Observed same-instance return opens following interval, independent of fixed seconds.");
            Frame(Boss());long immune=at;Frame(Boss(XaiverNativeDamageObservation.ConfirmedImmune));
            Check(pb.UcobOutputWindow.History.Count==2&&pb.UcobOutputWindow.History[1].StopObservedAt==immune&&
                pb.UcobOutputWindow.History[1].StopKind==XaiverUcobObservedOutputWindow.Status.ConfirmedImmune&&
                pb.UcobOutputWindow.History[1].Trio is null,"Selectable immunity is distinct from untargetability/trio.");
            Frame(Boss()); // confirmed immunity removed; opens another interval
            Frame(Boss(XaiverNativeDamageObservation.Untargetable)); // no verified trio
            Check(pb.UcobOutputWindow.Current==XaiverUcobObservedOutputWindow.Status.OtherUntargetable&&
                pb.UcobOutputWindow.History.Count==2,"Unclassified departure does not create a verified finite interval.");
            Frame(Boss());
            Check(pb.UcobOutputWindow.OpenedAt is null,"Unclassified return is only a positive sample, not proven start.");
            at+=500;Frame(Boss());Check(pb.UcobOutputWindow.OpenedAt is null,"Observation gap must not become a known return.");
            pb.OnDutyWipe(false);
            Check(pb.UcobOutputWindow.History.Count==0&&pb.UcobOutputWindow.Current==XaiverUcobObservedOutputWindow.Status.Unknown,
                "Wipe drops historical/current evidence with that pull.");
        }
        foreach(bool actualAction in new[]{true,false})
        {
            var pb=new XaiverTimelinePlayback();pb.Load(plan);Check(pb.Arm(context,false),"Second pull.");
            long at=0;
            void Frame(params XaiverUcobActor[] actors)
            {pb.Observe(context,true,origin+at);pb.ObserveUcobRaid(actors,false,false);pb.Process();at+=100;}
            XaiverUcobActor Sample(XaiverNativeDamageObservation gate,uint cast=0,long start=-1,ulong instance=baha)
                =>new(instance,B,gate!=XaiverNativeDamageObservation.Untargetable,false,cast,start,NativeCastLength:cast==0?0:4000,
                    NativeActionCast:cast!=0&&actualAction,DamageObservation:gate);
            Frame(new XaiverUcobActor(twin,T,true,false,0,-1));Frame(new XaiverUcobActor(nael,N,true,false,0,-1));Frame(Sample(XaiverNativeDamageObservation.Eligible));
            long onset=at;for(int i=0;i<40;i++)Frame(Sample(XaiverNativeDamageObservation.Eligible,9955,onset));
            Frame(Sample(XaiverNativeDamageObservation.Untargetable));
            Check(actualAction?pb.UcobOutputWindow.History.Count==1:pb.UcobOutputWindow.History.Count==0,
                "Only native Action type establishes source-pinned trio stop.");
            if(actualAction)
            {
                // Object table lost, then same instance appears: no false continuity.
                at+=500;Frame();Frame(Sample(XaiverNativeDamageObservation.Eligible));
                Check(pb.UcobOutputWindow.History.Single().ReturnedAt is null&&pb.UcobOutputWindow.OpenedAt is null,
                    "Missing actors/poll gap cannot reconstruct return.");
                Frame(Sample(XaiverNativeDamageObservation.Eligible),Sample(XaiverNativeDamageObservation.Eligible,instance:baha+1));
                Check(pb.UcobOutputWindow.Current==XaiverUcobObservedOutputWindow.Status.Unknown,"Ambiguous actor invalidates positive gate.");
            }
        }
        {
            var raid=new XaiverUcobRaidPreview();
            // Raw observer path: duplicate and reversed timestamps cannot create
            // boundaries or carry a proven open interval across uncertainty.
            void Frame(long at,params XaiverUcobActor[] actors)=>raid.Observe(at,actors,false,false,false);
            XaiverUcobActor Bahamut(XaiverNativeDamageObservation gate,uint cast=0,long start=-1)
                =>new(baha,B,gate!=XaiverNativeDamageObservation.Untargetable,false,cast,start,NativeCastLength:cast==0?0:4000,
                    NativeActionCast:cast!=0,DamageObservation:gate);
            Frame(0,new XaiverUcobActor(twin,T,true,false,0,-1));Frame(100,new XaiverUcobActor(nael,N,true,false,0,-1));
            Frame(200,Bahamut(XaiverNativeDamageObservation.Eligible));
            Frame(200,Bahamut(XaiverNativeDamageObservation.ConfirmedImmune));
            Check(raid.ReadOutputWindow(200).History.Count==0&&raid.ReadOutputWindow(200).OpenedAt==200,
                "Duplicate frame cannot manufacture immunity boundary.");
            Frame(150,Bahamut(XaiverNativeDamageObservation.Untargetable));
            Check(raid.ReadOutputWindow(200).Current==XaiverUcobObservedOutputWindow.Status.Unknown,
                "Out-of-order sample loses read-only window continuity.");
            Frame(300,Bahamut(XaiverNativeDamageObservation.Eligible));
            Check(raid.ReadOutputWindow(300).OpenedAt is null,"Positive resampling is not a real new opening.");
            Frame(400,Bahamut(XaiverNativeDamageObservation.Unknown));
            Check(raid.ReadOutputWindow(400).Current==XaiverUcobObservedOutputWindow.Status.Unknown,
                "Targetable without confirmed eligibility cannot be treated as damage window.");
        }
        {
            var raid=new XaiverUcobRaidPreview();
            long at=0;
            void Frame(params XaiverUcobActor[] actors){raid.Observe(at,actors,false,false,false);at+=100;}
            XaiverUcobActor Boss(XaiverNativeDamageObservation gate,uint cast=0,long start=-1)
                =>new(baha,B,gate!=XaiverNativeDamageObservation.Untargetable,false,cast,start,NativeCastLength:cast==0?0:4000,
                    NativeActionCast:cast!=0,DamageObservation:gate);
            Frame(new XaiverUcobActor(twin,T,true,false,0,-1));Frame(new XaiverUcobActor(nael,N,true,false,0,-1));
            Frame(Boss(XaiverNativeDamageObservation.Eligible));
            long onset=at;for(int i=0;i<40;i++)Frame(Boss(XaiverNativeDamageObservation.Eligible,9959,onset));
            Frame(Boss(XaiverNativeDamageObservation.Untargetable));
            Check(raid.ReadOutputWindow(at).History.Single().Trio?.Cast==9959,"Grand Octet observed native stop.");
            Frame(new XaiverUcobActor(twin+10,T,true,false,0,-1),
                new XaiverUcobActor(nael+10,N,true,false,0,-1),Boss(XaiverNativeDamageObservation.Eligible));
            Check(raid.Phase==4&&raid.ReadOutputWindow(at).History.Single().ReturnedAt is null&&
                raid.ReadOutputWindow(at).Current==XaiverUcobObservedOutputWindow.Status.Unknown,
                "Grand Octet into actual P4 cannot invent a P3 same-boss return even if Bahamut selectable.");
        }
        Check(plan.UcobDrkStAssignments.Count==23&&plan.UcobDrkChartAnchors.Count==8&&plan.UcobDrkReferenceCueCount==68&&
            draft.ToJson()==untouched,"No original graph or execution configuration changes.");
        Console.WriteLine("PASS: UCoB P3 observed damage eligibility/immune/trio unavailable and return, fast/slow phase, actor/gap/unknown/wipe and no future output claim.");
    }
}
