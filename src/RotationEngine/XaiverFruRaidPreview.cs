using System;
using System.Collections.Generic;

namespace XaiverRotation.Engine;

public enum FruReadOnlyPhase { AwaitingP1, P1, P2, CrystalIntermission, P3, P4, P5, Ended }
public enum FruCastObservation { Started, Effect }

public readonly record struct FruReadOnlyCue(uint ActionId, string Name, long AtMs, XaiverRaidBossCast? ExecutableBossCast = null);
public readonly record struct FruBossAnchor(ulong InstanceId, long FirstTargetableMs, bool Targetable);

/// <summary>Selected FRU signals only. Real actor events in; no gameplay outputs.</summary>
public sealed class XaiverFruRaidPreview
{
    public const uint Fatebreaker = 0x459B, ShivaP2 = 0x459F, IceVeil = 0x45A5,
        GaiaP3 = 0x45A7, ShivaP4 = 0x45A9, GaiaP4 = 0x45AB, Pandora = 0x45AF, Helper = 0x233C;

    private long _run, _lastMs;
    private readonly Dictionary<uint, FruBossAnchor> _bosses = new();
    private readonly HashSet<(ulong, uint, long, FruCastObservation)> _seen = new();
    private ulong _iceVeil;
    private readonly Dictionary<ulong, HashSet<uint>> _statuses = new();
    private readonly HashSet<ulong> _dead = new();
    private readonly HashSet<ulong> _settled = new();
    private bool _iceVeilCleared, _crystalClosed;

    public FruReadOnlyPhase Phase { get; private set; }
    public ulong IceVeilInstance => _iceVeil;
    public bool JunctionObserved { get; private set; }
    public bool CrystallizeTimeActive { get; private set; }
    public bool BothCurrentlyTargetable => Phase == FruReadOnlyPhase.P4 &&
        Boss(ShivaP4) is { Targetable: true } && Boss(GaiaP4) is { Targetable: true };

    public FruBossAnchor? Boss(uint oid) => _bosses.TryGetValue(oid, out var anchor) ? anchor : null;

    public void BeginRun(long run)
    {
        if (run <= _run) return;
        _run = run;
        _lastMs = 0;
        Phase = FruReadOnlyPhase.AwaitingP1;
        _bosses.Clear();
        _seen.Clear();
        _iceVeil = 0;
        _dead.Clear();
        _settled.Clear();
        _statuses.Clear();
        JunctionObserved = CrystallizeTimeActive = _iceVeilCleared = _crystalClosed = false;
    }

    public void EndRun(long run, long atMs)
    {
        if (!Accept(run, atMs)) return;
        Phase = FruReadOnlyPhase.Ended;
        CloseCrystal();
    }

    public void ObserveIceVeil(long run, long atMs, ulong instance, bool deadOrDestroyed)
    {
        if (!Accept(run, atMs) || instance == 0 || Phase != FruReadOnlyPhase.CrystalIntermission) return;
        if (!deadOrDestroyed && _iceVeil == 0)
            _iceVeil = instance;
        else if (deadOrDestroyed && _iceVeil == instance)
            _iceVeilCleared = true;
    }

    public void ObserveTargetable(long run, long atMs, uint oid, ulong instance, bool targetable)
    {
        if (!Accept(run, atMs) || instance == 0) return;
        if (_bosses.TryGetValue(oid, out var old))
        {
            if (old.InstanceId == instance)
                _bosses[oid] = old with { Targetable = targetable };
            return;
        }
        if (!targetable) return;
        var next = (Phase, oid) switch
        {
            (FruReadOnlyPhase.AwaitingP1, Fatebreaker) => FruReadOnlyPhase.P1,
            (FruReadOnlyPhase.P1, ShivaP2) => FruReadOnlyPhase.P2,
            (FruReadOnlyPhase.CrystalIntermission, GaiaP3) when _iceVeilCleared => FruReadOnlyPhase.P3,
            (FruReadOnlyPhase.P3, ShivaP4) => FruReadOnlyPhase.P4,
            (FruReadOnlyPhase.P4, GaiaP4) => FruReadOnlyPhase.P4,
            (FruReadOnlyPhase.P4, Pandora) => FruReadOnlyPhase.P5,
            _ => FruReadOnlyPhase.AwaitingP1
        };
        if (next == FruReadOnlyPhase.AwaitingP1) return;
        _bosses.Add(oid, new FruBossAnchor(instance, atMs, true));
        Phase = next;
        if (Phase == FruReadOnlyPhase.P5) CloseCrystal();
    }

    public FruReadOnlyCue? ObserveCast(long run, long atMs, uint oid, ulong instance, uint action,
        FruCastObservation kind, long eventId)
    {
        if (!Accept(run, atMs) || instance == 0 || eventId <= 0) return null;
        // The 40226 record is an instantaneous Helper effect, never a "boss can be hit" event.
        if (Phase == FruReadOnlyPhase.CrystalIntermission && oid == Helper && action == 40226 &&
            kind == FruCastObservation.Effect)
        {
            if (JunctionObserved) return null;
            JunctionObserved = true;
            return new(action, "融合", atMs);
        }
        if (kind != FruCastObservation.Started || Boss(oid)?.InstanceId != instance)
            return null;

        string? label = (Phase, oid, action) switch
        {
            (FruReadOnlyPhase.P1, Fatebreaker, 40144) => "暴風破",
            (FruReadOnlyPhase.P1, Fatebreaker, 40168) => "連鎖爆印銘刻",
            (FruReadOnlyPhase.P1, Fatebreaker, 40154) => "樂園絕技",
            (FruReadOnlyPhase.P1, Fatebreaker, 40170) => "光焰圓光",
            (FruReadOnlyPhase.P1, Fatebreaker, 40137) => "罪壤斷",
            (FruReadOnlyPhase.P1, Fatebreaker, 40133) => "燃燒擊",
            (FruReadOnlyPhase.P1, Fatebreaker, 40128) => "光焰圓光",
            (FruReadOnlyPhase.P2, ShivaP2, 40210) => "神聖射線",
            (FruReadOnlyPhase.P2, ShivaP2, 40179) => "鏡中奇遇",
            (FruReadOnlyPhase.P2, ShivaP2, 40212) => "光之失控",
            (FruReadOnlyPhase.P2, ShivaP2, 40189) => "光之海嘯",
            (FruReadOnlyPhase.P2, ShivaP2, 40224) => "絕對零度",
            (FruReadOnlyPhase.P3, GaiaP3, 40265) => "地獄審判",
            (FruReadOnlyPhase.P3, GaiaP3, 40266) => "時間壓縮・絕",
            (FruReadOnlyPhase.P3, GaiaP3, 40282) => "脈衝星震波",
            (FruReadOnlyPhase.P3, GaiaP3, 40269) => "延遲詠唱・遞進",
            (FruReadOnlyPhase.P3, GaiaP3, 40296) => "啟示",
            (FruReadOnlyPhase.P3, GaiaP3, 40300) => "記憶終結",
            (FruReadOnlyPhase.P4, ShivaP4, 40239) => "光與暗的龍詩",
            (FruReadOnlyPhase.P4, ShivaP4, 40247) => "死亡輪迴",
            (FruReadOnlyPhase.P4, GaiaP4, 40298) when !_crystalClosed && !CrystallizeTimeActive => "時間結晶",
            (FruReadOnlyPhase.P4, ShivaP4, 40229) => "神聖之翼",
            (FruReadOnlyPhase.P4, ShivaP4, 40230) => "神聖之翼",
            (FruReadOnlyPhase.P5, Pandora, 40306) => "光塵之劍",
            (FruReadOnlyPhase.P5, Pandora, 40310) => "死亡輪迴",
            (FruReadOnlyPhase.P5, Pandora, 40319) => "覆樂園",
            (FruReadOnlyPhase.P5, Pandora, 40316) => "星靈之劍",
            (FruReadOnlyPhase.P5, Pandora, 40326) => "潘朵拉魔盒",
            (FruReadOnlyPhase.P5, Pandora, 40327) => "失樂園",
            _ => null
        };
        if (label is null || !_seen.Add((instance, action, eventId, kind))) return null;
        switch (action)
        {
            case 40224: Phase = FruReadOnlyPhase.CrystalIntermission; break;
            case 40298: CrystallizeTimeActive = true; break;
            case 40230: CloseCrystal(); break;
        }
        return new(action, label, atMs);
    }

    public void ObservePlayerDeath(long run, long atMs, ulong player, bool dead)
    {
        if (!Accept(run, atMs) || player == 0) return;
        if (dead)
        {
            _dead.Add(player);
            if (CrystallizeTimeActive)
            {
                _settled.Add(player);
                _statuses.Remove(player);
            }
        }
        else
            _dead.Remove(player);
    }

    // Only verified P4 status IDs. No strategy, role, timing group or localized status name is inferred.
    public void ObserveCrystalStatus(long run, long atMs, ulong player, uint status, bool gained)
    {
        if (!Accept(run, atMs) || !CrystallizeTimeActive || player == 0 ||
            _dead.Contains(player) || _settled.Contains(player) ||
            status is not (3263 or 3264 or 2454 or 2460 or 2461 or 2462 or 2463))
            return;
        if (!gained && status is (3263 or 3264))
        {
            _statuses.Remove(player);
            _settled.Add(player);
        }
        else if (gained)
        {
            if (!_statuses.TryGetValue(player, out var statuses))
                _statuses.Add(player, statuses = new HashSet<uint>());
            statuses.Add(status);
        }
        else if (_statuses.TryGetValue(player, out var statuses))
            statuses.Remove(status);
    }

    public IReadOnlyCollection<uint> PlayerCrystalStatuses(ulong player) =>
        _statuses.TryGetValue(player, out var statuses) ? new List<uint>(statuses).AsReadOnly() : Array.Empty<uint>();

    private void CloseCrystal()
    {
        _crystalClosed = true;
        CrystallizeTimeActive = false;
        _statuses.Clear();
    }

    private bool Accept(long run, long atMs)
    {
        if (run <= 0 || run != _run || atMs < _lastMs || Phase == FruReadOnlyPhase.Ended) return false;
        _lastMs = atMs;
        return true;
    }
}
