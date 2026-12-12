# UCoB / UWU / TEA event-sync review

Baseline: XaiverRotation fa60bab8d231d2f1c0f17cf35de2f60595a51aa3. Reference: PromeRotation/MasterPlayer a2caabed7895d911fe73189cfd238f0fac430faf. PR timestamps are expected delays, not substitutes for a witnessed event.

| Duty | Reference phase signals and live behavior | Scope of this fixture |
|---|---|---|
| UCoB | Early sections are split by observed Neurolink spawns. Later Nael phase exit is gated on actor state and the P2BlockTransition rule. PR also explicitly waits for the actual Bahamut return. | Require the existing watched Bahamut instance, both tracked adds' exit evidence, targetable state and a Golden-only cast before queueing one opt-in test binding; wipe resets. Not a full Neurolink or Nael-rule port. |
| UWU | For the three primals, PR checks surviving phase actor HP/targetability to determine exit. Ultima 11597 marks a later split, not targetability. | Show the 11147 cast while still untargetable without firing the *separate* post-return 11143 binding. Wrong instance and death-era evidence cannot replay. Current preview labels both Ultima portions P4; 11597 remains a cue, not a new Xaiver phase. |
| TEA | PR observes both damaged/retired P2 bosses and gates Prime exit on HP ≤1 and no cast. Stasis occurs before Prime's targetable return. Calibration Alpha/Beta each include explicit disappear/return milestones. | Require both P2 actors, let Stasis display independently, then require selectable Perfect Alexander and a fresh cast for one opt-in test binding. Does not add disappear/return milestones within a phase. |

## Evidence and limits

- Reference sources: [UCoB phase state](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/StormbloodUltimate/BozjaEncounter.UCOB.cs#L427-L470), [UWU phase state](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/StormbloodUltimate/BozjaEncounter.UWU.cs#L420-L475), [TEA phase state](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/ShadowbringersUltimate/BozjaEncounter.TEA.cs#L666-L710) and [TEA timeline milestones](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/ShadowbringersUltimate/BozjaDelubrumTimeline.ShadowbringersUltimate.cs#L269-L432).
- Fixture data are synthetic object snapshots using already-mapped casts; there are no new IDs, targets or cast windows. FFLogs can corroborate cast ordering, but cannot prove actor visibility, the exact selectability edge, native submit or animation lock.
- Xaiver supports opt-in authored bindings for recognized observation casts. The production previews do not contain these test bindings. The fixture tests parser and playback queue eligibility; not the native game/action executor.
- Do not conflate an observation cue with permission for all bound attacks. Today `TriggerObservedBindings` matches a cast row and job; some supported cues intentionally occur in downtime (e.g. UWU 11147, TEA 18522). No generalized per-action same-phase/targetability gate is introduced here; the native self-target path should be considered separately from enemy-target checks. Pending actions and actual casts need live validation.
- No artifact published or installable package requested by this review.
