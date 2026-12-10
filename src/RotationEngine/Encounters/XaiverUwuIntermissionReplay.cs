namespace XaiverRotation.Engine;

public enum XaiverUwuIntermissionStage { Idle, Titan, Intermission, UltimaAttackable, Suppression, PostSuppression, Roulette, Enrage }

// Offline observer for the ordered transition only. An explicit pull ID
// supplies the reset boundary; absence of an attackable actor never ends a pull.
public sealed class XaiverUwuIntermissionReplay
{
    public const uint Titan = 0x2217, Lahabrea = 0x221C, MagitekBit = 0x221D, UltimaWeapon = 0x221E, Helper = 0x233C;
    public const uint Freefire = 11509, Blight = 11123, Ultima = 11147, TankPurge = 11143, HomingLasers = 11131, Suppression = 11597;

    public const uint Garuda = 0x2212, Ifrit = 0x221A;
    public const uint Eruption = 11097, LightPillar = 11138, MistralSongCone = 11150,
        LaserCenter = 11140, LaserRight = 11141, LaserLeft = 11142, AethericBoom = 11144;
    public const uint PrepareGaruda = 11475, PrepareIfrit = 11476, PrepareTitan = 11477,
        AerialBlast = 11093, Hellfire = 11102, EarthenFury = 11152, EnrageVictim = 11154;
    private static readonly uint[] WindFireEarth = [PrepareGaruda, PrepareIfrit, PrepareTitan];
    private static readonly uint[] FireWindEarth = [PrepareIfrit, PrepareGaruda, PrepareTitan];
    private static readonly uint[] EarthFireWind = [PrepareTitan, PrepareIfrit, PrepareGaruda];

    private long? pull;
    private long? closed;
    private long tick;
    private ulong titan, lahabrea, ultima;
    private int step, lasers, postStep, completedPrimals;
    private long lastPrepare, postCastAt, enrageReturnAt;
    private bool suppressionAway, suppressionPurge, awaitingPrimalRaidwide, enrageAway, enrageReappeared;
    private uint[]? primalOrder;
    private long stepTime;
    private readonly HashSet<(uint Action, long Start)> casts = [];

    public XaiverUwuIntermissionStage Stage { get; private set; }
    public long? IntermissionAnchor { get; private set; }
    public long? UltimaAnchor { get; private set; }
    public long? SuppressionAnchor { get; private set; }

    public long? ReturnAnchor { get; private set; }
    public long? EnrageAnchor { get; private set; }
    public uint? FirstPrimal => primalOrder?[0];
    public int CompletedPrimals => completedPrimals;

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
        step = lasers = postStep = completedPrimals = 0;
        lastPrepare = postCastAt = enrageReturnAt = 0;
        ReturnAnchor = EnrageAnchor = null;
        suppressionAway = suppressionPurge = awaitingPrimalRaidwide = enrageAway = enrageReappeared = false;
        primalOrder = null;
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
        else if (oid == UltimaWeapon && instance == ultima)
        {
            if (Stage == XaiverUwuIntermissionStage.Suppression)
            {
                if (!targetable) suppressionAway = true;
                else if (suppressionAway && suppressionPurge && hp > 1)
                {
                    ReturnAnchor = now;
                    Stage = XaiverUwuIntermissionStage.PostSuppression;
                }
            }
            else if (Stage == XaiverUwuIntermissionStage.Roulette && completedPrimals == 3)
            {
                if (!targetable) { enrageAway = true; enrageReappeared = false; }
                else if (enrageAway && hp > 1 && !enrageReappeared) { enrageReappeared = true; enrageReturnAt = now; }
            }
        }
    }

    public bool Effect(long pullId, long now, long occurred, uint oid, ulong instance, uint action, bool partyTarget = false)
    {
        if (!Advance(pullId, now) || instance == 0 || occurred > now) return false;
        if (Stage == XaiverUwuIntermissionStage.Roulette && enrageReappeared && oid == Helper && partyTarget &&
            action == EnrageVictim && occurred >= enrageReturnAt)
        {
            EnrageAnchor = occurred;
            Stage = XaiverUwuIntermissionStage.Enrage;
            return true;
        }
        if (Stage != XaiverUwuIntermissionStage.Intermission ||
            IntermissionAnchor is not long anchor || occurred < anchor || occurred < stepTime) return false;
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
        if (!Advance(pullId, now) || instance == 0 || started > now ||
            IntermissionAnchor is not long intermission || started < intermission) return false;
        if (Stage == XaiverUwuIntermissionStage.Intermission && oid == UltimaWeapon && step == 4 && action == Ultima && started >= stepTime)
        {
            ultima = instance;
            step = 5;
            return true;
        }
        bool trackedUltima = oid == UltimaWeapon && instance == ultima;
        if (Stage == XaiverUwuIntermissionStage.Suppression)
        {
            if (!suppressionAway || SuppressionAnchor is not long entry || started < entry || suppressionPurge) return false;
            if (trackedUltima && action is (LaserCenter or LaserRight or LaserLeft))
            {
                if (lasers == 3 || !casts.Add((action, started))) return false;
                ++lasers;
                return true;
            }
            if (trackedUltima && action == TankPurge && lasers == 3 && casts.Add((action, started)))
            {
                suppressionPurge = true;
                return true;
            }
            return ((trackedUltima && action == LightPillar) || (oid == Ifrit && action == Eruption) ||
                (oid == Garuda && action == MistralSongCone)) && casts.Add((action, started));
        }
        if (Stage == XaiverUwuIntermissionStage.PostSuppression && trackedUltima &&
            ReturnAnchor is long returned && started >= returned)
        {
            if (postStep == 0 && action == Ultima) { postStep = 1; postCastAt = started; return true; }
            if (postStep == 1 && action == AethericBoom && started > postCastAt) { postStep = 2; postCastAt = started; return true; }
            if (postStep == 2 && started > postCastAt)
            {
                var order = action switch
                {
                    PrepareGaruda => WindFireEarth,
                    PrepareIfrit => FireWindEarth,
                    PrepareTitan => EarthFireWind,
                    _ => null,
                };
                if (order != null)
                {
                    primalOrder = order;
                    lastPrepare = started;
                    awaitingPrimalRaidwide = true;
                    Stage = XaiverUwuIntermissionStage.Roulette;
                    return true;
                }
            }
            return false;
        }
        if (Stage == XaiverUwuIntermissionStage.Roulette && primalOrder is { } expected &&
            completedPrimals < expected.Length && started >= lastPrepare)
        {
            var prepare = expected[completedPrimals];
            if (!awaitingPrimalRaidwide)
            {
                if (!trackedUltima || action != prepare || started <= lastPrepare) return false;
                lastPrepare = started;
                awaitingPrimalRaidwide = true;
                return true;
            }
            bool observed = prepare switch
            {
                PrepareGaruda => oid == Garuda && action == AerialBlast,
                PrepareIfrit => oid == Ifrit && action == Hellfire,
                PrepareTitan => oid == Titan && action == EarthenFury,
                _ => false,
            };
            if (!observed || !casts.Add((action, started))) return false;
            ++completedPrimals;
            lastPrepare = started;
            awaitingPrimalRaidwide = false;
            return true;
        }
        if (Stage != XaiverUwuIntermissionStage.UltimaAttackable || !trackedUltima ||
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
