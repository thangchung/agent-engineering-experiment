# Spec: Order workflow

Slice: `src/CounterService/Features/Orders/Workflow/`. Terms: [GLOSSARY.md](../../GLOSSARY.md).

## Purpose

Turns one Customer Turn into one of: a Completed Order, a Rejected Order, a Clarification, the menu, or the Order History. The Decision Model routes; LLM agents write text.

## Interface

`OrderWorkflow.Build(..., customerId, store, OrderState state, bool turnBoundary, DecisionProfile? profile)` (`OrderWorkflow.cs:22`).

- **Input**: the Customer's message (`string`).
- **Outputs** (yielded): `OrderResult` (Completed/Rejected), `ClarifyRequest(Question, Menu)`, `MenuResponse`, `HistoryResponse`.
- **Events**: `GateDecided(decisionType, intentChoice, intentConfidence, onMenuNoul, modelName)`, `GateFailed(detail)`, `SplitDone(lines)`.
- **State**: `OrderState(History, Asks)` in the workflow scope `"order"`. `History` is the Conversation and `Asks` is the number of Clarifications so far. It lives for one run only.
- **`turnBoundary`**: `true` (AG-UI) ends the run at a Clarification (`ask-output` yields the `ClarifyRequest`). `false` (legacy SSE) waits on `RequestPort "ask-customer"`, which feeds the answer back to the Gate in the same run.
- **Invariant**: build a **new workflow per run**. Instances are not shared between concurrent runs ([ADR-0006](../adr/0006-workflow-instance-per-run.md)).

## Graph

```mermaid
flowchart LR
    gate -->|Accepted| extract
    gate -->|Unclear| clarify
    gate -->|MenuRequested| show-menu
    gate -->|HistoryRequested| show-history
    gate -->|Rejected| reply
    extract -->|OrderDraft| split
    extract -->|Rejected AskCap| reply
    extract -->|Unclear| clarify
    split --> barista
    split --> kitchen
    barista --> deliver
    kitchen --> deliver
    clarify -->|turnBoundary| ask-output
    clarify -->|"!turnBoundary"| ask-customer --> gate
```

## Behaviour by executor

### Gate (`GateExecutor.cs`, `IntentPolicy.cs`, `GateQuestions.cs`)
- Appends the message to the Conversation.
- **Choice mode**: asks the Decision Model an `intent` choice (`place_order | ask_menu | order_history | off_topic | other`) and an `on_menu` noul.
- **Noul mode** (laya): asks 4 nouls (orders, menu, past, offtopic) plus `on_menu`, about the latest message only. `IntentPolicy.FromNouls` maps them to an intent.
- `IntentPolicy.Decide(intent, confidence, onMenu, asks, profile)`:
  - confidence < `IntentConfidence` → `UnclearOrGiveUp`
  - `place_order` and onMenu ≥ `OnMenu` → **Accepted**; `place_order` otherwise → `UnclearOrGiveUp`
  - `ask_menu` → MenuRequested; `order_history` → HistoryRequested
  - anything else → **Rejected(OffTopic)**
- `UnclearOrGiveUp(question, asks)`: asks ≥ `MaxAsks` (2) → **Rejected(AskCap)**, otherwise **Unclear**.
- **Decision Model down** (`DecisionModelException`): emits `GateFailed` and returns **Rejected(DecisionModelDown)**. Fails closed ([ADR-0003](../adr/0003-gate-fails-closed-split-fails-open.md)).
- Other exceptions are not caught.

### Extract (`ExtractExecutor.cs`)
- The CounterAgent returns JSON lines. If they don't parse, it asks the agent once more.
- Rules: drop unknown items and qty ≤ 0, merge duplicates, **clamp qty to 1..20** (sets `Clamped`), and **price always from the menu**, never from the LLM.
- No usable lines → `UnclearOrGiveUp`, which counts against the Ask Limit. This edge closes the gate-accepts / extract-fails loop found by `formal/ask-loop` (`sse-uncounted`).
- An LLM exception propagates (see Known gaps).

### Split (`SplitExecutor.cs`, `StationPolicy.cs`)
- One Decision Model call with a `station_i` choice per line.
- `StationPolicy.Assign`: an exact `"barista"` → Barista; anything else → Kitchen.
- Flag: confidence < `StationReview` (0.6) → **Review**; ≤ `StationConfirm` (0.85) → **Confirm**; otherwise **None**.
- **Decision Model down**: every line goes to Kitchen with Flag Review, and the order continues. Fails open.
- `SplitWithModel = false` (laya): uses the menu's Station with Flag None and no Decision Model call.
- Emits `SplitDone` and stores the lines in state key `splitLines`.

### Stations (`StationExecutor.cs`)
- If the station has no lines, it returns an empty Ticket without calling the LLM.
- Otherwise the agent returns `{"items":[{name, qty, steps[1-3], minutes}]}`, which must cover the station's lines **exactly** (same names, same quantities).
- Any failure or mismatch → **Fallback Ticket** (`IsFallback = true`, every line listed). Only cancellation propagates.
- **Invariant** `OutputCoversAllLines` (`formal/fulfilment`): every Order Line appears in exactly one Ticket.

### Deliver (`DeliverExecutor.cs`)
- A fan-in barrier waits for both Tickets.
- Total = Σ Price × Qty (`decimal`).
- The CounterAgent writes the reply and is told when a quantity was clamped.
- Yields `OrderResult(Completed)`. No try/catch.

### Clarify (`ClarifyExecutor.cs`)
- The CounterAgent writes **one** question: a single "?", no prices.
- Yields `ClarifyRequest(Question, Menu)`. No try/catch.

### Reply / ShowMenu / ShowHistory
- `ReplyExecutor`: Rejected → `OrderResult(Rejected)`.
- ShowMenu and ShowHistory make no LLM call. ShowHistory reads `OrderStore.ListByCustomer`.

## Configuration

Thresholds come from `DecisionProfile` ([decision-model-client.md](decision-model-client.md)). `IntentPolicy` and `StationPolicy` constants are used only when the profile is null; they duplicate the Typesafe profile values.

## Legacy SSE (deprecated)

`POST /orders` and `POST /orders/{runId}/answer` (`PlaceOrderCommand.cs`, `RunRegistry`) run the workflow with `turnBoundary:false`.

- **Deprecated**: kept for `EndpointTests` and the `answer-channel` formal model. Add no new features.
- Orders placed this way have no Customer id and no trace.
- **Known defect (low priority)**: `RunRegistry` reads the answer and clears `Pending` in two steps. `formal/answer-channel/code.cfg` shows the race that breaks `AnswerMatchesQuestion`. Fix: make consume-and-clear atomic (`atomic-consume.cfg` passes), then add a replay test like `FormalReplayTests`.

## Known gaps

- **G1** An LLM exception in Extract, Clarify or Deliver becomes a workflow error: an SSE `error` event, or `InvalidOperationException` on AG-UI. The behaviour to adopt is undecided (PRD OQ1).
- **G2** `RejectReason.Blocked` and `RejectReason.Cancelled` are never produced. Delete them.
- **G3** Code comments cite `research.md` / `jev_routing_research.md`, which are archived. Repoint the comments or remove the citations.

## Acceptance criteria

- `WorkflowTests`, `GateExecutorTests`, `ExtractExecutorTests`, `SplitExecutorTests`, `StationExecutorTests`, `DeliverReplyTests` and `PolicyTests` pass.
- `formal/ask-loop` (sse, agui) and `formal/fulfilment` (code) match `expected.txt`.
- Evals R-G3, R-S2 and R-S3 hold.
