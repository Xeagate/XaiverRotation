// SPDX-License-Identifier: AGPL-3.0-only
using System;
using CountdownFlare.Drawing;
using CountdownFlare.Reading;

namespace Xaiver.Dalamud;

/// <summary>Display-only raw observation. The client native text itself is not read.</summary>
internal readonly record struct CountdownNativeSample(bool Available,bool Active,bool Showing,uint Addon,uint Initiator,float Left,float Before,nint NativeAddonAddress=0)
{
    internal bool Positive => Available && (Active || Showing && Addon != 0 && Initiator != 0) &&
        float.IsFinite(Left) && Left is > 0 and <= 120;
}

/// <summary>No independent extrapolation for the live numeric label. Never use the
/// animation's local end-clock as authority to hide the game's numeric addon.</summary>
internal sealed class CountdownDisplaySync
{
    internal const long SampleMaxMs = 100;
    internal const long ProgressMaxMs = 350;
    internal const float NativeHandoffSeconds = 5;
    internal const long FractionCoverMaxMs=50;
    internal const float FractionCoverMaxDelta=.05f;
    private CountdownNativeSample accepted, drawn;
    private long acceptedAt = -1, drawnAt = -1, progressAt = -1;
    private int drawnDigits, total;
    private string? drawnLabel, drawnFraction;
    private CountdownNativeSample terminalAnchor, startLast;
    private long terminalAt=-1,startAt=-1,startObservedAt=-1;
    private int startTotal;
    private nint startTrustedAddress;
    private bool drawnStart;
    private void ResetStart(){terminalAnchor=startLast=default;terminalAt=startAt=startObservedAt=-1;startTotal=0;startTrustedAddress=0;}
    private void ClearNumeric(){acceptedAt=progressAt=-1;total=0;accepted=default;}
    // Identified native countdown can end with its agent ID/visibility fields
    // cleared. A still matching native address is stronger evidence than zero
    // agent IDs; a new nonzero ID or different address always ends the receipt.
    private static bool ExactAgentIdentity(in CountdownNativeSample anchor,in CountdownNativeSample sample) =>
        anchor.Addon!=0&&anchor.Initiator!=0&&sample.Addon==anchor.Addon&&sample.Initiator==anchor.Initiator;
    private bool TerminalIdentity(in CountdownNativeSample anchor,in CountdownNativeSample sample) =>
        (sample.Addon==0||sample.Addon==anchor.Addon)&&
        (sample.Initiator==0||sample.Initiator==anchor.Initiator)&&
        (sample.NativeAddonAddress==0||sample.NativeAddonAddress==anchor.NativeAddonAddress||
         sample.NativeAddonAddress==startTrustedAddress||ExactAgentIdentity(anchor,sample));
    private void ObserveStartAddress(in CountdownNativeSample sample)
    {
        // A native addon rebuild can be part of the same countdown, but an
        // unknown replacement cannot inherit visibility ownership. Only an
        // observed exact agent identity can bind a new address to this event.
        if(sample.NativeAddonAddress!=0&&ExactAgentIdentity(terminalAnchor,sample))
            startTrustedAddress=sample.NativeAddonAddress;
    }
    private bool StartCurrent(in CountdownNativeSample sample,long now)=>startAt>=0&&now>=startAt&&
        now-startAt<=Scene.StartMs&&Fresh(startObservedAt,now)&&sample.Available&&!sample.Positive&&
        float.IsFinite(sample.Left)&&sample.Left<=0&&TerminalIdentity(terminalAnchor,sample)&&
        sample.Left<=startLast.Left+.05f&&sample.Left>=-2.1f&&
        startLast.Left-sample.Left<=(now-startObservedAt)/1000f+.25f;
    // Never cover an unknown native addon after the agent clears its identity.
    // A fresh exact identity may re-prove a rebuilt addon, but its own address
    // must be recorded from the actual custom draw and rechecked at callback.
    private bool StartCoverIdentity(in CountdownNativeSample sample)=>sample.NativeAddonAddress!=0&&
        TerminalIdentity(terminalAnchor,sample)&&
        (sample.NativeAddonAddress==startTrustedAddress||ExactAgentIdentity(terminalAnchor,sample));
    private void ObserveTerminal(in CountdownNativeSample sample,long now)
    {
        if(startAt>=0)
        {
            if(!StartCurrent(sample,now)){ResetStart();return;}
            startObservedAt=now;startLast=sample;ObserveStartAddress(sample);return;
        }
        if(!Fresh(terminalAt,now)||!sample.Available||!float.IsFinite(sample.Left)||sample.Left>0||
            !TerminalIdentity(terminalAnchor,sample)){ResetStart();return;}
        // A locally smoothed zero, or inactive zero on a cancellation, is not
        // a native START receipt. Wait briefly for actual crossing. Active zero
        // can prove it directly; otherwise require a negative native sample and
        // near-zero previous field, within the same measured crossing window.
        var actualZero=sample.Left==0&&sample.Active&&sample.Addon==terminalAnchor.Addon&&
            sample.Initiator==terminalAnchor.Initiator&&terminalAnchor.Left<=(now-terminalAt)/1000f+.05f;
        var actualCross=sample.Left<0&&sample.Left>=-CountTracker.EndLeft&&
            float.IsFinite(sample.Before)&&sample.Before>=0&&sample.Before<=CountTracker.EndLeft&&
            terminalAnchor.Left-sample.Left<=(now-terminalAt)/1000f+.05f;
        if(!actualZero&&!actualCross)
        {
            if(sample.Left!=0)ResetStart();
            return;
        }
        startAt=Math.Max(0,now+(long)(sample.Left*1000f));startObservedAt=now;startLast=sample;ObserveStartAddress(sample);
        Release();
    }

    internal void Observe(in CountdownNativeSample sample,bool verified,long now)
    {
        if(!sample.Available||now<0||sample.Positive&&!verified){Clear();return;}
        if(!sample.Positive)
        {
            ObserveTerminal(sample,now);
            ClearNumeric();
            if(startAt<0||!drawnStart)Release();
            return;
        }
        if(startAt>=0&&sample.Left<=CountTracker.EndLeft&&now-startAt<=SampleMaxMs&&
            TerminalIdentity(terminalAnchor,sample))
        {
            // A tiny positive native correction after a proved crossing is not
            // a second countdown. Do not cover while positive; keep the original
            // animation epoch only if the next native terminal sample confirms it.
            Release();ClearNumeric();return;
        }
        if(startAt>=0)Release();
        ResetStart();
        if(acceptedAt<0||now<acceptedAt||!Compatible(accepted,sample))
        {
            // An identified same-initiator countdown can outlive the game's
            // numeric addon (appear, disappear, or be rebuilt). A smooth native
            // progression retains the original duration; addon identity itself
            // never carries cover rights or manufactures a fresh progress lease.
            var continuingAddon=Fresh(acceptedAt,now)&&accepted.Positive&&accepted.Addon!=sample.Addon&&
                accepted.Initiator!=0&&accepted.Initiator==sample.Initiator&&sample.Left<=accepted.Left&&
                accepted.Left-sample.Left<=(now-acceptedAt)/1000f+.25f;
            // Minor finite native float correction on the same identity is
            // a fresh reading, not a new duration. Release previous draw proof
            // but do not manufacture progress or restart the ornamental ratio.
            var corrected=Fresh(acceptedAt,now)&&accepted.Positive&&accepted.Addon==sample.Addon&&
                accepted.Initiator==sample.Initiator&&sample.Left>accepted.Left&&sample.Left-accepted.Left<=.05f;
            Release();
            if(!corrected && (!continuingAddon || sample.Left<accepted.Left))progressAt=now;
            if(!continuingAddon&&!corrected)total=Math.Max(1,(int)MathF.Ceiling(sample.Left));
        }
        else if(sample.Left<accepted.Left)progressAt=now;
        accepted=sample;acceptedAt=now;
        if(sample.Addon!=0&&sample.Initiator!=0&&sample.Left<=CountTracker.EndLeft&&
            progressAt>=0&&now-progressAt<=ProgressMaxMs)
        {terminalAnchor=sample;terminalAt=now;startTotal=total;startTrustedAddress=sample.NativeAddonAddress;}
    }
    internal void Clear(){ResetStart();ClearNumeric();Release();}
    internal void Release(){drawnAt=-1;drawnDigits=0;drawnLabel=drawnFraction=null;drawn=default;drawnStart=false;}

    private static bool Fresh(long at,long now)=>at>=0&&now>=at&&now-at<=SampleMaxMs;
    private static bool Compatible(in CountdownNativeSample previous,in CountdownNativeSample current)=>
        previous.Positive&&current.Positive&&previous.Addon==current.Addon&&previous.Initiator==current.Initiator&&
        current.Left<=previous.Left&&previous.Left-current.Left<=2.5f;

    internal float? Left(in CountdownNativeSample current,long now)=>
        Fresh(acceptedAt,now)&&progressAt>=0&&now>=progressAt&&now-progressAt<=ProgressMaxMs&&Compatible(accepted,current)?current.Left:null;

    // Use the current native sample only. Zero digits uses the author's native-style
    // ceiling; fractional display truncates the remaining decimal, including exact
    // whole-second boundaries (the original animation otherwise clamps inside to .99999).
    private static (string Label,string Fraction,int Number) Numeric(float raw,int digits)
    {
        if(digits==0){var n=(int)MathF.Ceiling(raw);return(n.ToString(System.Globalization.CultureInfo.InvariantCulture),"",n);}
        var factor=digits==1?10:100;
        var parts=(int)decimal.Truncate((decimal)raw*factor);
        var number=parts/factor;
        return(number.ToString(System.Globalization.CultureInfo.InvariantCulture),"."+(parts%factor).ToString(digits==1?"0":"00",System.Globalization.CultureInfo.InvariantCulture),number);
    }

    internal Scene? CountingScene(CountTracker tracker,in CountdownNativeSample current,in SceneOptions options,bool replace,long now)
    {
        if(tracker.Phase!=CountPhase.Counting || Left(current,now) is not {} raw || options.Decimals is <0 or >2)return null;
        // EngageTimer-style complement: never duplicate the game's final five seconds or START.
        // Full replacement remains explicitly selected; when a native addon may be present
        // but cannot be identified, fail open instead of drawing a second final countdown.
        if(!replace && raw<=NativeHandoffSeconds)return null;
        var identified=current.Showing && current.Addon!=0 && current.Initiator!=0;
        if(replace && !identified && current.Showing)return null;
        // Preserve the configured fractional preference. In the exceptional early co-visible
        // case, complement matches the native integer style rather than guessing its text.
        var digits=!replace && current.Showing ? 0 : options.Decimals;
        var displayOptions=options with {Decimals=digits};
        if(Scene.At(Math.Max(total,(int)MathF.Ceiling(raw)),raw,displayOptions) is not {} scene)return null;
        var n=Numeric(raw,digits);
        // Preserve the original geometry animation phase and true raw progress.
        // Only the current numeric glyphs are fully legible; no obsolete numeral
        // may overlap them. Decoration still gets the original beat transitions.
        return scene with {Label=n.Label,Decimals=n.Fraction,Number=n.Number,
            LiveCurrentOnly=true,LiveBeat=scene.Old is not null,Old=null};
    }

    internal Scene? StartScene(in CountdownNativeSample current,in SceneOptions options,long now) =>
        options.Start&&options.Decimals is >=0 and <=2&&StartCurrent(current,now)
            ? Scene.At(startTotal,-(now-startAt)/1000f,options) : null;

    internal Scene? LiveScene(CountTracker tracker,in CountdownNativeSample current,in SceneOptions options,long now) =>
        CountingScene(tracker,current,options,true,now)??StartScene(current,options,now);

    internal bool RecordDraw(in CountdownNativeSample current,long now,Scene? scene,bool drawnVertices,bool optedIn,bool active,bool external,int digits=0)
    {
        Release();
        if(!optedIn||!active||external||!drawnVertices||digits is <0 or >2||scene is not {} shown)return false;
        if(shown.IsStart)
        {
            if(!StartCoverIdentity(current)||!StartCurrent(current,now)||shown.First<1||shown.First>startTotal||
               StartScene(current,new SceneOptions(shown.First,digits,false,true),now) is not {} expectedStart||shown!=expectedStart)return false;
            // The draw may see a rebuilt, exactly identified addon one frame
            // before framework Update. Bind its address only after proven draw.
            ObserveStartAddress(current);
            drawn=current;drawnAt=now;drawnDigits=digits;drawnStart=true;return true;
        }
        if(Left(current,now) is not {} left || !current.Showing || current.Addon==0 || current.Initiator==0)return false;
        var expected=Numeric(left,digits);
        var beat=(int)MathF.Ceiling(left);
        if(shown.Number!=expected.Number||shown.Label!=expected.Label||shown.Decimals!=expected.Fraction||
           !shown.LiveCurrentOnly||shown.Old is not null||shown.Alpha!=1||shown.Beat!=beat||
           shown.First<beat||!float.IsFinite(shown.Ratio)||MathF.Abs(shown.Ratio-left/shown.First)>.0001f||
           !float.IsFinite(shown.AgeMs)||MathF.Abs(shown.AgeMs-(beat-left)*1000f)>.5f||
           !float.IsFinite(shown.IntroMs)||MathF.Abs(shown.IntroMs-(shown.First-left)*1000f)>.5f)return false;
        drawn=current;drawnAt=now;drawnDigits=digits;drawnLabel=shown.Label;drawnFraction=shown.Decimals;return true;
    }

    internal bool CanCoverNow(in CountdownNativeSample current,long now,bool optedIn,bool active,bool external,int digits=0)
    {
        if(!optedIn||!active||external||digits!=drawnDigits||!Fresh(drawnAt,now))return false;
        if(drawnStart)return StartCurrent(current,now)&&StartCoverIdentity(current)&&
            current.NativeAddonAddress==drawn.NativeAddonAddress;
        if(Left(current,now) is not {} left||
           !current.Showing||current.Addon==0||current.Initiator==0||!Compatible(drawn,current))return false;
        var expected=Numeric(left,digits);
        if(expected.Label==drawnLabel&&expected.Fraction==drawnFraction)return true;
        // The game addon itself shows an integer. The exact native fractional
        // payload was rendered and proved in RecordDraw; a callback one or two
        // frames later may legitimately see the next hundredth. Keep cover only
        // inside the same visible native integer, very small elapsed/delta, and
        // already checked identity/progression lease. No stale cross-second cover.
        return digits>0&&now-drawnAt<=FractionCoverMaxMs&&left<drawn.Left&&drawn.Left-left<=FractionCoverMaxDelta&&
            MathF.Ceiling(drawn.Left)==MathF.Ceiling(left);
    }
}
