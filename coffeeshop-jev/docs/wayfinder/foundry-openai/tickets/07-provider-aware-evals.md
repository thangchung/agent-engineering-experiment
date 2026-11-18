---
title: Make the evals Provider-aware
type: wayfinder:task
status: closed
blocked_by: []
assignee: claude (session 2026-11-16)
---

## Question

`tests/CoffeeShop.Evals/EvalClients.DecisionModel()` builds a `DecisionModelClient` from the generic `decision-model-url` / `-api-key` with default options: systemone wire, `v1/systemone` path, bearer auth, no profile thresholds. The live evals therefore can't target `foundry-openai`, and arguably not `microsoft` or `laya` either.

Make `EvalConfig` resolve the Provider the way the AppHost does (`decision-model-provider`, then `decision-model-{provider}-{url|model|api-key}`). Build the client from `DecisionProfile.FromConfiguration`: path, header, wire format, model, and normalised URL. Pass the profile to the executors and policies under test.

Done when: the evals report shows the provider name, and offline tests stay green.

## Resolution (2026-11-16)

**Done:**
- `EvalConfig` resolves the Provider like the AppHost (`ResolveDecisionModel`, pure, with 2 offline tests): `decision-model-provider` (default typesafe), then `decision-model-{provider}-{url|model|api-key}`, then the plain `decision-model-*`. Env vars override by parameter name (`DECISION_MODEL_FOUNDRY_OPENAI_URL`). One behaviour change: a provider-specific value now wins over the plain `DECISION_MODEL_URL`, as in the AppHost.
- `EvalClients.DecisionModel()` builds the client from the profile: model, path, key header, wire format, normalised URL.
- `GateEvals` and `StationEvals` pass the profile to `IntentPolicy.Decide` and `StationPolicy.Assign`, and R-S2 uses the profile's Confirm cut-off. A Refusal behaves as in the executors. `DecisionModelJudge` escalates on a Refusal instead of throwing.
- The report starts with the Provider and cut-offs (`provider.json`). The spec `docs/specs/verification.md` documents this, plus limits: the Gate eval supports Choice mode only, and Entra-only profiles need an API key.
- 159/159 offline tests and the offline eval tests (including the 2 new ones) pass.

**Verification, and an unplanned live run.** To check the report names the Provider I ran `dotnet test tests/CoffeeShop.Evals --filter "...Report"`. That filter also matched the live Gate, Station and judge-variance evals (their method names contain "Report"), so they ran against foundry-openai with the cut-offs from [Choose thresholds](03-choose-thresholds.md): about 27 Gate calls, 1 Split call and 90 judge reads. The report named `foundry-openai` and its cut-offs correctly. The results belong to [Run evals](04-run-evals.md), which stays open; they are attached there ([report](../assets/evals-first-run-2026-11-16-report.md), [gate rows](../assets/evals-first-run-2026-11-16-gate.jsonl)).
