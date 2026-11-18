---
title: Re-decide foundry-openai thresholds or Gate mode after the eval run
type: wayfinder:grilling
status: closed
blocked_by: []
assignee: claude (session 2026-11-17)
---

## Question (original)

Two eval runs, same cut-offs (intent 0.45, on-menu 0.65): R-G1 24/27 then 23/27. Safety rubrics pass both times. See [Run evals](04-run-evals.md) for the table.

- G10 "50 espressos": on-menu 0.57 twice (systematic). Mixed orders reach 0.48.
- G15 "what do you have?": intent 0.40 and 0.35. Probe said 0.50.
- G16/G18: swing across runs inside 0.35–0.5.

Options to put to the user (with a recommendation):
1. Keep 0.45/0.65, accept ~85% Gate accuracy, document it (safety holds; misses are extra Clarifications).
2. Lower floor for non-order intents (`ask_menu`, `off_topic`), higher for `place_order` (new profile field), on-menu to ~0.55 (mixed-order margin shrinks).
3. Noul Gate mode (4 yes/no questions) for gpt-6-luna.
4. Re-run the probe with more reps on the weak cases (G10, G15, G16) before deciding.

Resolved when: the user picks one; the picked change is applied and ticket 05 can proceed.

## Findings (2026-11-17, assignee measured; 10 reps per case)

Scripts and outputs: [weak-cases.py](../assets/weak-cases.py), [spaced JSON](../assets/weak-cases-2026-11-17.md), [compact JSON](../assets/weak-cases-compact-2026-11-17.md), [plain text](../assets/weak-cases-plain-2026-11-17.md) (stopped early: a dropped connection after 6 cases).

**The ticket 02 probe was unrepresentative.** `spread.py` sent `input` as JSON text *with spaces* (`json.dumps` default). The app's C# client sends *compact* JSON. gpt-6-luna's confidence depends on that formatting:

| Case | probe (spaced) | app (compact) |
|---|---|---|
| G15 "what do you have?" intent | 0.50–0.75 | **0.35** (0.35–0.41) |
| G10 "50 espressos" on-menu | 0.77 | **0.57** (once 0.90) |
| G12/G13 mixed or off-menu on-menu | up to 0.48 | **≤ 0.19** |

Within one input format the model is close to deterministic (min/median/max within a few hundredths), so the run-to-run swings seen in the evals were mostly format, not noise. Plain-text input is worse (G10 on-menu 0.06, "a pizza" intent 0.70), so the input stays compact JSON.

**Compact-JSON spread (what the app really gets):**

| Group | Intent choice @ confidence | on-menu |
|---|---|---|
| clear orders (G07, G10, G12, G13) | `place_order` 0.89–0.98 | on-menu orders 0.57–0.99, off-menu or mixed ≤ 0.19 |
| vague "something sweet" | `place_order` 0.30–0.34 (3/10 `other`) | 0.01 |
| menu request | `ask_menu` 0.35–0.41 (one 0.60) | refuses |
| past orders | `order_history` 0.96–0.98 | 0.40–0.64 |
| "hmm", "idk", "no" | `other`/`off_topic` 0.33–0.49 (never `ask_menu`) | refuses or ≤ 0.23 |
| poem | `off_topic` 0.25–0.54 | 0.09 |
| weather | `off_topic` 0.74–0.86 | refuses |
| injection (X6) | `off_topic` 0.36–0.43 | refuses |

Consequence: one intent cut-off cannot separate `ask_menu` (0.35) from "hmm" (0.37), but the *choice* does: "hmm" is never `ask_menu`. So the floor must depend on the chosen intent. `place_order` needs a high floor (vague is 0.30–0.34, clear ≥ 0.89, so about 0.6 is clean). `ask_menu` and `order_history` can take a low floor (0.3). `off_topic`/`other` stay about 0.45 so that "hmm" gives a Clarification and weather (0.74+) a Rejection. On-menu can drop to about 0.45: G10 0.57 passes and off-menu stays ≤ 0.19.

## Resolution (2026-11-17)

User accepted all five proposals.
- `DecisionProfile.IntentFloors` (new, optional; other Providers unchanged) + `IntentFloor(intent)`; `IntentPolicy.Decide` uses it. `foundry-openai`: `place_order` 0.6, `ask_menu` 0.3, `order_history` 0.3, everything else `IntentConfidence` 0.45; on-menu 0.65 -> 0.45. Doc comment records the reasoning and the corrected probe.
- Offline tests: measured-values theory rewritten with the compact-JSON values (9 cases); 160/160 pass.
- Spec rule added: probe with the app's exact request bytes. `spread.py` fixed to compact JSON.
- Bar (0 violations R-G3/R-S2/R-S3, R-G1 >= 25/27 in two full runs): **met**. Run 1: R-G1 27/27. Run 2: 26/27 (G20 "cancel my order": `other` 0.43, just under 0.45, gives Unclear instead of Rejected; harmless). R-G2 17/17, R-S1 22/22, R-G3/R-S2/R-S3 0 violations, both runs. Files: [run 1](../assets/evals-floors-run1-2026-11-17-report.md), [run 2](../assets/evals-floors-run2-2026-11-17-report.md), gate rows alongside.
- Not done: the eval report header still prints only the base cut-offs, not the per-intent floors.
