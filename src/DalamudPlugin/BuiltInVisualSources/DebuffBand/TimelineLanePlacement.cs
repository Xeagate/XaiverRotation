using System;
using System.Numerics;

namespace DebuffBand;

/// <summary>Independent presentation-only position transaction. Drafts never alter saved/live settings.</summary>
internal sealed class TimelineLanePlacement(Settings settings)
{
    public bool Active {get; private set;}
    public Vector2 Draft {get; private set;}
    public bool SaveFailed {get;private set;}

    // Preserve the pre-existing opposite lane until explicitly placed. Both values
    // must be valid; partially migrated or malformed positions use the old geometry.
    public static Vector2 Default(Settings s) => new(s.X,s.Y>.5f?.18f:.82f);
    public static Vector2 Saved(Settings s) => s.TimelineX is {} x && s.TimelineY is {} y && float.IsFinite(x)&&float.IsFinite(y)
        ? new(Math.Clamp(x,0f,1f),Math.Clamp(y,0f,1f)) : Default(s);
    public static bool CanEdit(bool enabled,bool loggedIn,bool pvp,bool changing,bool watching,bool combat,bool alive)
        => enabled&&loggedIn&&!pvp&&!changing&&!watching&&!combat&&alive;
    public bool Start(bool allowed)
    {
        if(!allowed||Active)return false;
        Draft=Saved(settings); SaveFailed=false; Active=true; return true;
    }
    public void Move(Vector2 delta,Vector2 half,Vector2 screen,bool allowed)
    {
        if(!Check(allowed)||!Finite(delta)||!Finite(half)||!Finite(screen)||screen.X<=0||screen.Y<=0||half.X<0||half.Y<0)return;
        // Same viewport clamp as the author's original PlaceView.
        var least=Vector2.Min(half,screen/2f);
        var at=Vector2.Max(least,Vector2.Min(Draft*screen+delta,screen-least));
        Draft=at/screen;
    }
    public void Reset(bool allowed){if(Check(allowed))Draft=Default(settings);}
    public bool Save(Func<bool> save,bool allowed)
    {
        if(!Check(allowed))return false;
        var before=(settings.TimelineX,settings.TimelineY);
        (settings.TimelineX,settings.TimelineY)=(Draft.X,Draft.Y);
        try
        {
            if(save()){Cancel();return true;}
        }
        catch(Exception){(settings.TimelineX,settings.TimelineY)=before;SaveFailed=true;throw;}
        (settings.TimelineX,settings.TimelineY)=before;SaveFailed=true;return false;
    }
    public bool Check(bool allowed)
    {
        if(!allowed){Cancel();return false;}
        return Active;
    }
    public void Cancel(){Active=false;Draft=default;SaveFailed=false;}
    static bool Finite(Vector2 v)=>float.IsFinite(v.X)&&float.IsFinite(v.Y);
}
