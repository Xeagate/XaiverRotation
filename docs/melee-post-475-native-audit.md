# Post-0.1.475 Monk and Reaper native scheduler audit

Base: published 0.1.475 exact source ffe52a3459fa6d5b88bacc70a48048e776accc13. Independent candidate, no gameplay validation.

References: [official Monk](https://na.finalfantasyxiv.com/jobguide/monk/), [official Reaper](https://na.finalfantasyxiv.com/jobguide/reaper/), [The Balance Monk 7.4](https://www.thebalanceffxiv.com/jobs/melee/monk/basic-guide/), [The Balance Reaper 7.5](https://www.thebalanceffxiv.com/jobs/melee/reaper/basic-guide/), [RSR pinned 7.58](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/tree/aed18130c07f75761c9ec733156356a54c32786e/RotationSolver/Rotations/Melee). Verified action sheet source rows: MNK Tornado Kick3543, Elixir Field3545, Celestial Revolution25765, Flint Strike25882 (all Lv60), Rising Phoenix25768 Lv86, Phantom Rush25769 Lv90, Elixir Burst36948 Lv92; RPR Arcane Circle24405 Lv72 120s. The transformed MNK GCD rows are ClassJob0/IsPlayerAction false; no global native queue relaxation.

1. With the shared ordinary GCD predication open, MNK selector sets gcd/preview=false and tests Masterful Blitz native recast. The selected actual transformed row is not speculatively ready; once the third Beast Chakra consumed Perfect Balance the ordinary form fallback wins each early cycle. The narrow new reservation requires the exact learned/allowed native transformed row, original target shape, native range/footprint, and explicit no-recast readiness, only if a higher-priority expiring Reply did not win. It never submits an early blocked row, invents a morph, or blocks an unavailable/disabled native route. An actual ready frame still uses the original selection.
2. During committed Enshroud, the native-ready self-target Arcane Circle was blocked if a newly selected enemy had no personal Death's Design. This mark can't be refreshed in that committed phase, but the outgoing party buff remains legal. The existing ShroudArcaneCircle now requires the committed state and a damageable target rather than a mark, still requires 120s permission, no own Circle, native ready/individual skill preference, and existing Shroud weave/owed Void priority. Outside Shroud Design logic remains unchanged.

Both exact old-source fixtures reproduce; new source fixtures cover 77 + 272 cases. No game input, live acceptance, or broad job rotation redesign.

## Separate ranged-candidate follow-up

3. The native transformed Harvest Moon24388 (Lv82, Soulsow) is an instant ranged spell with ClassJob0/IsPlayerAction false. At an engaged 3–25y distance, ordinary speculative Harpe24386 was selected if exact Moon was rejected only by native recast. The existing ranged branch now reserves that true-ready frame only for the explicitly allowed learned exact Moon with native no-recast readiness, legal range/footprint, no committed sequence, and Soul at most90. Native unavailable/disabled/blocked Moon allows original Harpe behavior; moving hardcast restriction and instant Harpe remain unchanged. Added 29 exact source-linked cases, including an old fixture failure. This uses the same shared early-queue pattern as prior advanced transformations, but is a distinct native ranged selection route.

## Excluded tradeoff, not counted as a new defect

Prior audit .066/.067 documented Lv70–71 Guren fallback before Senei unlock. Current .475 chooses Guren only in area mode, and the global three-target footprint restriction also rejects it on a single target. Official Samurai sheet confirms Guren7496 begins Lv70 quest, Senei16481 begins Lv72, shared timer becomes 60s only at Lv94; [pinned RSR SAM_Reborn](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/aed18130c07f75761c9ec733156356a54c32786e/RotationSolver/Rotations/Melee/Samurai/SAM_Reborn.cs#L150) permits Guren without AoE count only when Senei is not learned. The explicit three-target user preference and already documented older fix preclude changing/counting this without separate approval. No change.

## Separate Samurai live resource follow-up

4. Native Shoha16487 consumes three Meditation stacks; the live API15 SAMGauge.MeditationStacks getter is documented [here](https://dalamud.dev/api/Dalamud.Game.ClientState.JobGauge.Types/Classes/SAMGauge/). Official job guide identifies Iaijutsu/Ogi as stack generators. Pinned RSR SAM source line110 and 133 distinguishes the next Meditation-producing GCD. Old .475 held a ready Shoha during an imminent Ikishoten cooldown even when the actual next native eligible Iaijutsu/Ogi would overcap. The narrow guard requires observed three stacks, actual ready exact Shoha, the original selector's exact learned native no-recast-ready Meditation-producing row and geometry; only then clear full stacks ahead of optional burst preparation. The previous fixed opener Meikyo, expiring Zanshin, positional and committed GCD ownership, and ordinary bounded Shoha hold remain. Kaeshi repeats do not qualify. 97 exact source-linked cases and old failure verified; no live game claim.

## Ninja native combo resource boundary

5. Official Ninja guide confirms Shukiho III at Lv84: Aeolian Edge/Armor Crush combo generates 15 Ninki; an active Bunshin shadow adds 5. Native status1954 is independently identified in original BMR NIN action definitions and the official guide confirms its effect. Old fixed 15-point reserve permitted Ninki85 to hold for an imminent party-buff cooldown even when the exact next combo would gain20. New code only recognizes the overlooked 81–85 boundary, Lv84+, a verified native legal combo finisher2255/3563, no available paid/powered Mudra, no pending Kassatsu or TCJ start, no active Phantom/Raiju, ready existing Ninki spender and matching own shadow status with positive stack and measured duration surviving next GCD. Higher existing strike/urgent weaves and ordinary hold remain. 50 new exact-source tests pass; old exact source fails. See [official Ninja guide](https://na.finalfantasyxiv.com/jobguide/ninja/) and [The Balance Ninja basic guide](https://www.thebalanceffxiv.com/jobs/melee/ninja/basic-guide/).

## Fresh structured sweep and negative results

| Risk scenario | Source observation / disposition |
|---|---|
| MNK third Beast Chakra consumed before speculative queue | New defect 1, verified exact old-fail/new-pass. |
| MNK expiring Fire/Wind Reply vs Blitz | Existing expiring Reply selection takes first priority; new fixture verifies both. No separate count. |
| MNK disabled/unknown native Blitz or missing target | Existing preference/native gate; new fixture preserves legal ordinary fallback. No separate count. |
| MNK synced Lv50–59 vs Lv60+ Perfect Balance | Existing IsStandaloneBalanceLevel/MayStartBalance, native observed form rather than fabricated Chakra; no independently proven new fault. |
| MNK out-of-range Reply, Chakra and Meditation | Existing native exact ranged guard, engaged target and separate ability receipt; no new verified failure. |
| NIN Mudra first-sign unconfirmed and Rabbit | Existing bounded recovery/backoff with native exact Rabbit, own target and 4.5-second deadline. Prior source tests cover; no repeat count. |
| NIN Mudra target change or wrong native morph | Existing clears local ownership and waits native reset; no new proven defect. |
| NIN TCJ target change and native status gap | Existing tcjTarget pin, exact variant/duplicate receipt, range bound and pending timeout protect accepted plugin route. Manual active TCJ continuation is an unresolved intentional permission distinction; no patch/count. |
| NIN active Bunshin Lv84+ combo Ninki cap | New defect 5, verified exact old-fail/new-pass. |
| SAM committed Kaeshi/Iaijutsu ordinary queue | Existing exact preview reserve and bounded repeat grace in .475, no repeat count. |
| SAM Meditation cap before Iaijutsu/Ogi | New defect 4, verified exact old-fail/new-pass. |
| SAM Higanbana native target/expiry and low-HP conservation | Existing own-target status, accepted-target handoff, explicit conservation only under verified ordinary boss health; no new proven failure. |
| SAM Lv70–71 Guren only available cooldown | Explicit old acknowledged regression and separate three-target preference tradeoff, no count or patch. |
| RPR current target Design absent during Shroud | New defect 2, verified exact old-fail/new-pass. |
| RPR engaged ranged Harvest Moon vs Harpe | New defect 3, verified exact old-fail/new-pass. |
| RPR committed Executioner/Perfectio and positional | Existing .475 exact native range, pending and speculative handoff tests; no repeat count. |
| RPR Soul Slice charge max at Lv76–77 | Tempered Soul Lv78 adds second charge; .475 pressure specifically max2. Single-charge sync boundary is a remaining design/risk scenario of an already-fixed user charge-cap issue, not counted or changed without separate review. |
| RPR own Design refresh and Arcane opening | Existing .475 observed-pull correction, actual-ready party buff order, no repeat count; outside Shroud unchanged. |

This is source and deterministic native-mocked review, not live combat verification. Do not inflate counts for branches sharing the same defect or uncertain intentional policies.
