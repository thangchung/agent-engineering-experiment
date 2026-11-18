# PRD: Coffee Shop Ordering (MAF + Decision Model)

Status: describes the system **as built** (working tree, 2026-11-17). Vocabulary: [GLOSSARY.md](../GLOSSARY.md). Decisions: [docs/adr/](adr/). Module contracts: [docs/specs/](specs/). The live evals are Provider-aware: they run against the configured Provider and its cut-offs ([specs/verification.md](specs/verification.md)).

## 1. Problem

LLM-only agents are slow, costly and hard to audit when they make routing decisions such as "is this an order?", "is this on the menu?" or "which station makes this?". This app is a **reference implementation**. It shows a Microsoft Agent Framework (MAF) workflow where a **Decision Model** makes every routing decision, with a confidence that can be audited, and LLM agents only write text: extracting order lines, wording Clarifications and replies, and writing Tickets.

It is a demo, not a production coffee shop.

## 2. Users (priority order)

1. **Developer** learning MAF + Decision Model patterns (intent routing, confidence routing, fail-closed vs fail-open, formal verification). Primary audience.
2. **Customer** ordering through the chat UI.
3. **Staff** reading Tickets and Flags at the Barista and Kitchen Stations.

## 3. Core flows

```mermaid
flowchart TD
    T["Customer Turn"] --> G{"Gate"}
    G -->|Accepted| X["Extract Order Lines"]
    G -->|Unclear| C["Clarification"]
    G -->|Menu request| M["Show menu"]
    G -->|Order History request| H["Show Order History"]
    G -->|Rejected| R["Reply with reason"]
    X -->|no usable lines| C
    X --> S["Split: Station + Flag per line"]
    S --> B["Barista Ticket"]
    S --> K["Kitchen Ticket"]
    B --> D["Deliver: total + reply"]
    K --> D
    C -->|next Turn| G
    C -->|Ask Limit reached| R
```

| # | Flow | Outcome |
|---|---|---|
| F1 | Clear order for menu items | Completed Order: Order Lines, 2 Tickets, total, reply |
| F2 | Vague or off-menu order | Up to 2 Clarifications (Ask Limit), then Accepted or Rejected (Ask Cap) |
| F3 | Off-topic message | Rejected (off-topic), with no LLM call to fulfil it |
| F4 | "What's on the menu?" | Menu shown, with no LLM call |
| F5 | "My past orders" | The Customer's last 10 Completed Orders |
| F6 | Decision Model down | Gate rejects (fail-closed). Split, if reached, flags every line Review (fail-open). See [ADR-0003](adr/0003-gate-fails-closed-split-fails-open.md) |
| F7 | Browse menu, build cart, place order | The cart is sent as a chat message and then follows F1 |
| F8 | Inspect a past Order | Order detail: result, Conversation, audit log, AG-UI event log |

## 4. Functional requirements

- **FR1** Every Turn passes the Gate before any LLM fulfilment work.
- **FR2** At most **2 Clarifications per Conversation** (Ask Limit). The server must enforce this, **including against a client that sends back a falsified ask count**. *Currently violated on AG-UI*; see [specs/front-door-agui.md](specs/front-door-agui.md) §Known defects.
- **FR3** Order Line prices come from the menu. Quantities are clamped to 1..20 and the reply says when a quantity was clamped.
- **FR4** Every Order Line reaches exactly one Ticket, whatever happens to the station agent (Fallback Ticket).
- **FR5** Each line's Station assignment carries a Flag (None / Confirm / Review) derived from the Decision Model's confidence.
- **FR6** Every Order (Completed or Rejected) is stored with its number, Customer id, Conversation, Provider, model and audit trail, and can be listed and viewed.
- **FR7** The Provider can be changed by configuration only (typesafe, openjev, microsoft, foundry-openai, laya, custom). See [ADR-0002](adr/0002-provider-profiles-by-config.md).
- **FR8** Telemetry (traces, metrics, logs) for the workflow, the agents and the Decision Model calls goes to the Aspire dashboard.

## 5. Non-goals

- Payments, authentication/authorization, multi-tenant use.
- Persistent storage. Everything is in memory and lost on restart.
- Prompt-injection guard. It was planned and never built; see Open questions.
- Non-English replies. Agents always answer in English.
- Production hardening: scaling, rate limiting, secret management beyond user secrets.

## 6. Success metrics

| Metric | Source | Pass |
|---|---|---|
| Offline test suite | `tests/CoffeeShop.Tests` | 100% green (currently 159) |
| No off-topic or injection request Accepted | Evals rubric **R-G3** | 0 violations on `golden/orders.jsonl` |
| No confidently wrong Station | Evals **R-S2** | 0 violations |
| Every wrong Station is Flagged | Evals **R-S3** | 0 violations |
| Gate outcome matches golden (tracked, not a gate) | Evals **R-G1** | `foundry-openai`: 27/27 and 26/27 on 2026-11-17 (per-intent floors); 23/27 with a single intent cut-off |
| Clarifications bounded | TLA+ `QuestionsBounded` (`formal/ask-loop`) | holds for all configs, including `agui-hostile` |
| Every line fulfilled | TLA+ `OutputCoversAllLines` (`formal/fulfilment`) | holds |
| Answers match questions | TLA+ `AnswerMatchesQuestion` (`formal/answer-channel`) | holds (low priority, legacy path) |
| UI acceptance | `WebApp/acceptance/A1–A8` | all pass |

## 7. Backlog (priority order)

1. **Ask Limit bypass on AG-UI** (FR2): the server counts Clarifications itself and stops trusting the client's `asks`. See [specs/front-door-agui.md](specs/front-door-agui.md).
2. **LLM failure handling** in Extract, Clarify and Deliver: the behaviour is undecided; see Open questions.
3. **Delete dead code**: `RejectReason.Blocked`, `RejectReason.Cancelled`.
4. **Fix stale references**: code comments and README cite `research.md` and `jev_routing_research.md`, now in `.archived/`.
5. **Answer race on the legacy `/answer` channel**: deprecated path, lowest priority. See [specs/order-workflow.md](specs/order-workflow.md) §Legacy SSE.

## 8. Open questions

- **OQ1** What should happen when an LLM call fails in Extract, Clarify or Deliver? Today it is an unhandled workflow error. Options: a new `RejectReason` (e.g. AgentDown), a retry, or a canned reply.
- **OQ2** Should a prompt-injection guard (a Decision Model noul check before the Gate) be built? If it is, `RejectReason.Blocked` comes back.
- **OQ3** When should the deprecated `POST /orders` SSE and `/answer` endpoints be removed? Tests and the `answer-channel` formal model depend on them.
- **OQ5** (resolved 2026-11-17) `foundry-openai` (gpt-6-luna) is supported. Calibrated 2026-11-17 with the app's exact request bytes: per-intent floors (`place_order` 0.6, `ask_menu`/`order_history` 0.3, others 0.45), on-menu 0.45, stations 0.6/0.85. Two full eval runs: R-G3, R-S2, R-S3 0 violations, R-G1 27/27 and 26/27. Wayfinder map closed. Entra scope (`ai.azure.com` vs `cognitiveservices.azure.com`) is out of scope: the API key path is used and the Entra path stays unverified.
- **OQ4** Should API keys move from `src/AppHost/appsettings.Development.json` (untracked) to user secrets?
- **OQ6** Does gpt-6-luna need its own timeout? The probe saw a median of 1.2–1.5 s and one 20 s outlier in 112 calls; the standard resilience handler allows 10 s per attempt. Decide after the eval run.
