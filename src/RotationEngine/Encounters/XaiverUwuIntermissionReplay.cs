namespace XaiverRotation.Engine;

public enum XaiverUwuIntermissionStage { Idle, Titan, Intermission, UltimaAttackable, Suppression }

// Offline observer for the ordered transition only. An explicit pull ID
// supplies the reset boundary; absence of an attackable actor never ends a pull.
public sealed class XaiverUwuIntermissionReplay
{
    public const uint Titan = 0x2217, Lahabrea = 0x221C, MagitekBit = 0x221D, UltimaWeapon = 0x221E, Helper = 0x233C;
    public const uint Freefire = 11509, Blight = 11123, Ultima = 11147, TankPurge = 11143, HomingLasers = 11131, Suppression = 11597;

    private long? pull;
    private long? closed;
    private long tick;
    private ulong titan, lahabrea, ultima;
    private int step;
    private long stepTime;
    private readonly HashSet<(uint Action, long Start)> casts = [];

    public XaiverUwuIntermissionStage Stage { get; private set; }
    public long? IntermissionAnchor { get; private set; }
    public long? UltimaAnchor { get; private set; }
    public long? SuppressionAnchor { get; private set; }

    public void Begin(long pullId)
    {
        if (pull == pullId || closed == pullId) return;
        Reset();
        pull = pullId;
    }

    public void Wipe(long pullId)
    {
        if (pull != pullId) return;
        closed = pull;
        pull = null;
        Reset();
    }

    private void Reset()
    {
        tick = 0;
        titan = lahabrea = ultima = 0;
        step = 0;
        stepTime = 0;
        Stage = XaiverUwuIntermissionStage.Idle;
        IntermissionAnchor = UltimaAnchor = SuppressionAnchor = null;
        casts.Clear();
    }

    public void Actor(long pullId, long now, uint oid, ulong instance, uint hp, bool targetable)
    {
        if (!Advance(pullId, now) || instance == 0) return;
        if (Stage == XaiverUwuIntermissionStage.Idle && oid == Titan && targetable && hp > 1)
        {
            titan = instance;
            Stage = XaiverUwuIntermissionStage.Titan;
        }
        else if (Stage == XaiverUwuIntermissionStage.Titan && oid == Titan && instance == titan && !targetable && hp <= 1)
        {
            IntermissionAnchor = now;
            Stage = XaiverUwuIntermissionStage.Intermission;
        }
        else if (Stage == XaiverUwuIntermissionStage.Intermission)
        {
            if (step == 1 && oid == MagitekBit) { step = 2; stepTime = now; }
            else if (step == 3 && oid == Lahabrea && instance == lahabrea && targetable) { step = 4; stepTime = now; }
            else if (step == 5 && oid == UltimaWeapon && instance == ultima && targetable && hp > 1)
            {
                UltimaAnchor = now;
                Stage = XaiverUwuIntermissionStage.UltimaAttackable;
            }
        }
    }

    public bool Effect(long pullId, long now, long occurred, uint oid, ulong instance, uint action)
    {
        if (!Advance(pullId, now) || Stage != XaiverUwuIntermissionStage.Intermission || instance == 0 ||
            IntermissionAnchor is not long anchor || occurred < anchor || occurred < stepTime || occurred > now) return false;
        if (step == 0 && oid == Helper && action == Freefire)
        {
            step = 1;
            stepTime = occurred;
            return true;
        }
        if (step == 2 && oid == Lahabrea && action == Blight)
        {
            lahabrea = instance;
            step = 3;
            stepTime = occurred;
            return true;
        }
        return false;
    }

    public bool Cast(long pullId, long now, long started, uint oid, ulong instance, uint action)
    {
        if (!Advance(pullId, now) || oid != UltimaWeapon || instance == 0 || started > now ||
            IntermissionAnchor is not long intermission || started < intermission) return false;
        if (Stage == XaiverUwuIntermissionStage.Intermission && step == 4 && action == Ultima && started >= stepTime)
        {
            ultima = instance;
            step = 5;
            return true;
        }
        if (Stage != XaiverUwuIntermissionStage.UltimaAttackable || instance != ultima ||
            UltimaAnchor is not long anchor || started < anchor || action is not (TankPurge or HomingLasers or Suppression) ||
            !casts.Add((action, started))) return false;
        if (action == Suppression)
        {
            SuppressionAnchor = started;
            Stage = XaiverUwuIntermissionStage.Suppression;
        }
        return true;
    }

    private bool Advance(long pullId, long now)
    {
        if (pull != pullId || now < tick) return false;
        tick = now;
        return true;
    }
}
