# Spec: AG-UI front door

Slice: `src/CounterService/Features/Orders/CoffeeShopAgent.cs`, mapped at `/agui` in `Program.cs`. Terms: [GLOSSARY.md](../../GLOSSARY.md).

## Purpose

The only entry point the WebApp uses. Each AG-UI run is one Turn. The Conversation is held by the client and echoed back on every Turn ([ADR-0005](../adr/0005-agui-front-door-client-held-conversation.md)).

## Interface

- **Transport**: AG-UI over HTTP POST `/agui`, SSE response (MAF `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore`). The workflow result is mapped with `MapResultAsStateSnapshot("order_progress")`.
- **Client → server state** (untrusted): `customerId`, `asks`, `history`. Everything else is ignored.
- **Server → client state** `OrderUiState`:
  - `CustomerId`, `Asks`, `History`
  - `Status`: Idle / Working / Asking / Completed / Rejected
  - `Gate` (`GateInfo`)
  - `Lines`, `Tickets`, `Total`, `OrderNumber`, `Message`
- **Tool-call events** used as UI signals:
  - `order_progress`, shown as a STATE_SNAPSHOT
  - `show_menu`
  - `show_history`: the Customer's last 10 Completed Orders

## Input validation (trust boundary)

| Field | Rule |
|---|---|
| message text | 1–500 characters, otherwise a polite text reply and no workflow run |
| `customerId` | must match `^[A-Za-z0-9_-]{1,40}$`, otherwise null |
| `asks` | clamped to `0..MaxAsks` (2) |
| `history` | at most `MaxAsks + 1` (3) entries |

## Behaviour

1. Build a **new** workflow per run with `turnBoundary: true` and `OrderState(history, asks)`.
2. Stream progress (Gate decision, Split) as STATE_SNAPSHOT updates.
3. `Finish`:
   - **`ClarifyRequest`** with asks < MaxAsks → status Asking, `Asks + 1`, history kept.
   - **`ClarifyRequest`** with asks ≥ MaxAsks → `OrderResult.Rejected(AskCap)`.
   - **`OrderResult`** → saved to `OrderStore` with its `OrderTrace` (Conversation, Provider, model, audit, AG-UI log) **before** the final events stream. Client state is then reset (`Asks = 0`, `History = []`).
4. Workflow error → `InvalidOperationException` (see order-workflow G1).

## Known defects

- **D1 Ask Limit bypass (priority 1)**: the server trusts the `asks` value the client echoes back. A client that always sends `asks: 0` can be asked without limit. `formal/ask-loop/agui-hostile.cfg` breaks `QuestionsBounded`.
  - **Required**: the server counts Clarifications per Conversation itself, keyed by AG-UI `threadId` or a server-issued conversation id. The client's `asks` is used for display only.
  - **Done when**: `agui-hostile.cfg` passes; a test sends `asks:0` on 3 Unclear Turns in a row and the 3rd Turn returns Rejected(AskCap); A6 still passes.
- **D2 Duplicate cap check**: the Ask Limit is enforced both in `IntentPolicy.UnclearOrGiveUp` and in `Finish:187`. When fixing D1, keep one authority, the server-side count, and remove the other.

## Acceptance criteria

- `AguiEndpointTests` pass.
- WebApp acceptance A1 (golden path), A2 (clarify Turn), A3 (off-topic), A5 (history) and A6 (ask cap) pass.
