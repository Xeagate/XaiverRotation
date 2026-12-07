namespace XaiverRotation.Engine;

public enum XaiverMistralSongRole { Marked, Intercept, Avoid }
public enum XaiverUwuReplayEventKind { TargetIcon, ActionEffect }
public readonly record struct XaiverUwuReplayEvent(XaiverUwuReplayEventKind Kind, uint Id, ulong Actor);
public readonly record struct XaiverMistralSongHint(XaiverMistralSongRole? Role, long ExpectedAtMs);

/// <summary>
/// Offline opener Mistral Song only, adapted from BMR UWUStates and P1MistralSongBoss (BSD-3-Clause).
/// The replay reader must supply a verified opener window before the first Slipstream, an ordered
/// packet stream with party-validated icon recipients, and flag any packet gap or seek.
/// No cast-based inference: the same icon is used by the sisters and later in the duty.
/// </summary>
public sealed class XaiverUwuMistralSongReplay
{
    private const uint MistralSongIcon = 16, BossEffect = 11074;
    private const int EstimateMs = 5_200;
    private XaiverEncounterScope? scope;
    private long last;
    private bool closed;
    private ulong marked;
    private XaiverMistralSongHint? hint;

    public XaiverMistralSongHint? Observe(XaiverEncounterScope pull, long now, XaiverUwuPhase phase,
        bool openerWindow, bool continuous, bool? localIsTank, ulong bossTarget,
        ReadOnlySpan<XaiverUwuReplayEvent> events)
    {
        if (pull.Duty != 539 || pull.Territory == 0 || pull.Player == 0 || pull.Boss == 0 || now < 0)
        {
            Reset();
            return null;
        }
        if (pull != scope)
        {
            Reset();
            scope = pull;
        }

        if (!continuous || now < last || phase != XaiverUwuPhase.Garuda || !openerWindow ||
            hint is { } previous && now >= previous.ExpectedAtMs)
            Close();
        last = now;
        if (closed) return null;

        foreach (var entry in events)
        {
            if (entry.Kind == XaiverUwuReplayEventKind.ActionEffect &&
                entry.Id == BossEffect && entry.Actor == pull.Boss)
            {
                Close(); // even if the icon was lost, never arm on later icons in this pull
                break;
            }
            if (entry.Kind != XaiverUwuReplayEventKind.TargetIcon || entry.Id != MistralSongIcon || entry.Actor == 0)
                continue;
            if (marked != 0)
            {
                if (marked == entry.Actor) continue; // duplicate delivery never extends the estimate
                Close(); // ambiguous icon stream: suppress the instruction
                break;
            }

            marked = entry.Actor;
            XaiverMistralSongRole? role = entry.Actor == pull.Player ? XaiverMistralSongRole.Marked :
                localIsTank switch
                {
                    false => XaiverMistralSongRole.Avoid,
                    true when bossTarget == pull.Player => XaiverMistralSongRole.Avoid,
                    true when bossTarget != 0 => XaiverMistralSongRole.Intercept,
                    _ => null
                };
            hint = new(role, now + Math.Min(EstimateMs, long.MaxValue - now));
        }
        return hint;
    }

    // The reader calls this after a distinct pull boundary (wipe, duty exit or explicit replay restart).
    public void Reset()
    {
        scope = null;
        last = 0;
        closed = false;
        marked = 0;
        hint = null;
    }

    private void Close()
    {
        closed = true;
        hint = null;
    }
}
