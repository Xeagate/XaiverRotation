// SPDX-License-Identifier: AGPL-3.0-only
using System;
using CountdownFlare.Drawing;
using CountdownFlare.Reading;

namespace Xaiver.Dalamud;

/// <summary>Display-only raw observation. The client native text itself is not read.</summary>
internal readonly record struct CountdownNativeSample(bool Available,bool Active,bool Showing,uint Addon,uint Initiator,float Left,float Before)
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

    internal void Observe(in CountdownNativeSample sample,bool verified,long now)
    {
        if(!verified || !sample.Positive || now < 0){Clear();return;}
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
    }
    internal void Clear(){acceptedAt=drawnAt=progressAt=-1;drawnDigits=total=0;drawnLabel=drawnFraction=null;accepted=drawn=default;}
    internal void Release(){drawnAt=-1;drawnDigits=0;drawnLabel=drawnFraction=null;drawn=default;}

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
        if(replace && !identified && (current.Showing || raw<=NativeHandoffSeconds))return null;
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

    internal bool RecordDraw(in CountdownNativeSample current,long now,Scene? scene,bool drawnVertices,bool optedIn,bool active,bool external,int digits=0)
    {
        Release();
        if(!optedIn || !active || external || !drawnVertices || digits is <0 or >2 || scene is not { IsStart:false } shown ||
            Left(current,now) is not {} left || !current.Showing || current.Addon==0 || current.Initiator==0)return false;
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
        if(!optedIn||!active||external||digits!=drawnDigits||!Fresh(drawnAt,now)||Left(current,now) is not {} left||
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
