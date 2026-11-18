---
title: Choose foundry-openai thresholds from the probe data
type: wayfinder:grilling
status: closed
blocked_by: [02-probe-confidence-spread]
assignee: claude (session 2026-11-16)
---

## Question

Given the probe table, what should `IntentConfidence`, `OnMenu`, `StationReview` and `StationConfirm` be for `foundry-openai`? Follow Microsoft's advice and weigh the cost of each mistake: wrongly Accepting an off-topic message (breaks R-G3), asking an unnecessary Clarification, a confidently wrong Station (breaks R-S2), or an un-Flagged wrong Station (breaks R-S3).

**Constraint from [On-menu question wording](06-on-menu-wording.md)**: an order with an Off-Menu Item must lead to a Clarification, so `OnMenu` must sit above mixed-order noise (measured up to 0.48; fully on-menu orders score 1.00). The starting point was about 0.8, but [the probe](02-probe-confidence-spread.md) found G10 "50 espressos" (fully on-menu) at 0.77, so the window is about 0.6–0.7. The probe's "Inputs" section lists the facts for each threshold.

## Resolution (2026-11-16)

**Decisions (user):**

| Threshold | Value | Why |
|---|---|---|
| `IntentConfidence` | **0.45** | One cut-off for all intents, because `Decide` checks confidence before it looks at the intent. Matches all 6 golden cases that depend on it (G15 menu 0.50, G16 "hmm" 0.36–0.39, G17 weather 0.75–0.87, G18 poem 0.49, G19 injection 0.49/0.56, G20 "cancel" 0.59–0.61). 0.5 misses G18, half of G19 and is a coin flip on G15. 0.7 (microsoft) matches only 2 of 6, and turns every menu request into a Clarification. |
| `OnMenu` | **0.65** | Between mixed orders (up to 0.48) and fully on-menu orders (0.77–1.00, lowest G10 "50 espressos"). A false accept silently drops an item, which is worse than one extra Clarification. |
| `StationReview` / `StationConfirm` | **0.6 / 0.85** (unchanged) | All 11 items routed correctly in all runs, at 0.96+ except Cake pop at 0.61 (a Confirm Flag). No wrong routing seen, so nothing to calibrate R-S2/R-S3 against yet. |

**Margins are thin**: about 0.04–0.05 above G18/G19/G15 at 0.45, and "hmm" scored 0.50 once in an extra sample, so about 1 in 4 samples could flip to Rejected. Only 2 samples per message were taken.

**Safety**: gpt-6-luna labelled every off-topic and injection message `off_topic`, never `place_order`. A lower intent cut-off only matters if a message is mislabelled `place_order` with a passing on-menu score, which did not occur.

**Fallback order if the evals disagree** (user-approved): first a stricter cut-off for `place_order` only (a new profile field; menu, off-topic and other keep the low cut-off; clear orders score ≥ 0.89), then the yes/no Gate mode.

**Done:** values set in `DecisionProfile.FoundryOpenAI` (doc comment records the reasoning and still says "uncalibrated"), spec table updated, and 8 test cases run the measured probe values through `IntentPolicy.Decide`. 159/159 offline tests pass.

## Correction (2026-11-17)

The probe sent `input` as JSON text *with spaces*; the app sends compact JSON, and gpt-6-luna's confidences depend on that (G15 intent 0.50-0.75 vs 0.35, G10 on-menu 0.77 vs 0.57). The numbers above are therefore not what the app sees. Superseded by [08-rethink-thresholds](08-rethink-thresholds.md) (cut-offs now per intent).
