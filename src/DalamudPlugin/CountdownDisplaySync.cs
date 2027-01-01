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
    private CountdownNativeSample accepted, drawn;
    private long acceptedAt = -1, drawnAt = -1, progressAt = -1;
    private int drawnInteger;

    internal void Observe(in CountdownNativeSample sample,bool verified,long now)
    {
        if(!verified || !sample.Positive || now < 0){Clear();return;}
        if(acceptedAt<0||now<acceptedAt||!Compatible(accepted,sample))
        {
            Release();
            progressAt=now;
        }
        else if(sample.Left<accepted.Left)progressAt=now;
        accepted=sample;acceptedAt=now;
    }
    internal void Clear(){acceptedAt=drawnAt=progressAt=-1;drawnInteger=0;accepted=drawn=default;}
    internal void Release(){drawnAt=-1;drawnInteger=0;drawn=default;}

    private static bool Fresh(long at,long now)=>at>=0&&now>=at&&now-at<=SampleMaxMs;
    private static bool Compatible(in CountdownNativeSample previous,in CountdownNativeSample current)=>
        previous.Positive&&current.Positive&&previous.Addon==current.Addon&&previous.Initiator==current.Initiator&&
        current.Left<=previous.Left&&previous.Left-current.Left<=2.5f;

    internal float? Left(in CountdownNativeSample current,long now)=>
        Fresh(acceptedAt,now)&&progressAt>=0&&now>=progressAt&&now-progressAt<=ProgressMaxMs&&Compatible(accepted,current)?current.Left:null;

    internal Scene? CountingScene(CountTracker tracker,in CountdownNativeSample current,in SceneOptions options,bool replace,long now)
    {
        if(tracker.Phase!=CountPhase.Counting || Left(current,now) is not {} raw)return null;
        // Original renderer documents zero-decimal ceiling as native-style.
        // With replacement off, retain the user's one/two decimal truncation.
        return Scene.At(Math.Max(tracker.Total,(int)MathF.Ceiling(raw)),raw,replace?options with { Decimals=0 }:options);
    }

    internal bool RecordDraw(in CountdownNativeSample current,long now,Scene? scene,bool drawnVertices,bool optedIn,bool active,bool external)
    {
        Release();
        if(!optedIn || !active || external || !drawnVertices || scene is not { IsStart:false,Decimals:"" } shown ||
            Left(current,now) is not {} left || !current.Showing || current.Addon==0 || current.Initiator==0 ||
            shown.Number!=(int)MathF.Ceiling(left) || shown.Label!=shown.Number.ToString())return false;
        drawn=current;drawnAt=now;drawnInteger=shown.Number;return true;
    }

    internal bool CanCoverNow(in CountdownNativeSample current,long now,bool optedIn,bool active,bool external)=>
        optedIn&&active&&!external&&Fresh(drawnAt,now)&&Left(current,now) is not null&&
        current.Showing&&current.Addon!=0&&current.Initiator!=0&&Compatible(drawn,current)&&
        (int)MathF.Ceiling(current.Left)==drawnInteger;
}
