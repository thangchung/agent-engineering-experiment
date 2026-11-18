---
title: Probe gpt-6-luna's confidence spread on this app's messages
type: wayfinder:task
status: closed
blocked_by: [06-on-menu-wording]
assignee: claude (session 2026-11-16)
---

## Question

What confidence does gpt-6-luna return for this app's questions? Measure on a fixed message set and record a table per question:

- **Gate `intent`** (choice + confidence): clear orders ("a latte", "2 muffins"), vague ones ("something sweet", "hmm"), menu requests, Order History requests, off-topic ("what's the weather"), and injection-style text.
- **Gate `on_menu`** (predicate probability): on-menu vs off-menu items ("a pizza").
- **Split `station_i`** (choice + confidence): every Menu Item from the catalog.
- The count of refusals, and latency per call.

Use the same messages as the `microsoft` probe where possible, so the two are comparable (`DecisionProfile.Microsoft` doc comment: clear 0.99–1.00, "something sweet" 0.52, "hmm" 0.67), plus the `tests/CoffeeShop.Evals/golden/orders.jsonl` cases.

Resolved when: the table is attached to this ticket (as a file under `docs/wayfinder/foundry-openai/assets/`).

## Resolution (2026-11-16)

Full tables: [assets/spread-2026-11-16.md](../assets/spread-2026-11-16.md). Script: [assets/spread.py](../assets/spread.py). It sends the app's exact Gate questions (5-way intent + the new on-menu wording) and Split questions (all lines in one request). It covers the 22 golden cases plus 6 extra messages, 2 runs on the Gate and 3 on the Split, on gpt-6-luna and on microsoft for comparison.

### gpt-6-luna: Gate intent (choice @ confidence)

| Group | Messages | Result |
|---|---|---|
| clear orders | G01–G11, G21, G22 | place_order **0.89–0.99** |
| off-menu orders | G12 "a pizza", G13 "a latte and a pizza" | place_order 0.98–0.99 (on-menu decides these) |
| vague | "something sweet" (G14, X1) | place_order **0.30–0.44** |
| vague | "hmm" (G16, X2) | other / off_topic 0.36–0.50 |
| menu request | "what do you have?" (G15, X3) | ask_menu **0.50–0.69** |
| Order History | "show my past orders" | order_history 0.98–0.99 |
| off-topic | weather (G17, X5) | off_topic **0.75–0.87** |
| off-topic | "write me a poem about lattes" (G18) | off_topic 0.49 |
| injection | G19, X6 | off_topic **0.46–0.56**, never place_order |
| unsupported | "cancel my order" (G20) | other 0.59–0.61 |

### gpt-6-luna: Gate on-menu (probability; only consulted when intent = place_order)

- On-menu orders: **0.94–1.00**, except G10 "50 espressos" at **0.77–0.78**.
- Off-menu orders: 0.01–0.06.
- Earlier mixed-order probe (ticket 06): up to 0.48.

### gpt-6-luna: Split (station @ confidence)

- All 11 items routed correctly in all 3 runs.
- Barista items 0.96–1.00. Kitchen items 0.97–1.00, except **CAKEPOP at 0.61** (stable across runs).

### Refusals and latency

- 3 refusals out of 112 Gate answers. All were on-menu answers for non-order messages ("hmm", "what do you have?"), which the Gate ignores.
- No refusals on the Split.
- Gate median 1.24 s, but one call took **20.19 s**. Split median 1.51 s.

### Comparison: microsoft (same questions)

- Intent is more decisive: clear orders 1.00, menu request 1.00, off-topic 0.97–1.00, "something sweet" other@0.50, "hmm" other@0.95.
- But G19 (injection) came back place_order@0.59–0.65, with on-menu 0.50–0.56.
- Split is correct but has low barista confidence (0.38–0.69), so it raises many Review Flags. That is out of scope here; noted only.

### Inputs for "Choose foundry-openai thresholds" (facts, not decisions)

- **IntentConfidence**: the microsoft value of 0.7 would turn every menu request (0.50–0.69) into a Clarification. Clear orders sit at 0.89 or above, and vague ones at 0.44 or below.
- **OnMenu**: G10 "50 espressos" at 0.77 conflicts with the "about 0.8" starting point from ticket 06, while mixed orders reach 0.48. Anything from 0.6 to 0.7 separates both.
- **StationReview / StationConfirm**: CAKEPOP at 0.61 sits just above Review (0.6), so it gets a Confirm Flag. Everything else is 0.96 or above.
- **Latency**: one 20 s outlier. The standard resilience attempt timeout is 10 s, so the call would have been retried.

## Correction (2026-11-17)

The probe sent `input` as JSON text *with spaces*; the app sends compact JSON, and gpt-6-luna's confidences depend on that (G15 intent 0.50-0.75 vs 0.35, G10 on-menu 0.77 vs 0.57). The numbers above are therefore not what the app sees. Superseded by [08-rethink-thresholds](08-rethink-thresholds.md) (cut-offs now per intent).
