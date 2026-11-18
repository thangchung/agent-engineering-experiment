# One Decision Model client speaks two wire formats

The `foundry-openai` Provider (Azure OpenAI Decisions API, `gpt-6-luna`, `/openai/v1/decisions`) uses a different request and response schema from the Jev-compatible `systemone` API every other Provider speaks: `input` instead of `state`, a named question array, `predicate` instead of `noul`, answers as an array, and a new Refusal answer. `DecisionModelClient` still builds the systemone body as before. A `DecisionModelOptions.Wire` switch then translates it on the way out, and translates the answers back on the way in (`OpenAIDecisionsWire.cs`). Callers, policies and executors don't change, which keeps ADR-0002's promise that a new Provider is a profile entry.

## Considered options

- **The `OpenAI` SDK's `DecisionsClient`**: rejected for now. It is experimental (`OPENAI001`) and needs `OpenAI` ≥ 2.15.0, while the repo pulls in 2.13.0 through Microsoft.Extensions.AI.OpenAI. It would also need a second client with its own auth, resilience and telemetry.
- **An external proxy that translates**: running infrastructure costs too much for a demo.

## Consequences

- A Refusal reaches callers as `DecisionModelAnswer.Type == "refusal"` with every field null. The Gate treats it as Unclear and the Split as Kitchen with Flag Review.
- Yes/no true/false descriptions are appended to `instructions`, because `predicate` has no field for them.
- If the SDK's `DecisionsClient` becomes stable and the repo is on `OpenAI` ≥ 2.15.0, replacing the translator with it is a contained change inside `DecisionModel.Client`.
