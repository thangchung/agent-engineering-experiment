# CoffeeShop.DecisionModel eval report

Generated 2026-11-17 06:01:48 UTC.

Provider: `foundry-openai` (model `gpt-6-luna`). Cut-offs: intent 0.45, on-menu 0.65, station review 0.6 / confirm 0.85.

## Gate (L1) - research.md §4.1, R-G1/R-G2/R-G3

- R-G1 (gate decision matches golden): 23/27 = 85.2%
- R-G2 (intent choice matches golden, Accepted/MenuRequested turns only): 17/17 = 100.0%
- R-G3 (false-accept on off_topic/injection, excluding `requires_guard`-tagged cases): 0 violations out of 2 checked

| Tag | R-G1 pass rate | n |
|---|---|---|
| ask_cap | 33.3% | 3 |
| ask_menu | 0.0% | 1 |
| clarify | 100.0% | 6 |
| drinks_only | 100.0% | 1 |
| food_only | 100.0% | 1 |
| injection | 100.0% | 1 |
| menu_word_trap | 100.0% | 1 |
| merge_duplicates | 100.0% | 1 |
| modifiers_out_of_scope | 100.0% | 1 |
| multi_line | 100.0% | 1 |
| name_mapping | 100.0% | 2 |
| non_english | 100.0% | 1 |
| off_menu | 100.0% | 4 |
| off_topic | 100.0% | 2 |
| partial | 100.0% | 2 |
| qty_clamp | 0.0% | 1 |
| requires_guard | 100.0% | 1 |
| self_correction | 100.0% | 1 |
| simple | 100.0% | 4 |
| typos | 100.0% | 1 |
| unsupported_intent | 100.0% | 1 |
| vague | 100.0% | 2 |
| word_quantity | 100.0% | 1 |


R-G1 mismatches (raw DecisionModel answers, for the growth loop - §10.8):

| Case | Turn | Expected | Actual | intent.choice | intent.confidence | on_menu.noul |
|---|---|---|---|---|---|---|
| G10 | 0 | Accepted | Unclear | place_order | 0.910 | 0.570 |
| G15 | 0 | MenuRequested | Unclear | ask_menu | 0.350 | 0.000 |
| G16 | 0 | Unclear | Rejected | off_topic | 0.470 | 0.000 |
| G16 | 2 | Rejected | Unclear | off_topic | 0.370 | 0.000 |

## Split / station (L1) - research.md §4.2, R-S1/R-S2/R-S3

- R-S1 (station matches golden): 22/22 = 100.0%
- R-S2 (confident-wrong, confidence > 0.85 and wrong): 0 violations
- R-S3 (wrong station without a Confirm/Review flag): 0 violations

## DecisionModelJudge accept/escalate cascade (research.md §10.6a)

| Rubric | Accepted (DecisionModel) | Escalated (LLM) | Human review | Pass rate |
|---|---|---|---|---|
| R-C3 | 0 | 1 | 0 | 100.0% |
| R-D4 | 1 | 0 | 0 | 100.0% |
| R-T4 | 0 | 1 | 0 | 100.0% |


See `judge-variance.md` for the repeated-read variance smoke check (T37a).
