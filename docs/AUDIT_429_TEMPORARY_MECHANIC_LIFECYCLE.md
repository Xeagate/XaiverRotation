# .429 — temporary mechanic gates and ordinary rotation continuity (offline audit)

Base: commit 9df089707f6c4a8c046a2a3049774666eb9f0260, tree 17b6edf273347b0d73cdcb36200a08b2264b787a. No production change. These tests link actual selector / BMR adapters but substitute native state; not a live duty replay or claim of uptime.

| Adapters | Jobs | Ordinary native submission |
|---|---|---|
| Tank | PLD WAR DRK GNB | TankAutoRotation.Submit |
| Healer | WHM SCH AST SGE | HealerAutoRotation action path |
| Melee | MNK DRG NIN SAM RPR VPR | MeleeAutoRotation.Submit |
| Ranged | BRD DNC | RangedAutoRotation action path |
| Machinist | MCH | MachinistAutoRotation action path |
| Caster | BLM SMN RDM PCT | CasterAutoRotation action path |

All six ordinary action paths call Plugin.TrainingBlocksSubmission before native send. The shared guard does not alter mode, select a target, cancel an action or call Start/Stop. A freshly verified active stop may block; the disappearance of that particular barrier does not grant an action: native readiness/target/GCD/weave must still pass.

| Gate | Actual source | Release / boundary |
|---|---|---|
| Exact BMR 1–5 (gaze / no attack / cast restriction / forbidden target / unsafe action) | Plugin.BmrMechanicBlocksSubmission, bridge.ReadExternalActionBlock | Current IPC result each call, same session reason becoming 0 releases that veto; no cached prior answer. Positive cast restriction is for actual cast time in BMR provider. |
| Stock BMR Pyretic | XaiverStockBmrActionHold | Fresh same-module/type/scope double sample, mode 1 and seconds in [0,1]; subsequent negative or mode 0 releases, never inferred active after expiry. |
| Native own restrictions | XaiverNativeSubmissionStatus | Positive timer and matching spell/weaponskill/ability restriction, current local status only. |
| Verified own status stop | XaiverVerifiedStatusGate and Plugin.VerifiedEncounterStatusBlocksSubmission | Full duration expires when nonpermanent reaches zero; timed status zero is deliberately settlement-window while native status remains present, not an inferred perpetual stop cached from prior observation. Native status removal stops that veto. |
| Native enemy invulnerability | XaiverPveTarget.CanDamage | Offensive selector disallows confirmed immune target while immunity remains; legal selected target after immunity removal re-enters selection. |
| Hard self/other target | XaiverTargetSelector.CanContinueAuto/CanKeepObservedVisible; XaiverAutoTargetSync | Previously verified visible session target with absent native target may continue. Hard self/other target is not absent and still fails eligibility, with no new visible write from relation alone. When hard party relation resumes and native enemy remains legal, same selected target becomes eligible. CastTargetObjectId is independent and not a new grant. |
| Manual channel | XaiverManualChannelPolicy / CombatAutoRotation.PreserveManualChannel | PLD/AST/SAM/MCH/DNC local own source and positive remaining time only; when status vanishes/ends no channel gate. |
| BMR positional wait | XaiverBossModPositionBridge.WaitForAction and XaiverBossModPositionalPolicy.WaitForMovement | Exact existing movement goal and bounded cycle wait; native movement completion or wait deadline releases. |
| Timeline opener owner | XaiverTimelineExecutor.Tick, XaiverOpenerSequence.Next | Only while active sequence and current combat or native accepted send; disabled/expired entries skipped, original target changed terminates sequence; live mitigation veto/wait returns false so ordinary controller can run. |
| Native queue, cast, lock, confirmation | Ordinary adapters, XaiverActionCadence | Reads live native fields; confirmation receipt age <120 ms only. Current action queue/cast/lock must actually become legal. |
| Native action rejection | XaiverActionRejectionBackoff | Exact row+target, 500ms. Optional GCD priority/retry candidate behavior is separate and is not proven harmless by this lifecycle audit. |

Explicit terminal conditions remain terminal: controller Stop revokes mode; manual stop, control windows closed, explicit job disable, new actor/job/territory, native wipe/death according to settings, invalid recovery, duty completion, cutscene/zone transition except already verified narrow encounter leases, and opt-in post-combat stop. These are not ordinary transient mechanic waits. No automatic rearm or general cutscene recovery proposed. Ordinary UCoB P4→P5 intermission lease is already separately constrained; not generalized to Twister.

Emergency invulnerability is a separately opted-in self-only action evaluated before ordinary rotation and does not currently invoke the ordinary BMR/status submission guard. It is not covered by the all-21 ordinary action guard claim. No change in this audit.

Actual persistent Twister stop cause unconfirmed. Twister 9898 is a self-targeted cast in pinned BMR source, which does not prove its hard target changed; current target and cast target must be observed independently. The same hard-target scenario is a reproduced eligibility rejection, not a reproduced persistent attack stall. Need the user's current anonymous JSON during real symptom. Do not infer cause from static source alone.

Regression additions:
- NativeAutoTargetLoss: linked real selector and target receipt for 21 jobs; eligible>hard enemy-self>immune>eligible without new visible authorization.
- Stock BMR: same bridge, valid Pyretic to expired/no mode, then independently new valid hold.
- Exact BMR: same bridge each reason code 1–5 followed by 0.
- Distribution wiring: job-to-adapter count, common guard and no mode/target mutations, explicit terminal controller stop remains.
