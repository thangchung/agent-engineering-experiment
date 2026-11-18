---
title: Smoke run against the live Foundry deployment
type: wayfinder:task
status: closed
blocked_by: []
assignee: claude (session 2026-11-13)
---

## Question

Does `foundry-openai` work end to end against the real deployment? Run one clear order (e.g. "2 lattes and a muffin") through `aspire run`, plus one direct client call that is expected to fail (bad deployment name), and record:

- HTTP status, `model` returned and token usage for the Gate and Split calls;
- whether the request shape is accepted (no 400) and every answer maps (no missing `name`);
- the **actual error body shape** for the failure (is it `{error:{code,message}}`?);
- any `refusal` answers seen;
- rough Gate latency.

**Precondition (HITL, user)**: AppHost user secrets `decision-model-provider`, `decision-model-foundry-openai-url`, `-model` and `-api-key` are set (see `docs/specs/hosting.md`). After that the agent runs the rest.

Resolved when: the order completes, or the first failure is diagnosed and recorded.

## Resolution (2026-11-13)

**Setup**: the config lives in `src/AppHost/appsettings.Development.json` (untracked), not in user secrets: provider `foundry-openai`, URL is the project endpoint `…services.ai.azure.com/api/projects/coffeeshop-project`, deployment `gpt-6-luna`. AppHost cut it to the host, and the `decision-model` external service got `https://coffeeshop-project-resource.services.ai.azure.com/` (Unhealthy, as expected: there is no `/health`).

**Wire format works.**
- `POST /orders {"text":"2 lattes and a muffin"}` went through; the Gate call was accepted (no 400) and every answer mapped by `name`.
- `gate` event: `intentChoice=place_order`, `intentConfidence=0.96`, `onMenuNoul=0.01`, `modelName=gpt-6-luna`.
- Direct calls take about **1.1–1.5 s**.
- **Error format** (bad question type → 400): `{"error":{"message","type":"invalid_request_error","param","code":"invalid_value"}}`. `TryReadDetail`'s `error` branch already covers it.

**First failure: the on-menu question.** For an order whose items are all on the menu, the Gate went **Unclear** (Clarification) instead of Accepted, because `on_menu` came back near 0. Direct probe ([assets/probe.py](../assets/probe.py)):

| input | instructions | answer |
|---|---|---|
| app's JSON state | app's wording (+ "History for context") | **refusal** |
| plain text | app's wording | 0.17 |
| plain text | "The menu is: …. Is every food or drink item the customer asks for on this menu (ignoring quantities and plural forms)?" | **0.98** |

The cause looks like the wording (plural "lattes" vs "Latte", quantities) plus JSON-wrapped input. The wire format is not at fault. The Split was not reached: the legacy SSE path waited on the Clarification until curl's 120 s timeout.

**Surfaced**:
- "Make the evals Provider-aware": `EvalClients.DecisionModel()` ignores profiles and the wire format, so the evals can't run on `foundry-openai` as they stand. It blocks the eval run.
- The "on-menu quality" fog item graduated to "On-menu question wording for gpt-6-luna", which blocks the probe.
