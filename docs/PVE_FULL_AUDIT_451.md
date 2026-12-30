# PvE full-audit candidate on 0.1.451.0 (unpublished)

Base: 9b5c7b10a24edcfe1a02ad9c0daeeafe668b5ef0. This candidate changes no formal version or feed.

## Confirmed regression and isolated repair

Candidate-scoring snapshots of eligible engaged enemies are intentionally cached within a dispatch. Previously, final ordinary AoE submission could reuse that cached set after the final target count fell below three. A source-linked fixture on the unmodified guard threw "job 19 final removed third target". Final known AoE submissions now freshly observe the eligible cohort and verify the already selected targeted aim without choosing a replacement. Candidate scoring retains its original cache; native eligibility and geometry remain, including pre-existing scoped Monk rules. No wider area thresholds, role settings, timeline authorization, or other action priorities changed.

NativeAutomaticArea source-linked fixture covers 84 same-dispatch cohort-loss cases (21 jobs × removal/death/movement/lost engagement), smart/manual aim loss and recovery, all 21 job roots, plus 4200 native area-entry effective level and quest states (21 × level 1–100 × locked/unlocked).
Action-row levels/quests in the fixture were independently compared with xivapi/ffxiv-datamining revision 5d45773d, en/Action.csv git blob 515b673829eedcefb61a2f1a9439393c9890ae5a.

## Coverage distinctions

- RotationEngine smoke suite: 210 synthetic PvE role fixtures twice across 21 jobs; separately scoped PvP; supported job/timeline/presentation/condition checks.
- NativeAutomaticArea: actual guard/area-route source under synthetic object table and native service stubs; tests all effective levels for area entry, not all live skill sequences.
- Distribution: 673 tests including live GCD queue wiring, ordinary maximum-two weave budget boundaries, ranged fallback wiring, per-job settings, target legality, stop/hold controls, timeline edit and HUD wiring. Static source checks are not live gameplay.
- Native role-specific fixture suites cover low-sync/quest states, resource gates, native range/LOS and cast state; core also includes tank mitigation, active timeline versus fallback, stop/resume, zero-enemy safety, and editor/import boundaries.
- Native API15 compilation and Windows/Chromium workflow are separate candidate CI gates. No user computer, actual game, live duty or installed plugin was used. Full live sequences, timing under actual latency, dynamic status/native-client behavior and visible HUD behavior remain unverified. No statement of completeness across every actual job rotation is made.
