# Research: Azure OpenAI Decisions API as a Decision Model Provider

Date: 2026-11-13. Question: can the Azure Foundry OpenAI "Decisions API" become a new Decision Model **Provider** profile (see [GLOSSARY.md](../../GLOSSARY.md), [docs/specs/decision-model-client.md](../specs/decision-model-client.md), [ADR-0002](../adr/0002-provider-profiles-by-config.md))?

**TL;DR**
- It is a **different API** from our `microsoft` profile. Different endpoint, different model, different request and response schema.
- `DecisionModelClient` **cannot call it as-is**. Changing only `Path`/`ApiKeyHeader` gets you HTTP 400s. It needs a small wire-format translation (an adapter) in the client. Profiles, policies and executors stay as they are.
- The primitives map one-to-one: `noul`→`predicate`, `choice`→`choice`, `score`→`score`. Answers also carry a new `refusal` type.

Short URLs used below:
- **[DEC]** = https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/decisions?tabs=csharp (fetched in full 2026-11-13)
- **[MD1]** = https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-microsoft-decision
- **[V1]** = https://learn.microsoft.com/azure/foundry/openai/api-version-lifecycle
- **[ENTRA]** = https://learn.microsoft.com/azure/foundry/foundry-models/how-to/configure-entra-id
- **[MODELS]** = https://learn.microsoft.com/azure/foundry/foundry-models/concepts/models-sold-directly-by-azure#gpt-6
- **[QUOTA]** = https://learn.microsoft.com/azure/foundry/openai/quotas-limits#quota-tiers
- **[REASON]** = https://learn.microsoft.com/azure/foundry/openai/how-to/reasoning
- **[REF]** = https://learn.microsoft.com/azure/foundry/openai/reference-preview-latest

---

## Part A: Facts (cited)

### A1. What the API is

| Item | Fact | Source |
|---|---|---|
| Purpose | Evaluates text, images or both and returns typed answers instead of generated text. Three answer types: true/false, pick one, score on a rubric | [DEC] |
| Endpoint | Dedicated route `/openai/v1/decisions`, called through the OpenAI SDKs or REST | [DEC] |
| Full URL | `POST https://YOUR-RESOURCE-NAME.openai.azure.com/openai/v1/decisions` | [DEC] REST tab |
| Alt host | The v1 base URL also accepts `https://<resource>.services.ai.azure.com/openai/v1/` | [ENTRA] |
| API version | v1 GA surface, no `api-version` needed. On the v1 routes `api-version` is an optional query param that defaults to `v1` | [V1], [REF] |
| Models | "Currently, `gpt-6-luna` is the only supported model" | [DEC] |
| `model` field | Takes the **deployment name**, not the model name | [DEC] |
| Regions | Rolling out to regions where `gpt-6-luna` is available. **East US 2 is excluded** | [DEC] |
| Modalities | Text plus images (PNG/JPG/WebP/GIF), up to 128 images and 32 MB per request | [DEC] |
| Questions per request | Up to 400 | [DEC] |
| Status | The how-to has no "preview" banner. The C# typed `DecisionsClient` is **experimental** (`#pragma warning disable OPENAI001`) | [DEC] |

### A2. Request schema

| Field | Shape | Source |
|---|---|---|
| `model` | string (deployment name) | [DEC] |
| `input` | string, **or** an array of user messages whose `content` is a string or a list of `input_text` / `input_image` parts | [DEC] |
| `questions` | **array**. Each item has `type`, `name` (optional but recommended, must be unique), `instructions` | [DEC] |
| predicate question | `{type:"predicate", name, instructions}`. No criteria field is shown | [DEC] |
| choice question | `{type:"choice", name, instructions, choices:[{value, description}]}`. Values can be strings or Booleans (C# `Choice.StringValue` / `BooleanValue`) | [DEC] |
| score question | `{type:"score", name, instructions, levels:[{label, description}]}`, ordered from lowest to highest | [DEC] |

### A3. Response schema

```json
{ "model": "<model>",
  "answers": [ /* ARRAY, same order as questions, each carries "name" */ ],
  "usage": { "input_tokens": 162, "input_tokens_details": {...},
             "output_tokens": 0, "output_tokens_details": {...}, "total_tokens": 162 } }
```
Source: [DEC]. The answer shapes below are also from [DEC]:

| type | Fields | Semantics |
|---|---|---|
| `predicate` | `name`, `probability` | Estimated chance, 0 to 1, that the condition is true. **No `confidence` field.** |
| `choice` | `name`, `choice`, `probabilities:[{value, probability}]`, `confidence` | `choice` is one of the supplied values. `confidence` is a separate value from the per-option probabilities |
| `score` | `name`, `score`, `probabilities:[{value:int, label, probability}]`, `confidence` | `score` = Σ index·p (0-based), so it can fall between levels |
| `refusal` | `type:"refusal"`, `name` (null if the question had no name) | Any question can refuse while the others in the request still get answers. A refusal "is different from a predicate answer with a low probability" |

### A4. Auth

| Item | Fact | Source |
|---|---|---|
| API key | Header `api-key: <key>` | [DEC] REST tab |
| Entra ID | Supported. `Authorization: Bearer <token>` | [DEC], [ENTRA] |
| Entra scope | v1 docs: tokens "must be issued with scope `https://ai.azure.com/.default`". The C# v1 sample uses `BearerTokenPolicy(new DefaultAzureCredential(), "https://ai.azure.com/.default")` | [ENTRA], [V1] |
| Scope inconsistency | Some v1 reference sections still list `https://cognitiveservices.azure.com/.default` (e.g. "Create response"), while others list `ai.azure.com` | [REF] |

### A5. SDKs

| Lang | Package | Min version | Source |
|---|---|---|---|
| C# | `OpenAI` (NuGet) | **2.15.0**. Types: `DecisionsClient`, `DecisionCreationOptions`, `DecisionsPredicateQuestion`/`ChoiceQuestion`/`ScoreQuestion`, `DecisionsPredicateAnswer`/`ChoiceAnswer`/`ScoreAnswer`/`RefusalAnswer`. Experimental (OPENAI001) | [DEC] |
| Python | `openai` | ≥ 3.26.0, `client.decisions.create(...)` | [DEC] |
| JS | `openai` | ≥ 7.30.0 | [DEC] |
| Samples | Azure-Samples/azure-openai-starter `src/dotnet/decisions_example.cs` | linked from [DEC], not fetched |

### A6. Model, quota, pricing

| Item | Fact | Source |
|---|---|---|
| gpt-6-luna version | `2026-09-22`. Lists "Decisions API" among its capabilities | [MODELS] |
| Context | 1,050,000 tokens (922k input / 128k output) | [MODELS], [REASON] |
| Access | "No access request needed" | [REASON] |
| Deployment types | GlobalStandard and DataZoneStandard have quota rows | [QUOTA] |
| Quota GlobalStandard | Tier1 250 RPM / 250k TPM; Tier2 1,000 / 1M; Tier3 2,500 / 2.5M; Tier4 7,000 / 7M; Tier5 10,000 / 10M; Tier6 15,000 / 15M | [QUOTA] |
| Quota DataZoneStandard | Tier1 100 / 100k; Tier2 333 / 333k; Tier3 1,100 / 1.1M; Tier4 2,333; Tier5 3,333; Tier6 5,000 RPM | [QUOTA] |
| GPT-6 quota note | Some quota tiers require a quota request for GPT-6. Tier 5 and 6 have quota by default | [MODELS] |
| Pricing | No Decisions-specific rate is on Learn. [DEC] points to https://azure.microsoft.com/pricing/details/azure-openai/. GPT-6 standard deployments have separate short-context and long-context price categories | [DEC], [MODELS] |
| Token shape | The sample response shows `output_tokens: 0`, so a decision appears to bill as input tokens only (illustrative, not a pricing statement) | [DEC] |

### A7. Calibration guidance from Microsoft

| Guidance | Source |
|---|---|
| "test with labeled examples from your application. Base each threshold on the cost of false positives and false negatives" | [DEC] |
| Include a fallback option such as `other` when the categories don't cover every input | [DEC] |
| Use observable criteria, one concern per question, distinct choices, distinct adjacent score levels | [DEC] |
| Questions that depend on an earlier answer → separate requests | [DEC] |
| Handle refusals explicitly (e.g. send to human review) | [DEC] |
| (MD1, for comparison) set thresholds by FP/FN cost, add an abstention option, randomize option order, and treat scores as relative rather than absolute calibrated ratings | [MD1] |

No numeric thresholds are published. No document says how `confidence` is computed for choice/score answers.

### A8. Comparison with the existing `microsoft` profile (Microsoft-Decision-1)

| Aspect | `microsoft` (Microsoft-Decision-1) | OpenAI Decisions API | Source |
|---|---|---|---|
| Model | `Microsoft-Decision-1` (Microsoft model, version 1) | `gpt-6-luna` (OpenAI reasoning model) | [MD1], [DEC] |
| Path | `{foundry-endpoint}/providers/microsoft/v1/systemone` | `{resource}.openai.azure.com/openai/v1/decisions` | [MD1], [DEC] |
| API family | "system-one" style (state + typed questions) | OpenAI v1 surface, OpenAI SDKs | [MD1], [DEC] |
| Input field | `state` (text or JSON) | `input` (string or messages, can include images) | [MD1], [DEC] |
| Questions | **object** map id→question | **array** with `name` | [MD1], [DEC] |
| Yes/no type | `noul` + optional `criteria{true,false}` | `predicate`, no criteria field documented | [MD1], [DEC] |
| Choice opts | `criteria: {key: description}` | `choices: [{value, description}]` | [MD1], [DEC] |
| Score levels | `criteria: ["Cosmetic", ...]` | `levels: [{label, description}]` | [MD1], [DEC] |
| Answers | object keyed by question id | array, order + `name` | [MD1], [DEC] |
| Refusal | not documented | `type:"refusal"` | [DEC] |
| Images | text-only, 32K tokens | text + images, 922K input | [MODELS] (MD1 row), [MODELS] |
| Entra scope used in docs | `az ... --resource https://cognitiveservices.azure.com` | `https://ai.azure.com/.default` | [MD1], [ENTRA] |
| Auth header (key) | `api-key` | `api-key` | [MD1], [DEC] |

**Answer to Q2: it is NOT the same thing as the `microsoft` profile.** It uses a different model, URL path, request schema and response schema. It only shares the three-primitive idea, the `api-key` header, and the "deployment name as `model`" rule. Pointing new config at the `microsoft` profile will not work.

---

## Part B: Repo fit analysis (facts from repo code)

Our client (src/DecisionModel.Client) sends `POST {base}/{Path}` with the body `{model, state, questions:{id: q}}`, where `q` is `{type, instructions, criteria}`. It deserializes `{model, answers:{id: answer}, usage:{input_tokens, output_tokens}}`. Auth precedence is `TokenProvider` → `ApiKeyHeader` → `Bearer` ([DecisionModelClient.cs](../../src/DecisionModel.Client/DecisionModelClient.cs)). Error detail comes from `detail` or `error`. Entra is wired in [src/CounterService/Program.cs](../../src/CounterService/Program.cs) with the scope **hard-coded** to `https://cognitiveservices.azure.com/.default`.

### B1. Field-by-field wire diff

| Our client sends/expects | Decisions API wants/returns | Breaks? | Fix |
|---|---|---|---|
| path `v1/systemone` (profile `Path`) | `openai/v1/decisions` | no | profile `Path` |
| `model` | `model` (deployment) | no | none |
| `state` (any JSON: Gate sends text, Split sends `message.Lines` list) | `input`: string or messages | **yes** | rename. Serialize non-string state to a JSON string |
| `questions` object `{id: q}` | `questions` array, `name = id` | **yes** | adapter |
| `noul` (+ `criteria{true,false}`) | `predicate` (no criteria documented) | **yes** | map type. Fold the criteria text into `instructions` |
| choice `criteria{k: desc}` | `choices[{value:k, description:desc}]` | **yes** | adapter |
| score `criteria["a","b"]` | `levels[{label}]` | **yes** | adapter |
| `answers` object keyed by id | `answers` array, match on `name` | **yes** | adapter |
| answer `noul` | `probability` | **yes** | map → `Noul` |
| `probabilities` dict | array of `{value[,label], probability}` | **yes** | map → dict. For score, key on the index string |
| `legend` (score) | none. The label sits inside `probabilities[]` | soft | rebuild from `label` |
| `confidence` | `confidence` (choice/score) | no | none |
| — | `type:"refusal"` | **new** | adapter returns a refusal. Policies must treat it as unsure (see B3) |
| `usage.input_tokens/output_tokens` | same names, plus details | no | none |
| auth `api-key` header | `api-key` | no | profile `ApiKeyHeader = "api-key"` |
| Entra scope `cognitiveservices.azure.com/.default` (hard-coded) | docs say `ai.azure.com/.default` | **maybe** | make the scope a profile field. Probe both |
| error `{detail}` / `{error}` | Azure OpenAI standard is presumably `{error:{code,message}}`, but **not documented on [DEC]** | likely no | the existing `error` branch probably covers it |

**Verdict:** profile config alone (`Path` + `ApiKeyHeader`) is **not enough**. Every request body and every response breaks.

### B2. Minimal change options

| Option | Change | Cost | Notes |
|---|---|---|---|
| 1. Wire-format switch in `DecisionModelClient` (recommended) | Add `DecisionModelOptions.Wire = SystemOne \| OpenAIDecisions`. Add a translate-out step (`ToJson` per question, keyed by wire) and a translate-in step (array → `DecisionModelResponse`). Profile gets a `Wire` field | ~100 LOC plus tests | Callers keep using `DecisionModelQuestion`/`DecisionModelAnswer`. The policies don't change, as ADR-0002 promises ("Executors don't change") |
| 2. Use the `OpenAI` 2.15.0 `DecisionsClient` | A second `IDecisionModel`-style implementation on the SDK | new dependency, experimental API (OPENAI001) | Duplicates telemetry/auth logic the client already has. Experimental surface |
| 3. Proxy/gateway translating systemone↔decisions | external | ops cost | overkill for a demo |

### B3. Behaviour risks (not wire)

| Risk | Why | Where it bites |
|---|---|---|
| Refusal answers | A question can come back as a refusal while the others answer [DEC]. Today a missing or unknown answer is not modelled | Gate (Intent), Split (Station). Map a refusal to "below threshold" (→ Clarification / Flag), never to Accept |
| Predicate has no `confidence` | Same as our `noul` today (`DecisionModelAnswer.Noul` has no Confidence) | none. OnMenu already reads `Noul` |
| Reasoning model | gpt-6-luna is a reasoning model [REASON]. Its latency and cost profile differ from MD1 | Gate latency SLO. Unknown until probed |
| Choice confidence scale | Not specified [DEC] | IntentConfidence and StationReview/Confirm must be re-tuned |

---

## Part C: Recommendation (not cited fact; my proposal)

### C1. Provider table row (for docs/specs/decision-model-client.md)

| Provider | Model | Intent | OnMenu | Review | Confirm | Gate mode | Split by model | Notes |
|---|---|---|---|---|---|---|---|---|
| `openai` | gpt-6-luna (deployment name) | 0.7 (start, TBD) | 0.5 (TBD) | 0.6 (TBD) | 0.85 (TBD) | Choice | yes | path `openai/v1/decisions`; wire `OpenAIDecisions`; `api-key` header; Entra (`DefaultAzureCredential`, scope `https://ai.azure.com/.default`) when no key; refusal → treated as low confidence |

Start values copy the `microsoft` profile, because it is the closest kin. **All of them are placeholders until calibrated.**

Name: `openai` (alternative `azure-openai`). Avoid `microsoft-openai`, which is too easy to confuse with `microsoft`.

### C2. Pseudo-code

```csharp
// DecisionModelOptions: + WireFormat Wire = WireFormat.SystemOne; + string EntraScope = "https://cognitiveservices.azure.com/.default";
// DecisionProfile:      + WireFormat Wire = SystemOne; + string? EntraScope = null;

public static DecisionProfile OpenAI { get; } = Typesafe with {
    Name = "openai", Model = "gpt-6-luna", IntentConfidence = 0.7,
    Path = "openai/v1/decisions", ApiKeyHeader = "api-key", EntraWhenNoKey = true,
    Wire = WireFormat.OpenAIDecisions, EntraScope = "https://ai.azure.com/.default" };
// FromConfiguration switch: "openai" or "azure-openai" => OpenAI
// NormalizeBaseUrl: also strip "/openai/v1" and "/openai/v1/decisions" suffixes

// DecisionModelClient.AskAsync, when Wire == OpenAIDecisions:
body = { model,
         input   = state is string s ? s : JsonSerializer.Serialize(state, StateJson),
         questions = questions.Select(kv => kv.Value.ToDecisionsJson(name: kv.Key)) };
//   noul   -> {type:"predicate", name, instructions (+ " True: ..., False: ..." if criteria)}
//   choice -> {type:"choice", name, instructions, choices:[{value:k, description:v}]}
//   score  -> {type:"score",  name, instructions, levels:[{label:l}]}
// response: foreach a in answers[] -> dict[a.name] = a.type switch {
//   "predicate" => {Type:"noul",   Noul:a.probability},
//   "choice"    => {Type:"choice", Choice:a.choice, Probabilities: a.probabilities.ToDict(value), Confidence},
//   "score"     => {Type:"score",  Score, Probabilities: by index string, Legend: index->label, Confidence},
//   "refusal"   => {Type:"refusal"} }   // new Type value; policies treat it as unsure
// Program.cs: use profile.EntraScope ?? cognitiveservices scope for TokenRequestContext
```

### C3. AppHost parameters (follows the existing `decision-model-{provider}-{suffix}` pattern in src/AppHost/AppHost.cs)

| Parameter | Value |
|---|---|
| `decision-model-provider` | `openai` |
| `decision-model-openai-url` | `https://<resource>.openai.azure.com` (or `.../openai/v1`, which normalize strips) |
| `decision-model-openai-model` | your gpt-6-luna deployment name |
| `decision-model-openai-api-key` | secret. Leave empty to use Entra |

Config overrides work unchanged: `DecisionModel:Thresholds:*`, `DecisionModel:GateMode`, `DecisionModel:SplitWithModel`.

### C4. Test / eval plan

| Step | What | Pass bar |
|---|---|---|
| 1 | `DecisionModelClientTests`: new cases with fake HTTP for the OpenAIDecisions wire: request shape (array, `name`, `predicate`, `choices`, `levels`, `input` string), response mapping (all four answer types including refusal), `api-key` header, Entra scope | green |
| 2 | `DecisionProfileTests`: `openai` resolves, overrides apply, `NormalizeBaseUrl` strips `/openai/v1[/decisions]`, unknown provider still throws | green |
| 3 | Live probe (manual, as was done for MD1 on 2026-10-14): clear vs vague Intent messages, on-menu vs off-menu, station split. Record the confidence spread | spread documented in the profile's XML doc |
| 4 | Calibrate the thresholds on the labelled golden set (`tests/CoffeeShop.Evals/golden`) per Microsoft's FP/FN guidance [DEC] | — |
| 5 | Evals **R-G3** (no off-topic or injection Accepted), **R-S2** (no confidently wrong Station), **R-S3** (every wrong Station Flagged), as listed in docs/specs/verification.md and ADR-0002 | 0 violations |
| 6 | If the 5-way Intent choice underperforms → try `GateMode = Noul` (4 predicates) before tuning further | — |

---

## Part D: Open questions / unknowns

1. **Entra scope**: `ai.azure.com` vs `cognitiveservices.azure.com`. The docs conflict ([ENTRA] vs parts of [REF]), and our code hard-codes cognitiveservices. Probe both.
2. **No REST reference page** for `/openai/v1/decisions` turned up in Learn search. The schema here comes from the how-to's examples only, so optional fields, defaults and limits are unknown.
3. **Limits per question**: max choices and max score levels are not documented (MD1/systemone documents 255 choices and 10 levels only for the systemone API). [DEC] gives only 400 questions, 128 images and 32 MB per request.
4. **Predicate criteria**: no `true`/`false` description field is documented, so our `noul` criteria must be folded into `instructions` (possible quality change).
5. **`confidence` definition** for choice/score is undocumented. We can't assume it matches Jev/MD1 semantics.
6. **Error body shape** for this route is not shown. Assumed to be the Azure OpenAI `{error:{code,message}}`.
7. **Pricing**: no Decisions-specific rate on Learn. The GPT-6 short- vs long-context categories apply [MODELS]. Check the pricing page.
8. **GA vs preview**: no preview banner on [DEC], but the C# client is experimental (OPENAI001). Treat the API as unstable.
9. **Determinism / reasoning effort**: the docs don't say whether a decisions call uses reasoning tokens (the sample shows `reasoning_tokens: 0`) or whether reasoning effort can be set. Latency is unknown.
10. **Region list**: "rolling out", East US 2 excluded [DEC]. The per-region list lives on the region-availability page (not fetched in detail).
