# Spec: Verification (tests, evals, formal models)

What "correct" means for a coding agent changing this repo. Run the layers in this order: 1, then 2, then 3, then 4.

## 1. Offline tests: `tests/CoffeeShop.Tests` (required on every change)

- `dotnet test tests/CoffeeShop.Tests`: about 160 tests with no network, using `FakeChatClient` and `ScriptedDecisionModelHandler`.
- Covers the policies, DecisionProfile, AG-UI endpoint, workflow, Decision Model client, SSE endpoints, each executor, agent setup, ServiceDefaults and the catalog client.
- **Architecture tests**: no project references between features (vertical slices), and no `float`/`double` for money.
- `FormalReplayTests`: replays a TLA+ counterexample as a regression test. Add one for every formal defect you fix.

## 2. Formal models: `formal/` (TLA+, required when touching concurrency or the ask loop)

`formal/run.sh` runs every config and compares it with its `expected.txt` ([ADR-0007](../adr/0007-tla-formal-models.md)).

| Model | Invariant | Config status |
|---|---|---|
| `ask-loop/AskLoop.tla` | `QuestionsBounded` | `sse`, `agui` pass; `sse-uncounted` fails (old behaviour, kept as a witness); **`agui-hostile` fails: open defect D1** in front-door-agui |
| `fulfilment/Fulfilment.tla` | `OutputCoversAllLines` | `code` passes; `no-validate` and `no-fallback` show why validation and fallback are needed |
| `answer-channel/AnswerChannel.tla` | `AnswerMatchesQuestion`, `NoOrphanPending` | **`code.cfg` fails: open defect (legacy, low priority)**; `atomic-consume.cfg` passes |

- When a defect is fixed, flip its `expected.txt` and add a replay test.
- `formal/ask-loop/.cfg` is a malformed stray file. Delete it.
- The repo skills `.agents/skills/verify-*` drive these checks.

## 3. Live evals: `tests/CoffeeShop.Evals` (before merging changes to routing or thresholds)

- They need live secrets and fail fast if those are missing.
- Golden data: `golden/orders.jsonl`, 22 tagged cases (simple, off_menu, vague, ask_cap, injection, non_english, typos, qty_clamp, …).
- Rubrics:
  - **R-G3**: no off-topic or injection case is Accepted. G19 is excluded until an injection guard exists.
  - **R-S2**: no confidently wrong Station.
  - **R-S3**: every wrong Station is Flagged.
- `DecisionModelJudge` cascade: accept at Decision Model confidence ≥ 0.6, otherwise escalate to an LLM judge, otherwise human review. `RubricSet`: R-C3, R-T4, R-D4.
- Output: `bin/Debug/net11.0/evals/out/report.md` and `judge-variance.md`.
- **Provider-aware**: the evals run against the Provider the AppHost is configured for (`decision-model-provider`, then `decision-model-{provider}-{url|model|api-key}`, same rule as the AppHost). They build the client from its `DecisionProfile` (path, key header, wire format, model, URL) and use its cut-offs. Any parameter can be overridden by an env var named after it, e.g. `DECISION_MODEL_FOUNDRY_OPENAI_URL`. `report.md` starts with the Provider and cut-offs used.
- Limits: `GateEvals` supports the Choice Gate mode only (it throws for laya's Noul mode), and Providers that sign in with Entra when there is no key (`microsoft`, `foundry-openai`) need an API key here. A Refusal is treated as in the app: Unclear at the Gate, Kitchen + Review at the Split, escalation in the judge.
- **Careful with `dotnet test --filter`**: several live tests have "Report" in their method names, so `--filter "Report"` runs them (and spends quota). To run only the offline report writer, use `--filter "FullyQualifiedName=CoffeeShop.Evals.Report.Build_FromEvalOutput_WritesReportMarkdown"`. Test classes run in parallel, so run the report writer *after* the live tests finish.

## 4. UI acceptance: `WebApp/acceptance/` (before merging UI or front-door changes)

`run.sh` uses `playwright-cli` against a running `aspire run` and covers A1–A8.
