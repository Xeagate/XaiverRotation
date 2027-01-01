# 0.1.463 isolated countdown display timing correction

Based on combined 63668c20fea6441d80595c2437155431749b90ba.
Native countdown overlap is expected if the user's existing HideStandard
option is false; no preference is silently migrated or enabled. The original
renderer documents its whole-number rounding as native-style ceiling. With
replacement off, saved 0/1/2 decimal choice remains in effect (fractions
truncate); both modes use a verified current native remaining-time field,
not the smoothed animation end clock. This reads native countdown state,
not the original rendered text/pixels. A 9.45-second sample can therefore
intentionally read 9.4 in tenths mode and 10 in integer mode.

Replacement uses native-style integers, and only while the current sample
matches the accepted framework observation, exact addon/initiator identity
is present, value is positive/decreasing or recently progressing (100ms
sample/draw lease, maximum 350ms without progress), and count view reports
this frame submitted nontransparent vertices for the matching scene. At
the native addon callback and update, compare the latest raw field with
the exact covered integer again. Release (and invalidate the lease) for
missing/changed/stale/zero data, disable, unsafe scope, preview, original
CountdownFlare loaded, or exceptions. Never hide the native START or
cancellation. Keep custom START/cancel motion and sound as before when
observations permit. Original artwork and animation logic unchanged;
moving previous glyphs remain temporary decorative motion. Existing
CountView draw-list evidence cannot prove actual GPU visibility or the
game's exact rendered integer, so live visual acceptance remains pending.
No game action, countdown initiation, timeline, teaching or medicine
behavior changes. Native callback tests are source-linked mocks, not
actual Dalamud in-game execution.

## 0.1.465 follow-up

The previous replacement-only integer restriction documented above is now
superseded: replacement and display-only modes use the chosen 0/1/2 digits.
The host validates the exact current label and fraction before covering the
native addon and at every recheck. Original animation/texture source,
identity, freshness, positive-time and fail-open guards remain unchanged.
This is source-level validation, not a claim about the original UI text or
measured GPU pixels. Early long-countdown scene and local/party evidence
are tested, but there is no confirmed real-game cause for the reported
last-five-seconds-only behavior; an ephemeral settings diagnostic now shows
native evidence and draw state for the next live reproduction.
