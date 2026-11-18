---
title: On-menu question wording for gpt-6-luna
type: wayfinder:grilling
status: closed
blocked_by: []
assignee: claude (session 2026-11-13)
---

## Question

gpt-6-luna refuses or answers about 0 to the Gate's current `on_menu` question for orders that are fully on the menu. An explicit wording ("The menu is: …. Is every food or drink item the customer asks for on this menu (ignoring quantities and plural forms)?", with plain-text input) gives 0.98 (see [01-smoke-run](01-smoke-run.md)). Decide:

1. **Where the fix lives**: change the wording for **all** Providers in `GateQuestions.Build`, which means re-checking the typesafe/openjev/microsoft calibration, or make the wording a per-profile choice, or translate it in the Decisions wire only.
2. **Input**: send the Gate's state to the Decisions API as plain text (latest message plus the previous ones) instead of JSON text.
3. Whether the same wording issue affects the Split's `station_i` questions. The probe should cover it either way.

## Resolution (2026-11-13)

Measured with 3 runs per cell ([assets/wording.py](../assets/wording.py), [assets/wording2.py](../assets/wording2.py)). The input was JSON state.

| Message | typesafe | microsoft | gpt-6-luna, new wording |
|---|---|---|---|
| fully on menu (4 messages) | 0.98–0.99 | 0.99–1.00 | 1.00 |
| "a pizza and a latte" | 0.06 | 0.00 | 0.14–0.48 |
| "2 espressos, 1 burger" | 0.04 | 0.00 | 0.12–0.31 |
| fully off menu | 0.01–0.03 | 0.00 | 0.00–0.08 |

The old wording on gpt-6-luna was unstable: a refusal, 0.01 and 0.83 for the same order. A "strict" variant ("if even one item is not on the menu, the answer is no") was no better on mixed orders (up to 0.69).

**Decisions (user):**
1. **One wording for every Provider and both Gate modes**: "The menu is: …. Is every food or drink item the customer asks for on this menu (ignoring quantities and plural forms)?" Typesafe and microsoft are unaffected (measured); laya ignores on-menu.
2. **Input stays JSON**: plain text made no measurable difference, so there is no wire change.
3. **An order with an Off-Menu Item leads to a Clarification, never a silent drop.** For gpt-6-luna this means the `OnMenu` cut-off must sit above mixed-order noise (seen up to 0.48), so about 0.8. The exact value is decided in "Choose foundry-openai thresholds".
4. **Off-Menu Item** added to GLOSSARY.md.

**Done:** `GateQuestions.OnMenu(menu)` is used by `Build` and `BuildNoul`. A test pins the wording. 151/151 offline tests pass.
