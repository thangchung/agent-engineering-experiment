# Spec: Decision Model client and Providers

Slice: `src/DecisionModel.Client/`, plus `src/CounterService/Features/Orders/Workflow/DecisionProfile.cs`. Terms: [GLOSSARY.md](../../GLOSSARY.md).

## Purpose

A small typed HTTP client for any Provider that speaks the Jev-compatible `systemone` API (choice, score and noul primitives), plus a per-Provider profile of thresholds and modes.

## Interface

`DecisionModelClient.AskAsync(object state, IReadOnlyList<DecisionModelQuestion> questions, CancellationToken)` → `DecisionModelResponse` (`DecisionModelClient.cs:47`).

- **Request**: `POST {BaseUrl}/{Path}` with body `{model, state (snake_case JSON), questions}`.
- **Question kinds**: `Choice(key, options)`, `Score(key, …)` (used only by evals), `Noul(key, statement)`.
- **Answer**: `{Type, Choice, Noul, Score, Probabilities, Legend, Confidence}`.
- **Auth**, in order of precedence: `TokenProvider` (bearer, e.g. Entra) → `ApiKeyHeader` with `ApiKey` → `Authorization: Bearer {ApiKey}`.
- **Errors**: a non-2xx response or an empty body → `DecisionModelException(StatusCode, Detail)`. Detail is parsed from `detail` (OpenJev/laya) or `error` (Azure).
- **Registration**: `AddDecisionModelClient(...)`, a typed `HttpClient` with `AddStandardResilienceHandler` (retries and timeouts).
- **Telemetry**: OTel GenAI spans. Prompt and answer content are captured only when `CaptureContent` is on (Development).

`DecisionModelOptions`: `Model` ("jev-latest"), `ApiKey`, `Path` ("v1/systemone"), `ApiKeyHeader`, `TokenProvider`, `ProviderName`, `CaptureContent`. `NormalizeBaseUrl` strips `Path` if the base URL already ends with it.

## Provider profiles (`DecisionProfile.FromConfiguration`)

Selected by `DecisionModel:Provider`. An unknown value **throws at startup**. ([ADR-0002](../adr/0002-provider-profiles-by-config.md))

| Provider | Model | Intent | OnMenu | Review | Confirm | Gate mode | Split by model | Notes |
|---|---|---|---|---|---|---|---|---|
| `typesafe` (default; `jev` or empty) | jev-latest | 0.5 | 0.5 | 0.6 | 0.85 | Choice | yes | |
| `openjev` | jev-latest | 0.5 | 0.5 | 0.6 | 0.85 | Choice | yes | self-hosted |
| `microsoft` | Microsoft-Decision-1 | 0.7 | 0.5 | 0.6 | 0.85 | Choice | yes | path `providers/microsoft/v1/systemone`; `api-key` header; `DefaultAzureCredential` when there is no key |
| `foundry-openai` | gpt-6-luna (deployment name) | 0.45 (per-intent floors, below) | 0.45 | 0.6 | 0.85 | Choice | yes | **supported** (calibrated 2026-11-17, two live eval runs passed); cut-offs from the 2026-11-17 re-measure ([why](../wayfinder/foundry-openai/tickets/08-rethink-thresholds.md)). Wire `OpenAIDecisions`, path `openai/v1/decisions`, `api-key` header, Entra scope `https://ai.azure.com/.default` when there is no key. Any Foundry URL is cut to scheme + host. [ADR-0008](../adr/0008-one-client-two-wire-formats.md), [research](../research/openai_decisionmodel_research.md) |
| `laya` | english | 0.1 | 0 | 0.6 | 0.85 (unused) | Noul | **no** | Station comes from the menu, with Flag None |
| `custom` | config | typesafe values | | | | | | |

`DecisionProfile.IntentFloors` (optional) gives a per-intent confidence cut-off that overrides `Intent`. `foundry-openai` sets `place_order` 0.6, `ask_menu` 0.3, `order_history` 0.3.

Overrides: `DecisionModel:Model`, `:SplitWithModel`, `:GateMode`, `:Thresholds:{IntentConfidence, OnMenu, StationReview, StationConfirm}`.

Base URL resolution (`CounterService/Program.cs:35`): `DecisionModel:BaseUrl` → `services:decision-model:http:0` → `http://decision-model`.

## Wire formats ([ADR-0008](../adr/0008-one-client-two-wire-formats.md))

`DecisionModelOptions.Wire`, set from `DecisionProfile.Wire`:

- **SystemOne** (default): the body above.
- **OpenAIDecisions** (`OpenAIDecisionsWire.cs`). Request translation:
  - `state` → `input`; a string is sent as-is, anything else as its JSON text
  - question map → array with `name = id`
  - `noul` → `predicate`, with the true/false descriptions appended to `instructions`
  - choice `criteria` → `choices[{value, description}]`
  - score levels → `levels[{label}]`

  Answers are matched back by `name`:
  - `predicate.probability` → `Noul`
  - `probabilities[]` → a dictionary, with score levels keyed by index
  - `refusal` → `Type = "refusal"`, every field null

**Refusal handling** (GLOSSARY: Refusal):
- **Gate**: confidence 0, which leads to **Unclear** and counts toward the Ask Limit. Never Accepted.
- **Split**: **Kitchen + Review**.

The Entra scope comes from `DecisionProfile.EntraScope`: `cognitiveservices.azure.com` by default, `ai.azure.com` for `foundry-openai`.

## Rules

- **Probe with the app's exact request bytes.** gpt-6-luna's confidence depends on how `input` is formatted (compact vs spaced JSON moved one intent from 0.75 to 0.35). Measure Provider confidences through the client, or copy its serialisation, never a hand-built request.

- The client never decides anything; the policies (`IntentPolicy`, `StationPolicy`) do.
- Adding a Provider means adding one profile entry. Workflow code does not change.

## Acceptance criteria

`DecisionModelClientTests` and `DecisionProfileTests` pass.
