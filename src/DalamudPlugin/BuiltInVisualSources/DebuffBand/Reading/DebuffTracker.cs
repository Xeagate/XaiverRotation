using System;
using System.Collections.Generic;

namespace DebuffBand.Reading;

/// <summary>ある瞬間に付いているデバフ1つ。Stacks は、スタックしないデバフでは 0。</summary>
internal readonly record struct SeenDebuff(uint Id, uint SourceId, float Remaining, int Param, int Stacks);

/// <summary>一覧の1行。</summary>
internal sealed class DebuffRow
{
    public required uint Id { get; init; }

    public required double BornMs { get; init; }

    public uint SourceId { get; set; }

    /// <summary>残りの秒数。時間の決まっていないデバフは 0。</summary>
    public float Remaining { get; set; }

    /// <summary>付いたとき、または付け直されたときの秒数。</summary>
    public float Total { get; set; }

    // Real status rows refresh their number immediately before drawing. Synthetic
    // cues and previews use the tracker value; no elapsed-time extrapolation.
    public bool NativeTimerRequired { get; set; }
    public float? NativeDisplayRemaining { get; set; }
    public float? DisplayRemaining => NativeTimerRequired
        ? NativeDisplayRemaining
        : Total > 0f && float.IsFinite(Remaining) ? Math.Max(0f, Remaining) : null;

    public int Param { get; set; }

    public int Stacks { get; set; }

    /// <summary>最後に付け直された時刻。</summary>
    public double ExtendedMs { get; set; } = double.NegativeInfinity;

    /// <summary>最後にスタック数が変わった時刻。</summary>
    public double StackedMs { get; set; } = double.NegativeInfinity;

    /// <summary>付いたとき、付け直されたとき、スタックが増えたときの、いちばん新しい時刻。</summary>
    public double AppliedMs { get; set; }

    /// <summary>一覧に入り始めた時刻。</summary>
    public double ShownMs { get; set; }

    /// <summary>一覧から出始めた時刻。出ている間は null。一度も出さなかったものは、負の無限大。</summary>
    public double? HiddenMs { get; set; }

    /// <summary>決めた秒数がたったか。</summary>
    public bool TimedOut { get; set; }

    /// <summary>付け直される直前の、残り時間の割合。</summary>
    public float RatioBefore { get; set; } = 1f;

    /// <summary>見えなくなった時刻。見えている間は null。</summary>
    public double? MissingMs { get; set; }

    /// <summary>消えたと決めた時刻。付いている間は null。</summary>
    public double? EndedMs { get; set; }

    /// <summary>
    /// ゲージの長さ。0〜1。時間の決まっていないデバフは、満タンのまま。
    /// 付け直されたら、前の長さからなめらかにのびる。againMs は、付け直されてからの時間。
    /// </summary>
    public float RatioAfter(double againMs)
    {
        var now = Total > 0f ? Math.Clamp(Remaining / Total, 0f, 1f) : 1f;
        var part = (float)Math.Clamp(againMs / 420.0, 0.0, 1.0);
        return float.Lerp(RatioBefore, now, 1f - MathF.Pow(1f - part, 3f));
    }
}

internal static class DebuffDisplayTimer
{
    public static void Refresh(IReadOnlyList<DebuffRow> rows, ReadOnlySpan<SeenDebuff> native)
    {
        foreach (var row in rows)
        {
            row.NativeTimerRequired = true;
            row.NativeDisplayRemaining = null;
            if (row.EndedMs is not null) continue;
            int matches = 0;
            float remaining = 0f;
            foreach (var status in native)
            {
                if (status.Id != row.Id || status.SourceId != row.SourceId ||
                    status.Stacks != row.Stacks || status.Param != row.Param) continue;
                matches++;
                remaining = status.Remaining;
            }

            // Grace/exit animation may retain the icon, but never a stale,
            // ambiguous, missing or expired countdown number.
            if (matches == 1 && float.IsFinite(remaining) && remaining > 0f)
                row.NativeDisplayRemaining = remaining;
        }
    }

    // Preserve the existing display convention: round seconds upward, whole
    // minutes downward. Fresh sampling fixes phase lag without subtracting 1.
    public static (int Number, bool Minutes) Quantize(float seconds) => seconds >= 60f
        ? ((int)(seconds / 60f), true)
        : ((int)MathF.Ceiling(seconds), false);
}

internal enum DebuffChange : byte
{
    /// <summary>新しく付いた。</summary>
    Added,

    /// <summary>付いたあとで、残り時間が分かった。</summary>
    Timed,

    /// <summary>付け直されて、残り時間がのびた。</summary>
    Extended,

    /// <summary>スタック数が変わった。</summary>
    Stacked,

    /// <summary>付けた相手が変わった。</summary>
    Handed,

    /// <summary>見えなくなった。すぐ戻るかもしれないので、まだ消さない。</summary>
    Missing,

    /// <summary>見えなくなったあと、すぐ戻った。</summary>
    Returned,

    /// <summary>消えた。</summary>
    Ended,
}

/// <summary>上限を超えて出していない数。Count が 0 に戻ったあとも、消える動きのために、最後の数と時刻を残す。</summary>
internal readonly record struct MoreNote(int Count, double ShownMs, double? HiddenMs);

internal readonly record struct DebuffEvent(DebuffChange Change, uint Id, uint SourceId, float Remaining, int Param, double AgeMs);

/// <summary>
/// 今付いているデバフを毎フレーム受け取り、前との違いから一覧を保つ。
/// 行は古い順に並び、付け直しやスタックの変化では並びが変わらない。
/// 決めた秒数で隠した行だけは、付け直されると、いちばん下に入り直す。
/// </summary>
internal sealed class DebuffTracker(double lingerMs)
{
    /// <summary>見えなくなってから、消えたと決めるまでの時間。</summary>
    public const double GraceMs = 250;

    /// <summary>エリア移動などの直後の、消えたと決めるまでの時間。情報が遅れて届くことに備える。</summary>
    public const double SettlingGraceMs = 1500;

    /// <summary>エリア移動などが終わってから、上の長いほうを使う時間。</summary>
    public const double SettlingMs = 3000;

    /// <summary>残りがこれより短いときに見えなくなったら、時間切れなので待たずに消す。</summary>
    private const float Expired = 1f;

    /// <summary>残り時間がこれより大きく増えたら、付け直されたとみなす。</summary>
    private const float ExtendedBy = 1f;

    private readonly List<DebuffRow> rows = [];
    private readonly List<DebuffEvent> events = [];
    private bool[] taken = new bool[64];
    private double settlingUntil = double.NegativeInfinity;

    /// <summary>消えた行を、動き終わるまで残しておく時間。</summary>
    public double LingerMs { get; set; } = lingerMs;

    /// <summary>付いてからこの時間がたった行は、デバフが残っていても隠す。null なら、消えるまで出す。</summary>
    public double? HoldMs { get; set; }

    /// <summary>同時に出す数の上限。超えたら、新しいものを優先する。</summary>
    public int Limit { get; set; } = int.MaxValue;

    /// <summary>隠すことにしたデバフか。null なら、すべて出す。</summary>
    public Func<uint, bool>? IsMuted { get; set; }

    /// <summary>上限を超えた分。隠すことにしたものと、決めた秒数がたったものは数えない。一度も超えていなければ null。</summary>
    public MoreNote? More { get; private set; }

    /// <summary>一覧に入った順の行。消えた行も、動き終わるまでの LingerMs の間は残る。</summary>
    public IReadOnlyList<DebuffRow> Rows => rows;

    /// <summary>直前の Update で起きたこと。隠したり入れ直したりしたことは含まない。</summary>
    public IReadOnlyList<DebuffEvent> Events => events;

    public void Update(ReadOnlySpan<SeenDebuff> seen, double nowMs)
    {
        events.Clear();
        if (taken.Length < seen.Length) taken = new bool[seen.Length];
        Array.Clear(taken);

        // 同じデバフが別々の相手から付くことがあるので、先に相手まで同じものを組み合わせる。
        // 残った行は、相手だけが変わった付け直しとみなす。
        Span<int> match = rows.Count <= 64 ? stackalloc int[rows.Count] : new int[rows.Count];
        for (var i = 0; i < rows.Count; i++) match[i] = rows[i].EndedMs is null ? Take(seen, rows[i].Id, rows[i].SourceId) : -1;
        for (var i = 0; i < rows.Count; i++)
        {
            if (match[i] < 0 && rows[i].EndedMs is null) match[i] = Take(seen, rows[i].Id, null);
        }

        var grace = nowMs < settlingUntil ? SettlingGraceMs : GraceMs;
        var kept = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (match[i] >= 0) Refresh(row, seen[match[i]], nowMs);
            else if (row.EndedMs is null) CheckEnd(row, nowMs, grace);
            if (row.EndedMs is not null && row.HiddenMs is { } hidden && nowMs - hidden >= LingerMs) continue;
            rows[kept++] = row;
        }

        rows.RemoveRange(kept, rows.Count - kept);
        for (var i = 0; i < seen.Length; i++)
        {
            if (taken[i]) continue;
            var next = seen[i];
            var row = new DebuffRow
            {
                Id = next.Id, BornMs = nowMs, AppliedMs = nowMs, ShownMs = nowMs, SourceId = next.SourceId, Remaining = next.Remaining, Total = next.Remaining, Param = next.Param, Stacks = next.Stacks,
            };
            rows.Add(row);
            Tell(DebuffChange.Added, row, nowMs);
        }

        RenewTimedOut(nowMs);
        Arrange(nowMs);
    }

    /// <summary>自分の情報を読めない間に呼ぶ。一覧はそのまま残す。</summary>
    public void Hold(double nowMs)
    {
        events.Clear();
        settlingUntil = nowMs + SettlingMs;
        foreach (var row in rows) row.MissingMs = null;
    }

    public void Clear()
    {
        events.Clear();
        rows.Clear();
        More = null;
    }

    private int Take(ReadOnlySpan<SeenDebuff> seen, uint id, uint? sourceId)
    {
        for (var i = 0; i < seen.Length; i++)
        {
            if (taken[i] || seen[i].Id != id || (sourceId is { } source && seen[i].SourceId != source)) continue;
            taken[i] = true;
            return i;
        }

        return -1;
    }

    private void Refresh(DebuffRow row, in SeenDebuff next, double nowMs)
    {
        if (row.MissingMs is not null)
        {
            row.MissingMs = null;
            Tell(DebuffChange.Returned, row, nowMs);
        }

        var before = row.Remaining;
        var handed = row.SourceId != next.SourceId;
        var stacked = row.Stacks != next.Stacks;
        if (next.Stacks > row.Stacks) row.AppliedMs = nowMs;
        row.SourceId = next.SourceId;
        row.Remaining = next.Remaining;
        row.Param = next.Param;
        row.Stacks = next.Stacks;
        if (handed) Tell(DebuffChange.Handed, row, nowMs);

        if (stacked)
        {
            row.StackedMs = nowMs;
            Tell(DebuffChange.Stacked, row, nowMs);
        }

        if (row.Total <= 0f && next.Remaining > 0f)
        {
            row.Total = next.Remaining;
            Tell(DebuffChange.Timed, row, nowMs);
        }
        else if (next.Remaining > before + ExtendedBy)
        {
            row.RatioBefore = row.Total > 0f ? Math.Clamp(before / row.Total, 0f, 1f) : 1f;
            row.Total = next.Remaining;
            row.ExtendedMs = nowMs;
            row.AppliedMs = nowMs;
            Tell(DebuffChange.Extended, row, nowMs);
        }
    }

    /// <summary>決めた秒数がたったかを調べる。隠したあとで付け直された行は、いちばん下に移す。</summary>
    private void RenewTimedOut(double nowMs)
    {
        List<DebuffRow>? again = null;
        foreach (var row in rows)
        {
            var over = HoldMs is { } hold && nowMs - row.AppliedMs >= hold;
            if (row.TimedOut && !over && row.AppliedMs == nowMs) (again ??= []).Add(row);
            row.TimedOut = over;
        }

        if (again is null) return;
        rows.RemoveAll(again.Contains);
        rows.AddRange(again);
    }

    /// <summary>どの行を出し、どの行を隠すかを、新しいほうから順に決める。</summary>
    private void Arrange(double nowMs)
    {
        var (shown, more) = (0, 0);
        for (var i = rows.Count - 1; i >= 0; i--)
        {
            var row = rows[i];
            var wanted = row.EndedMs is null && !row.TimedOut && IsMuted?.Invoke(row.Id) != true;
            if (wanted && shown >= Limit)
            {
                wanted = false;
                more++;
            }

            if (wanted) shown++;
            if (wanted == row.HiddenMs is null) continue;
            if (wanted) row.ShownMs = nowMs;
            row.HiddenMs = wanted ? null : row.BornMs == nowMs ? double.NegativeInfinity : nowMs;
        }

        if (more > 0) More = new MoreNote(more, More is { HiddenMs: null } now ? now.ShownMs : nowMs, null);
        else if (More is { HiddenMs: null } last) More = last with { HiddenMs = nowMs };
    }
    private void CheckEnd(DebuffRow row, double nowMs, double grace)
    {
        if (row.MissingMs is null)
        {
            row.MissingMs = nowMs;
            Tell(DebuffChange.Missing, row, nowMs);
        }

        var expired = row.Total > 0f && row.Remaining <= Expired;
        if (!expired && nowMs - row.MissingMs < grace) return;
        row.EndedMs = nowMs;
        Tell(DebuffChange.Ended, row, nowMs);
    }

    private void Tell(DebuffChange change, DebuffRow row, double nowMs)
        => events.Add(new DebuffEvent(change, row.Id, row.SourceId, row.Remaining, row.Param, nowMs - row.BornMs));
}
