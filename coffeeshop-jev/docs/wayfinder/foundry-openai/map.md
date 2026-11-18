---
label: wayfinder:map
title: Calibrate the foundry-openai Provider
---

# Calibrate the foundry-openai Provider

## Destination

`foundry-openai` (Azure OpenAI Decisions API, gpt-6-luna) moves from **uncalibrated** to **supported**:
- it works live against the Foundry deployment;
- its thresholds are set from measured confidence on this app's own messages;
- evals R-G3, R-S2 and R-S3 pass on it;
- `DecisionProfile.FoundryOpenAI`'s doc comment records the measured spread, as the `microsoft` and `laya` profiles do.

## Notes

- Tracker: local markdown. Tickets are in [tickets/](tickets/), with `type`, `status` (open/closed), `blocked_by` and `assignee` in their front matter. A ticket is claimed by setting `assignee` before any work starts.
- **Execution override**: once the user's key is set, the agent runs the measurement tickets itself (`aspire run`, probe calls, `dotnet test tests/CoffeeShop.Evals`). The user makes the decisions: grilling tickets are HITL.
- Read first: [GLOSSARY.md](../../../GLOSSARY.md), [research](../../research/openai_decisionmodel_research.md), [decision-model-client spec](../../specs/decision-model-client.md), [verification spec](../../specs/verification.md), [ADR-0002](../../adr/0002-provider-profiles-by-config.md), [ADR-0008](../../adr/0008-one-client-two-wire-formats.md).
- Skills: `grilling` + `domain-modeling` for grilling tickets.
- Secrets: never copy key values into tickets or commits. Record only *where* they are set (AppHost user secrets).
- Code already built (2026-11-13): wire translator, profile, Refusal handling, 10 offline tests.

## Decisions so far

<!-- one line per closed ticket: [title](tickets/file.md): gist -->

- [Smoke run against the live Foundry deployment](tickets/01-smoke-run.md): the wire format works live (intent 0.96, about 1.3 s, error format handled), but the Gate's on-menu question refuses or answers about 0 on fully on-menu orders. Explicit wording fixes it (0.98).
- [On-menu question wording for gpt-6-luna](tickets/06-on-menu-wording.md): one explicit wording for all Providers (typesafe and microsoft unaffected); input stays JSON; an Off-Menu Item always leads to a Clarification, so gpt-6-luna's on-menu cut-off must clear mixed-order noise (up to 0.48, so about 0.8).
- [Probe gpt-6-luna's confidence spread on this app's messages](tickets/02-probe-confidence-spread.md): Split is perfect (CAKEPOP 0.61, everything else ≥ 0.96). Intent separates clear orders (≥ 0.89), vague (≤ 0.44) and off-topic (0.75–0.87), but menu requests sit at 0.50–0.69. On-menu has a 0.77 outlier (G10), so the cut-off belongs in 0.6–0.7, not 0.8. Gate median 1.24 s with one 20 s outlier.
- [Choose foundry-openai thresholds from the probe data](tickets/03-choose-thresholds.md): intent 0.45 (matches all 6 golden cases that depend on it, thin margins), on-menu 0.65, stations 0.6/0.85 unchanged; applied in the profile, still labelled uncalibrated. If the evals flake: stricter `place_order`-only cut-off first, then Noul Gate mode.
- [Make the evals Provider-aware](tickets/07-provider-aware-evals.md): the evals now resolve the Provider like the AppHost and use its profile, wire format and cut-offs; the report names the Provider. An unplanned live run (a too-broad test filter) gave first eval data, recorded on the open eval ticket: R-G3, R-S2 and R-S3 all pass, but the Gate matched golden on only 24/27 (G10, G15, G18 sat just across the thin margins).
- [Run evals R-G3, R-S2, R-S3 on foundry-openai](tickets/04-run-evals.md): full run passes all safety rubrics (0 violations) and the judge cascade, but Gate accuracy is 23/27: G10 is systematically below the on-menu cut-off, G15 sits under the intent cut-off, G16/G18 swing between runs. Threshold decision reopened as [ticket 08](tickets/08-rethink-thresholds.md).
- [Re-decide thresholds after the eval run](tickets/08-rethink-thresholds.md): the probe had sent spaced JSON, the app sends compact JSON, and gpt-6-luna reads them differently, so the earlier cut-offs were set on wrong data. Re-measured with the app's bytes: per-intent floors (`place_order` 0.6, `ask_menu`/`order_history` 0.3, others 0.45), on-menu 0.45. Two full eval runs: R-G1 27/27 and 26/27, all safety rubrics 0 violations.
- [Mark foundry-openai supported](tickets/05-mark-supported.md): profile comment, spec table and PRD updated; the destination is reached.

## Not yet specified

- **Gate mode for gpt-6-luna**: if the 5-way intent choice separates clear, vague and off-topic messages poorly, should the Gate switch to Noul mode (4 yes/no questions)? Depends on the probe data.
- **Latency**: the probe saw a median of 1.2–1.5 s, with one 20 s outlier in 112 calls. Is the standard resilience handler (10 s per attempt, 30 s total) enough, or does gpt-6-luna need its own timeout? Watch for this in the eval run before deciding. Pricing comes up only if latency or cost is a problem.

## Out of scope

- Entra ID sign-in and the `ai.azure.com` vs `cognitiveservices.azure.com` scope question. The user signs in with an API key; the Entra code path stays in place, unverified.
- Image input to the Decision Model.
- Making `foundry-openai` the default Provider.
- Switching to the OpenAI SDK's `DecisionsClient` (see ADR-0008).
- Cost optimisation and pricing analysis, unless the latency fog item raises it.
