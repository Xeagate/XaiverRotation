# Ninja timing reference — RotationSolver Reborn 7.5.8.30

Observed reference: [NIN_Reborn.cs](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/299c6d0deacff321f6113c1be956de309f42911d/RotationSolver/Rotations/Melee/Ninja/NIN_Reborn.cs), tagged 7.5.8.30, and its [native action settings](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/299c6d0deacff321f6113c1be956de309f42911d/RotationSolver/Rotations/Melee/Ninja/NinjaRotation.cs).

Behavior compared: RSR separates a proposed ninjutsu from a dispatched native step, uses a bounded observation wait, handles the confirmed Rabbit Medium failure form before other actions, and allows practical ordinary GCDs when there is no active mudra/TCJ sequence.

Xaiver implementation is independent: preserve current ownership and same-target checks; only release an unconfirmed first input once the native slot is exactly neutral and no active mudra status is seen after 1,000 ms; back off further automatic mudra starts for 2,500 ms without preventing ordinary GCDs. Recover exact Rabbit Medium (2272) only for a recent sequence owned by Xaiver, on self, with verified game readiness and existing skill permission. Never deliberately generate a failure, take over a manual sequence, override a target change, or bypass client action locks. No automatic Hide, movement ability, or status cancellation was imported.

The file review and synthetic regression tests do not establish that any specific live pause had one of these causes. Verify in the international/Taiwan client with the actual job and target state.
