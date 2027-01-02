// SPDX-License-Identifier: AGPL-3.0-only
// Integration of xozpLe4f DebuffBand / CountdownFlare original renderers.
// Copyright and corresponding source notices: BuiltInVisualSources/*.
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Services;
using Lumina.Data.Files;
using Xaiver.VisualCompanions;
using XaiverRotation.Engine;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using DebuffBand;
using DebuffBand.Drawing;
using DebuffBand.Reading;
using CountdownFlare.Drawing;
using CountdownFlare.Reading;
using DSettings = DebuffBand.Settings;
using CSettings = CountdownFlare.Settings;
using StatusSheet = Lumina.Excel.Sheets.Status;

namespace Xaiver.Dalamud;

// Intentionally not a Dalamud plugin, command, IPC subscriber or independent window system.
// Rotation owns the only saved configuration and event lifecycle.
internal sealed class XaiverBuiltInVisuals : IDisposable
{
    private readonly Configuration cfg;
    private readonly DSettings debuff;
    private readonly CSettings countdown;
    private readonly BuiltInVisualPosition position = new();
    private readonly BuiltInCountdownGate countGate = new();
    private readonly XaiverVisualCountdownEvidence countEvidence = new();
    private readonly CountdownDisplaySync countDisplay = new();
    private readonly DebuffTracker tracker = new(BandList.LeavingMs);
    private readonly DebuffTracker sampleDebuffs = new(BandList.LeavingMs);
    private readonly TimelineCueRows timelineRows = new();
    private readonly TimelineCueRows sampleTimeline = new();
    private readonly CountTracker count = new();
    private readonly CountTracker sampleCount = new();
    private readonly SoundCue cue = new();
    private readonly DebuffBand.ErrorBreaker breaker = new();
    private readonly SeenDebuff[] sampleBuffer = new SeenDebuff[16];
    private VisualFrame frame = VisualFrame.Off;
    private DebuffBook? book;
    private DebuffReader? reader;
    private XaiverCjkBandFonts? fonts, timelineFonts;
    private BandList? debuffList, timelineList, sampleTimelineList;
    private CountView? countView;
    private StandardCount? standard;
    private BuiltInVisualLane preview;
    private long sampleSince, sampleEnd, lastPanel;
    private bool initialized, disposed, warned, hadReadScope, externalDebuff, externalCountdown, externalEngageTimer;
    private long nextExternalCheck;
    private string? failure;
    private string countDiagnostic="等待原生倒數資料";
    private string countRenderDiagnostic="尚無即時倒數畫面";
    private static readonly string[] BandNames = ["金屬銘牌", "星芒", "齒輪", "線條"];
    private static readonly string[] CountNames = ["簡潔數字", "旋轉弧光", "光能核心", "時鐘錶盤", "金屬撞擊", "靜謐光影"];
    private static readonly string[] FontNames = ["自動", "石碑", "魔導書", "角形", "圓體", "像素"];
    private static readonly string[] ColorNames = ["自動", "天青", "紫羅蘭", "金", "藍", "紅", "銀"];

    internal XaiverBuiltInVisuals(Configuration configuration)
    {
        cfg = configuration;
        debuff = Load<DSettings>(cfg.BuiltInDebuffSettings);
        countdown = CountdownDisplaySettings.Load(cfg.BuiltInCountdownSettings);
        debuff.Repair(); countdown.Repair();
        debuff.HideStandard = false; // Never hook native combat/status text.
        countdown.HideText = false;
    }

    private static T Load<T>(string? value) where T : class, new()
    {
        try { return !string.IsNullOrWhiteSpace(value) && value.Length <= 65_536 ? JsonSerializer.Deserialize<T>(value) ?? new() : new(); }
        catch (Exception) { return new(); }
    }

    private bool Save()
    {
        var before = (cfg.BuiltInDebuffSettings, cfg.BuiltInCountdownSettings);
        try
        {
            cfg.BuiltInDebuffSettings = JsonSerializer.Serialize(debuff);
            cfg.BuiltInCountdownSettings = JsonSerializer.Serialize(countdown);
            cfg.Save(); failure = null; return true;
        }
        catch (Exception ex)
        {
            (cfg.BuiltInDebuffSettings, cfg.BuiltInCountdownSettings) = before;
            failure = "儲存失敗，請重試"; Plugin.Log.Error(ex,"Built-in visual settings save failed"); return false;
        }
    }

    private static bool Alive => Plugin.ObjectTable.LocalPlayer is { CurrentHp: > 0 } && !Plugin.Condition[ConditionFlag.Unconscious];
    private bool SafeVisualScope => !disposed && !breaker.Tripped &&
        BuiltInVisualGate.CanRead(cfg.BuiltInVisualEnabled,XaiverOverlayVisibilityCondition.InGame,Plugin.ClientState.IsPvP,
            Plugin.ClientState.IsGPosing,Plugin.Transitioning,Plugin.ViewingCutscene,Alive,false);
    private bool Allowed => SafeVisualScope && !Plugin.IsTraining;
    private bool CanEdit => !disposed && !breaker.Tripped &&
        BuiltInVisualGate.CanEdit(cfg.BuiltInVisualEnabled,XaiverOverlayVisibilityCondition.InGame,Plugin.ClientState.IsPvP,
            Plugin.ClientState.IsGPosing,Plugin.Transitioning,Plugin.ViewingCutscene,Alive,Plugin.Condition[ConditionFlag.InCombat]);

    private bool Combat => Plugin.Condition[ConditionFlag.InCombat];
    private bool CanEditLane(BuiltInVisualLane lane) => !disposed && !breaker.Tripped &&
        BuiltInVisualGate.CanPosition(lane,cfg.BuiltInVisualTimeline&&debuff.Enabled,cfg.BuiltInVisualEnabled,
            XaiverOverlayVisibilityCondition.InGame,Plugin.ClientState.IsPvP,Plugin.ClientState.IsGPosing,
            Plugin.Transitioning,Plugin.ViewingCutscene,Alive,Combat,Plugin.IsTraining);
    private bool CanEditActive => position.Active ? CanEditLane(position.Lane) : CanEdit;
    private bool LiveTimelinePlacement => BuiltInVisualGate.LiveTimelinePlacement(position.Active,position.Lane,Combat,CanEditActive);
    private bool SuppressesLive => BuiltInVisualGate.SuppressesLive(position.Active,LiveTimelinePlacement,preview!=BuiltInVisualLane.None);

    // Use the original renderer, texture assets, exact drawing/animation math and game status book.
    // Creation is lazy; the default OFF state requests no fonts, textures or native lifecycle hooks.
    private void Ensure()
    {
        if (initialized || disposed) return;
        try
        {
        var pi=Plugin.PluginInterface; var data=Plugin.DataManager; var textures=Plugin.Textures;
        DebuffBand.Words.Use(debuff.Language,data.Language==ClientLanguage.Japanese);
        CountdownFlare.Words.Use(countdown.Language,data.Language==ClientLanguage.Japanese);
        book = new DebuffBook(data.GetExcelSheet<StatusSheet>());
        reader = new DebuffReader(book);
        tracker.IsMuted=id=>debuff.Hidden.Contains(book.KindOf(id));
        // Timeline hints are authored in Traditional Chinese regardless of the client language.
        // The native status lane keeps its Japanese game face; Chinese clients use the CJK glyph fallback.
        fonts = new XaiverCjkBandFonts(pi.UiBuilder, data.Language.ToString().StartsWith("Chinese", StringComparison.OrdinalIgnoreCase));
        timelineFonts = new XaiverCjkBandFonts(pi.UiBuilder, true);
        Func<uint,IDalamudTextureWrap?> iconOf=icon=>icon!=0&&textures.TryGetFromGameIcon(new GameIconLookup(icon,hiRes:true),out var picture)?picture.GetWrapOrDefault():null;
        BandList NewList(XaiverCjkBandFonts f,Func<uint,DebuffInfo?>? resolve=null)=>new(book,f,iconOf,
            icon=>ReadIcon(data,icon),
            (sheet,token)=>textures.CreateFromRawAsync(RawImageSpecification.Rgba32(sheet.Width,sheet.Height),sheet.Rgba,"Xaiver original combat art",token),
            ex=>Plugin.Log.Error(ex,"Original combat art preparation failed"),resolve);
        debuffList=NewList(fonts); timelineList=NewList(timelineFonts,timelineRows.Find);
        sampleTimelineList=NewList(timelineFonts,sampleTimeline.Find);
        countView=new CountView(Path.Combine(pi.AssemblyLocation.DirectoryName!,"VisualAssets","CountdownFlare"),
            (sheet,token)=>textures.CreateFromRawAsync(RawImageSpecification.Rgba32(sheet.Width,sheet.Height),sheet.Rgba,"Xaiver original countdown",token),
            ex=>Plugin.Log.Error(ex,"Original countdown image preparation failed"));
        initialized=true;
        }catch{ReleaseResources();throw;}
    }

    private static IconPixels? ReadIcon(IDataManager data,uint icon)
    {
        if(icon==0)return null;
        var path=$"ui/icon/{icon/1000*1000:D6}/{icon:D6}_hr1.tex";
        return data.FileExists(path)&&data.GetFile<TexFile>(path) is {} file?new IconPixels(file.ImageData,file.Header.Width,file.Header.Height):null;
    }
    private static uint ActionIcon(uint id)=>id!=0&&Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(id,out var a)?a.Icon:0u;
    private float ListScale=>Math.Clamp(ImGuiHelpers.GlobalScale*debuff.Size/100f,.25f,5f);

    // Build data in the host framework update (after timeline playback updated), no
    // JSON round trip, IPC or executor authority. Live timeline cues have their own IDs.
    private void CheckExternalOriginals(long now)
    {
        if(now<nextExternalCheck)return;
        nextExternalCheck=now+1000;
        // A separately installed original author plugin cannot be controlled by this host.
        // Do not race a second native countdown cover or double the real status lanes.
        // Loading alone does not prove its timer is enabled; Xaiver's own countdown
        // checkbox remains authoritative for observation and complementary drawing.
        var loaded=Plugin.PluginInterface.InstalledPlugins.Where(p=>p.IsLoaded).Select(p=>p.InternalName).ToHashSet(StringComparer.Ordinal);
        externalDebuff=loaded.Contains("DebuffBand");
        externalEngageTimer=loaded.Contains("EngageTimer");
        externalCountdown=loaded.Any(CountdownDisplaySettings.IsExternalCountdown);
    }
    private VisualFrame Capture(long now)
    {
        if(!SafeVisualScope)return VisualFrame.Off;
        var timeline=Allowed&&cfg.BuiltInVisualTimeline&&debuff.Enabled;
        var cues=timeline&&Plugin.Condition[ConditionFlag.InCombat]?
            Plugin.TimelinePlayback.ActiveNotices(now,4).Where(r=>!string.IsNullOrWhiteSpace(r.Key)&&r.Key.Length<=128&&
                !string.IsNullOrWhiteSpace(r.Title)&&r.Title.Length<=256&&r.Detail is not null&&r.Detail.Length<=1024&&r.RemainingMs is >0 and <=4500)
                .GroupBy(r=>r.Key,StringComparer.Ordinal).Select(g=>g.First()).Take(4)
                .Select(r=>new VisualCue(r.Key,r.Title,r.Detail,r.IconAction,r.RemainingMs)).ToArray():[];
        return new(1,now,Allowed&&cfg.BuiltInVisualDebuffs&&debuff.Enabled&&!externalDebuff,timeline,CountdownDisplaySettings.LiveEnabled(cfg.BuiltInVisualCountdown,countdown.Enabled),cues);
    }

    internal bool OwnsTimeline => cfg.BuiltInVisualEnabled&&cfg.BuiltInVisualTimeline&&
        initialized&&!breaker.Tripped&&Allowed&&frame.Timeline&&BuiltInVisualGate.Fresh(frame.Tick,Environment.TickCount64)&&timelineList?.Ready==true;

    internal void Update(long now)
    {
        if(disposed)return;
        try
        {
            if(!CanEditActive || now-lastPanel>500){position.Cancel();StopPreview();}
            if(!SafeVisualScope)
            {
                if(hadReadScope)countGate.Unsafe();
                hadReadScope=false; ClearLive();return;
            }
            if(!initialized)return;
            CheckExternalOriginals(now);
            hadReadScope=true;
            frame=Capture(now);
            timelineRows.Update(frame,now,ActionIcon);
            if(frame.Debuffs&&Plugin.ObjectTable.LocalPlayer is {} me)
            {
                BandLook.Apply(debuff,tracker);tracker.Update(reader!.Read(me),now);
                foreach(var change in tracker.Events)
                    if(change.Change==DebuffChange.Added)debuff.Remember(book!.KindOf(change.Id));
            }
            else tracker.Clear();
            if(frame.Countdown)
            {
                var raw=ReadNativeCountdown();
                var native=ReadVisualCountdown(raw,now);

                var seen=new SeenCount(native.Active,native.Left,native.Before,native.Showing);
                // Unknown/missing data must not arm the next countdown across a transition.
                if(native.Available && countGate.Accept(native.NativeBusy))
                {
                    countDisplay.Observe(raw,native.Active,now);
                    count.Update(seen,now);
                    if(Finished(count,now))count.Clear();
                }
                else {countDisplay.Clear();count.Clear();}
                if(now-lastPanel<=500)countDiagnostic=raw.Available?$"原生讀值 {raw.Left:F2}s｜Active:{raw.Active} Showing:{raw.Showing}｜已識別:{raw.Addon!=0&&raw.Initiator!=0}｜有效:{native.Active}｜等待新倒數:{countGate.Blocked}｜階段:{count.Phase}":"原生倒數 Agent 尚無資料";
                if(SuppressesLive)cue.Update(false,0,countdown.From);
                else
                {
                    var soundLeft=countDisplay.Left(raw,now);
                    if(cue.Update(soundLeft.HasValue,soundLeft??0f,countdown.From)&&countdown.Sound)
                        _=SoundCue.Play();
                }
            }
            else {countDiagnostic="Xaiver 開戰倒數未啟用";countEvidence.Reset();countDisplay.Clear();count.Clear();cue.Update(false,0,countdown.From);}
            if(!frame.Countdown||!countdown.HideStandard||count.Phase==CountPhase.Cancelled||SuppressesLive)
                standard?.Release();
            else standard?.Check();
        }
        catch(Exception ex){Fault(ex,now);}
    }

    private static unsafe CountdownNativeSample ReadNativeCountdown()
    {
        var agent=AgentCountDownSettingDialog.Instance();
        return agent==null ? default : new(true,agent->Active,agent->ShowingCountdown,agent->CountdownAddonId,
            agent->InitiatorId,agent->TimeRemaining,agent->PrevTimeRemaining);
    }
    private XaiverVisualCountdownEvidence.Sample ReadVisualCountdown(in CountdownNativeSample raw,long now)=>
        countEvidence.Read(raw.Available,raw.Active,raw.Showing,raw.Addon,raw.Initiator,raw.Left,raw.Before,now);

    private static bool ExternalCountdownLoaded()=>Plugin.PluginInterface.InstalledPlugins.Any(p=>p.IsLoaded&&CountdownDisplaySettings.IsExternalCountdown(p.InternalName));
    private bool CoverScope=>SafeVisualScope&&frame.Countdown&&cfg.BuiltInVisualCountdown&&countdown.Enabled&&
        !SuppressesLive&&count.Phase==CountPhase.Counting;
    private bool CanKeepNativeCountdownCovered()
    {
        if(!countdown.HideStandard||!CoverScope||externalCountdown||ExternalCountdownLoaded())return false;
        return countDisplay.CanCoverNow(ReadNativeCountdown(),Environment.TickCount64,true,true,false,countdown.Decimals);
    }

    private static bool Finished(CountTracker t,double now)=>t.Phase switch
    {
        CountPhase.Started=>now-t.EndedMs>Scene.StartMs,
        CountPhase.Cancelled=>now-t.EndedMs>Scene.CancelMs,
        _=>false
    };
    internal static Scene? SceneOf(CountTracker t,in SceneOptions options,double now)=>t.Phase switch
    {
        CountPhase.Counting=>Scene.At(t.Total,Math.Max(.0001f,t.LeftAt(now)),options),
        CountPhase.Started=>Scene.At(t.Total,t.LeftAt(now),options),
        CountPhase.Cancelled=>Scene.At(t.Total,Math.Max(.0001f,t.LeftAt(now)),options,(float)(now-t.EndedMs)),
        _=>null
    };
    private void ClearLive()
    {
        countDiagnostic="目前不在可讀取的倒數範圍"; countRenderDiagnostic="尚無即時倒數畫面"; frame=VisualFrame.Off; tracker.Clear(); timelineRows.Clear(); countEvidence.Reset(); countDisplay.Clear(); count.Clear(); cue.Update(false,0,countdown.From);
        standard?.Release();
    }
    private void StopPreview(){preview=BuiltInVisualLane.None;sampleCount.Clear();sampleDebuffs.Clear();sampleTimeline.Clear();}
    private void Fault(Exception ex,long now)
    {
        // Display failure is isolated from Rotation framework and action submission.
        try{ClearLive();}catch(Exception){}
        position.Cancel();StopPreview();
        if(breaker.Report(now))failure="顯示已安全停用，重新載入 Rotation 後重試";
        if(!warned||breaker.Tripped){warned=true;Plugin.Log.Error(ex,"Built-in visual module failed; rotation unaffected");}
    }

    internal void Draw()
    {
        if(disposed)return;
        long now=Environment.TickCount64;
        try
        {
            if(!cfg.BuiltInVisualEnabled||breaker.Tripped){position.Cancel();StopPreview();ClearLive();return;}
            if(!CanEditActive||now-lastPanel>500){position.Cancel();StopPreview();}
            if(!SafeVisualScope && !CanEdit){ClearLive();return;}
            Ensure();
            var vp=ImGui.GetMainViewport();var draw=ImGui.GetBackgroundDrawList();
            if(position.Active&&!LiveTimelinePlacement){standard?.Release();DrawPosition(vp.Pos,vp.Size,now);return;}
            if(preview!=BuiltInVisualLane.None)
            {
                standard?.Release();DrawPreview(preview,Placed(preview),vp.Pos,vp.Size,now,false);return;
            }
            if(!SafeVisualScope||!BuiltInVisualGate.Fresh(frame.Tick,now)){ClearLive();return;}
            if(cfg.BuiltInVisualDebuffs&&debuff.Enabled&&!externalDebuff)
            {
                if(frame.Debuffs&&Plugin.ObjectTable.LocalPlayer is {} actor)
                    DebuffDisplayTimer.Refresh(tracker.Rows,reader!.Read(actor));
                else
                    DebuffDisplayTimer.Refresh(tracker.Rows,[]);
                debuffList!.Draw(draw,vp.Pos+vp.Size*new Vector2(debuff.X,debuff.Y),ListScale,BandLook.Of(debuff),frame.Debuffs?tracker.Rows:[],now,tracker.More);
            }
            if(cfg.BuiltInVisualTimeline&&debuff.Enabled)
            {
                var at=LiveTimelinePlacement ? position.Draft : TimelineLanePlacement.Saved(debuff);
                var anchor=vp.Pos+vp.Size*at;
                var bounds=timelineList!.Draw(draw,anchor,ListScale,BandLook.Of(debuff),frame.Timeline?timelineRows.Rows:[],now);
                // The real cue list remains live. A small neutral handle is shown if
                // no cue currently exists; no synthetic combat hint or countdown.
                if(LiveTimelinePlacement)
                {
                    var box=bounds??(anchor-new Vector2(110,18),anchor+new Vector2(110,18));
                    if(bounds is null)draw.AddText(anchor-new Vector2(100,8),0xFFE7E7E7u,"時間軸色帶位置（等待提示）");
                    DrawPositionHandle(vp.Pos,vp.Size,box,CanEditActive);
                }
            }
            if(CountdownDisplaySettings.LiveEnabled(cfg.BuiltInVisualCountdown,countdown.Enabled))
            {
                // A separately loaded plugin may be inactive or have its own timer
                // disabled. Continue our configured early display, while withholding
                // native addon replacement until independent ownership is possible.
                var externalNow=externalCountdown||ExternalCountdownLoaded();
                var replace=CountdownDisplaySettings.EffectiveReplacement(countdown.HideStandard,externalNow);
                var raw=ReadNativeCountdown();
                var options=SceneOptions.Of(countdown);
                // Live only: return display ownership at zero or cancellation.
                // The independent original clock and START animation remain preview-only.
                var scene=frame.Countdown?countDisplay.CountingScene(count,raw,options,replace,now):null;
                var drawn=countView!.Draw(draw,vp.Pos+vp.Size*new Vector2(countdown.X,countdown.Y),
                    CountView.UnitOf(vp.Size.Y,countdown.Size),countdown.Look,countdown.Face,countdown.Color,scene);
                if(now-lastPanel<=500)countRenderDiagnostic=scene is not {} drawnScene?"未產生即時倒數場景":
                    drawn?$"實際數字 {drawnScene.Label}{drawnScene.Decimals}｜動畫相位 {drawnScene.AgeMs:F0}ms｜進度 {drawnScene.Ratio:P0}｜{(replace?"完整自訂":"補足前段")}":"倒數圖資尚未完成或數字未實際繪出";
                // Explicit replacement may suppress only an identified native addon
                // after the current, fully settled numeric scene really drew.
                if(countDisplay.RecordDraw(raw,now,scene,drawn,replace,CoverScope,externalNow,countdown.Decimals)&&CanKeepNativeCountdownCovered())
                {
                    standard??=new StandardCount(Plugin.AddonLifecycle,Plugin.GameGui,Plugin.Log,
                        ()=>Environment.TickCount64,CanKeepNativeCountdownCovered);
                    standard.Covered();
                }
                else {countDisplay.Release();standard?.Release();}
            }
            else {countDisplay.Release();standard?.Release();}
        }
        catch(Exception ex){Fault(ex,now);}
    }

    private Vector2 Placed(BuiltInVisualLane lane)=>lane switch
    {
        BuiltInVisualLane.Debuff=>new(debuff.X,debuff.Y),
        BuiltInVisualLane.Timeline=>TimelineLanePlacement.Saved(debuff),
        BuiltInVisualLane.Countdown=>new(countdown.X,countdown.Y),
        _=>new(.5f)
    };
    private Vector2 Default(BuiltInVisualLane lane)=>lane switch
    {
        BuiltInVisualLane.Debuff=>new(new DSettings().X,new DSettings().Y),
        BuiltInVisualLane.Timeline=>TimelineLanePlacement.Default(debuff),
        _=>new(new CSettings().X,new CSettings().Y)
    };
    private bool SavePosition(BuiltInVisualLane lane,Vector2 at)
    {
        var before=(debuff.X,debuff.Y,debuff.TimelineX,debuff.TimelineY,countdown.X,countdown.Y);
        switch(lane)
        {
            case BuiltInVisualLane.Debuff: (debuff.X,debuff.Y)=(at.X,at.Y);break;
            case BuiltInVisualLane.Timeline: (debuff.TimelineX,debuff.TimelineY)=(at.X,at.Y);break;
            case BuiltInVisualLane.Countdown: (countdown.X,countdown.Y)=(at.X,at.Y);break;
            default:return false;
        }
        if(Save())return true;
        (debuff.X,debuff.Y,debuff.TimelineX,debuff.TimelineY,countdown.X,countdown.Y)=before;
        return false;
    }
    private void BeginSample(BuiltInVisualLane lane,long now,bool placing)
    {
        StopPreview();standard?.Release();
        sampleSince=now;sampleEnd=now+10000;
        if(lane==BuiltInVisualLane.Debuff)SampleDebuffs.FillStill(sampleDebuffs,now);
        if(lane==BuiltInVisualLane.Timeline)sampleTimeline.Update(new(1,now,false,true,false,
            [new("preview","位置預覽","僅供調整・非戰鬥提示",0,4500)]),now-60000,_=>0);
        if(!placing)preview=lane;
    }
    private (Vector2 Min,Vector2 Max)? DrawPreview(BuiltInVisualLane lane,Vector2 at,Vector2 origin,Vector2 screen,long now,bool placing)
    {
        var anchor=origin+screen*at;var draw=ImGui.GetBackgroundDrawList();
        switch(lane)
        {
            case BuiltInVisualLane.Debuff:
                BandLook.Apply(debuff,sampleDebuffs);
                if(placing)sampleDebuffs.Update(SampleDebuffs.Still,now);
                else sampleDebuffs.Update(SampleDebuffs.Field.At((now-sampleSince)/1000.0,sampleBuffer),now);
                return debuffList!.Draw(draw,anchor,ListScale,BandLook.Of(debuff),sampleDebuffs.Rows,now,sampleDebuffs.More);
            case BuiltInVisualLane.Timeline:
                return sampleTimelineList!.Draw(draw,anchor,ListScale,BandLook.Of(debuff),sampleTimeline.Rows,now);
            case BuiltInVisualLane.Countdown:
                var unit=CountView.UnitOf(screen.Y,countdown.Size);
                Scene? scene;
                if(placing)scene=Scene.At(15,9.999f-(float)(now/1000.0%5),SceneOptions.Of(countdown) with { From=CSettings.MaxFrom });
                else
                {
                    var left=(float)((sampleEnd-now)/1000.0);
                    sampleCount.Update(new SeenCount(left>0,left,0,false),now);
                    scene=SceneOf(sampleCount,SceneOptions.Of(countdown),now);
                    if(Finished(sampleCount,now))StopPreview();
                }
                countView!.Draw(draw,anchor,unit,countdown.Look,countdown.Face,countdown.Color,scene);
                return (anchor-new Vector2(unit*1.25f),anchor+new Vector2(unit*1.25f));
            default:return null;
        }
    }
    private void DrawPosition(Vector2 origin,Vector2 screen,long now)
    {
        if(!position.Check(CanEdit)||now-lastPanel>500||screen.X<=0||screen.Y<=0)return;
        if(DrawPreview(position.Lane,position.Draft,origin,screen,now,true) is not {} box)return;
        DrawPositionHandle(origin,screen,box,CanEdit);
    }
    private void DrawPositionHandle(Vector2 origin,Vector2 screen,(Vector2 Min,Vector2 Max) box,bool allowed)
    {
        if(!position.Check(allowed)||Environment.TickCount64-lastPanel>500||screen.X<=0||screen.Y<=0)return;
        var min=Vector2.Max(origin,box.Min-new Vector2(12,8));var max=Vector2.Min(origin+screen,box.Max+new Vector2(12,8));
        if(!float.IsFinite(min.X)||!float.IsFinite(min.Y)||!float.IsFinite(max.X)||!float.IsFinite(max.Y)||max.X<=min.X||max.Y<=min.Y)return;
        // The temporary transparent hitbox is the only interactive overlay.
        // It exists solely during explicit placement, never ordinary live display.
        var flags=ImGuiWindowFlags.NoDecoration|ImGuiWindowFlags.NoBackground|ImGuiWindowFlags.NoMove|
            ImGuiWindowFlags.NoSavedSettings|ImGuiWindowFlags.NoNav|ImGuiWindowFlags.NoDocking|ImGuiWindowFlags.NoFocusOnAppearing;
        ImGui.SetNextWindowPos(min);ImGui.SetNextWindowSize(max-min);
        var visible=ImGui.Begin("Xaiver內建戰鬥特效位置###XaiverBuiltInVisualPosition",flags);
        try
        {
            if(!visible)return;
            ImGui.SetCursorScreenPos(min);ImGui.InvisibleButton("拖曳###XaiverVisualDrag",max-min);
            if(ImGui.IsItemActive()||ImGui.IsItemHovered())ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
            if(ImGui.IsItemActive()&&ImGui.IsMouseDragging(ImGuiMouseButton.Left,0f))
                position.Move(ImGui.GetIO().MouseDelta,(box.Max-box.Min)/2f+new Vector2(12,8),screen,allowed);
            ImGui.GetWindowDrawList().AddRect(min,max,0xFF7ADAFDu,6f,ImDrawFlags.None,2f);
        }
        finally{ImGui.End();}
    }

    internal void DrawSettings()
    {
        lastPanel=Environment.TickCount64;
        try
        {
            var enabled=cfg.BuiltInVisualEnabled;
            if(ImGui.Checkbox("內建戰鬥特效與開戰倒數##XaiverVisualMaster",ref enabled))
            {cfg.BuiltInVisualEnabled=enabled;if(!enabled){position.Cancel();StopPreview();ClearLive();}Save();}
            ImGui.TextWrapped("原版四款戰鬥色帶及六款倒數直接內建，不需另裝插件。預設關閉；與職業循環、減傷、路徑及送技無關。");
            if(ImGui.CollapsingHeader("授權及原始碼##XaiverBuiltInVisualLicense"))
            {
                var assemblyVersion=typeof(Plugin).Assembly.GetName().Version?.ToString(4);
                var sourceUrl=$"https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/packages/{assemblyVersion}/XaiverRotation-CorrespondingSource.zip";
                ImGui.TextWrapped("內建原版特效與倒數採 GNU AGPL-3.0 授權；本整合版本依 AGPL-3.0 散布，原 MIT 檔案仍保有其授權及作者聲明。本程式不提供擔保；可依授權重製、修改及再散布。");
                ImGui.TextWrapped("原版作者：xozpLe4f。完整授權、修改說明及字型授權隨安裝包提供。");
                ImGui.TextWrapped(sourceUrl);
                if(ImGui.Button("複製本版本完整對應原始碼連結##XaiverCombinedSource"))ImGui.SetClipboardText(sourceUrl);
            }
            if(!enabled){ImGui.TextWrapped("目前內建戰鬥特效與開戰倒數總開關已關閉；Xaiver 不會繪製倒數，也不隱藏遊戲原生。");return;}
            if(failure is not null)ImGui.TextWrapped(failure);
            if(breaker.Tripped)return;
            Ensure();CheckExternalOriginals(lastPanel);
            if(externalDebuff)ImGui.TextWrapped("已偵測其他負面狀態插件載入；對應內建狀態顯示暫停，避免重疊。");
            if(externalCountdown)
            {
                ImGui.TextWrapped(externalEngageTimer
                    ? "偵測 EngageTimer 已載入（無法判斷其倒數是否啟用）；Xaiver 倒數依本頁開關正常顯示。兩個插件的倒數可能重疊，請擇一使用；不會自行停用其他插件。"
                    : "偵測原版 CountdownFlare 已載入（無法判斷其倒數是否啟用）；Xaiver 倒數依本頁開關正常顯示。兩個插件的倒數可能重疊，請擇一使用。");
                if(countdown.HideStandard)
                    ImGui.TextWrapped("目前有效模式：補足前段。偵測另一倒數插件時不競爭隱藏原生；已保留完整自訂偏好，請自行停用另一插件後才恢復完整替代。");
            }
            bool changed=false;
            changed|=Check("真實負面狀態",cfg.BuiltInVisualDebuffs,x=>cfg.BuiltInVisualDebuffs=x);
            changed|=Check("時間軸提示（獨立色帶）",cfg.BuiltInVisualTimeline,x=>cfg.BuiltInVisualTimeline=x);
            changed|=Check("原生開戰倒數",CountdownDisplaySettings.LiveEnabled(cfg.BuiltInVisualCountdown,countdown.Enabled),
                x=>{cfg.BuiltInVisualCountdown=CountdownDisplaySettings.SetLiveEnabled(countdown,x);
                    if(!x){countEvidence.Reset();countDisplay.Clear();count.Clear();cue.Update(false,0,countdown.From);standard?.Release();}});
            if(!CountdownDisplaySettings.LiveEnabled(cfg.BuiltInVisualCountdown,countdown.Enabled))
                ImGui.TextWrapped("目前 Xaiver 開戰倒數未啟用；勾選上方開關，才會讀取及繪製新的倒數。遊戲原生仍保留。");
            if(cfg.BuiltInVisualCountdown&&countdown.Enabled&&CountdownDisplaySettings.NativeOnlyStart(countdown.From,
                CountdownDisplaySettings.EffectiveReplacement(countdown.HideStandard,externalCountdown)))
                ImGui.TextWrapped("目前開始顯示秒數不超過 5 秒，補足前段模式不會繪出 Xaiver 數字（最後 5 秒由遊戲原生顯示）。可將開始秒數調到 6 秒以上，或在無其他倒數插件時選擇完整自訂。");
            ImGui.TextWrapped("內建時間軸色帶啟用時，不重複顯示舊色帶。負面狀態及倒數預覽仍限離戰；時間軸提示可在正常戰鬥中明確開啟拖曳位置，其他即時顯示保持。");
            if(position.Active)
            {
                ImGui.TextWrapped(LiveTimelinePlacement
                    ? "即時時間軸色帶定位中，可拖曳外框；真正提示及其他效果仍持續顯示。儲存或取消後即停止接收拖曳。"
                    : "預覽中，可直接用滑鼠拖曳畫面中的外框。完成後按儲存位置；停止預覽會取消此次調整。");
                if(ImGui.Button("重設位置##XaiverVisualPlace"))position.Reset(Default(position.Lane),CanEditActive);
                ImGui.SameLine();if(ImGui.Button("停止預覽（取消）##XaiverVisualPlace")){position.Cancel();StopPreview();}
                ImGui.SameLine();if(ImGui.Button("儲存位置##XaiverVisualPlace")){if(position.Commit(SavePosition,CanEditActive))StopPreview();}
                if(changed)Save();return;
            }
            if(ImGui.CollapsingHeader("四款戰鬥提示效果##XaiverVisualBands"))
            {
                changed|=Combo("色帶造型",(int)debuff.Design,BandNames,x=>debuff.Design=(BandDesign)x);
                changed|=Slider("色帶大小",debuff.Size,40,300,x=>debuff.Size=x);
                changed|=Slider("動畫速度",debuff.Speed,50,200,x=>debuff.Speed=x);
                changed|=Check("顯示效果敘述",debuff.Effect,x=>debuff.Effect=x);
                changed|=Slider("敘述行數",debuff.Lines,1,3,x=>debuff.Lines=x);
                changed|=Check("顯示剩餘時間",debuff.Time,x=>debuff.Time=x);
                changed|=Slider("同時負面狀態上限",debuff.Limit,1,15,x=>debuff.Limit=x);
                changed|=Check("固定顯示秒數",debuff.Hold,x=>debuff.Hold=x);
                if(debuff.Hold)changed|=Slider("顯示秒數",debuff.Seconds,1,30,x=>debuff.Seconds=x);
                changed|=Combo("文字對齊",(int)debuff.Align,["靠左","置中"],x=>debuff.Align=(RowAlign)x);
                changed|=Combo("進場方向",(int)debuff.From,["右側","左側"],x=>debuff.From=(Side)x);
                changed|=Combo("退場方向",(int)debuff.To,["右側","左側"],x=>debuff.To=(Side)x);
                PositionButtons(BuiltInVisualLane.Debuff,"負面狀態");
                PositionButtons(BuiltInVisualLane.Timeline,"時間軸");
                if(debuff.Recent.Count>0&&ImGui.TreeNode("最近負面狀態顯示開關##XaiverVisualRecent"))
                {
                    try{foreach(uint kind in debuff.Recent.ToArray())
                    {
                        bool show=!debuff.Hidden.Contains(kind);
                        if(ImGui.Checkbox((book?.Find(kind)?.Name??kind.ToString())+"##XaiverVisualHide"+kind,ref show))
                        {if(show)debuff.Hidden.Remove(kind);else if(!debuff.Hidden.Contains(kind))debuff.Hidden.Add(kind);changed=true;}
                    }}finally{ImGui.TreePop();}
                }
            }
            if(ImGui.CollapsingHeader("六款開戰倒數效果##XaiverVisualCountdown"))
            {
                changed|=Combo("倒數造型",(int)countdown.Look,CountNames,x=>countdown.Look=(CountLook)x);
                changed|=Combo("倒數數字字型",(int)countdown.Face,FontNames,x=>countdown.Face=(NumberFace)x);
                changed|=Combo("倒數色彩",(int)countdown.Color,ColorNames,x=>countdown.Color=(CountColor)x);
                changed|=Slider("倒數大小",countdown.Size,40,300,x=>countdown.Size=x);
                changed|=Slider("開始顯示秒數",countdown.From,1,30,x=>countdown.From=x);
                changed|=Combo("倒數顯示方式",countdown.HideStandard?1:0,
                    ["補足前段（最後 5 秒及開始交給原生）","完整自訂（確認畫面後取代原生倒數）"],
                    x=>{countdown.HideStandard=x==1;countDisplay.Release();standard?.Release();});
                changed|=Slider("小數位數（0 為原生整秒）",countdown.Decimals,0,2,x=>countdown.Decimals=x);
                ImGui.TextWrapped("兩種模式都讀取現行原生剩餘時間。前段與原生同時顯示時採整秒；完整取代與無原生數字時可顯示所選小數。零秒及取消立即交回遊戲。");
                ImGui.TextWrapped(countDiagnostic);
                ImGui.TextWrapped(countRenderDiagnostic);
                changed|=Check("前六秒低調顯示",countdown.Calm,x=>countdown.Calm=x);
                changed|=Check("預覽零秒 START 特效（實戰保留原生 START）",countdown.Start,x=>countdown.Start=x);
                changed|=Check("六秒前倒數音效",countdown.Sound,x=>countdown.Sound=x);
                PositionButtons(BuiltInVisualLane.Countdown,"倒數");
            }
            if(preview!=BuiltInVisualLane.None&&ImGui.Button("停止預覽##XaiverVisualPreview"))StopPreview();
            if(changed){debuff.Repair();countdown.Repair();Save();}
        }
        catch(Exception ex){Fault(ex,lastPanel);}
    }
    private void PositionButtons(BuiltInVisualLane lane,string label)
    {
        ImGui.BeginDisabled(!CanEditLane(lane)||position.Active);
        try
        {
            if(Combat && lane==BuiltInVisualLane.Timeline)
            {
                if(ImGui.Button("拖曳時間軸位置##XaiverVisual"+lane)&&position.Begin(lane,Placed(lane),CanEditLane(lane)))
                    StopPreview(); // No sample, no native countdown release.
                return;
            }
            void BeginPreview(BuiltInVisualLane selected,bool placing)=>BeginSample(selected,lastPanel,placing);
            if(ImGui.Button("預覽"+label+"##XaiverVisual"+lane))
                position.BeginPreview(lane,Placed(lane),CanEdit,false,BeginPreview);
            // A separate timed animation preview remains useful for countdown only.
            if(lane==BuiltInVisualLane.Countdown)
            {
                ImGui.SameLine();
                if(ImGui.Button("拖曳"+label+"位置##XaiverVisual"+lane))
                    position.BeginPreview(lane,Placed(lane),CanEdit,true,BeginPreview);
            }
        }
        finally{ImGui.EndDisabled();}
    }
    private static bool Check(string label,bool value,Action<bool> apply){if(!ImGui.Checkbox(label+"##XaiverBuiltIn",ref value))return false;apply(value);return true;}
    private static bool Slider(string label,int value,int min,int max,Action<int> apply){if(!ImGui.SliderInt(label+"##XaiverBuiltIn",ref value,min,max))return false;apply(value);return true;}
    private static bool Combo(string label,int value,string[] labels,Action<int> apply){if(!ImGui.Combo(label+"##XaiverBuiltIn",ref value,labels,labels.Length))return false;apply(value);return true;}

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        position.Cancel();StopPreview();
        try{ClearLive();}catch(Exception){}
        ReleaseResources();
    }

    private void ReleaseResources()
    {
        initialized=false;
        void Release(IDisposable? value){try{value?.Dispose();}catch(Exception ex){Plugin.Log.Error(ex,"Built-in visual cleanup failed");}}
        Release(standard);Release(sampleTimelineList);Release(timelineList);Release(debuffList);Release(countView);Release(timelineFonts);Release(fonts);
        standard=null;sampleTimelineList=null;timelineList=null;debuffList=null;countView=null;timelineFonts=null;fonts=null;book=null;reader=null;
    }
}
