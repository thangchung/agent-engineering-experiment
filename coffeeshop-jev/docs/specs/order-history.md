# Spec: Order History and order store

Slice: `src/CounterService/Features/Orders/Common/OrderStore.cs`, `OrderTrace.cs`, `ListOrdersQuery.cs`. Terms: [GLOSSARY.md](../../GLOSSARY.md).

## Purpose

Keeps every Order, Completed or Rejected, with an audit trail, so Customers can see their Order History and developers can inspect how each decision was made.

## Interface

- `OrderRecord(Number, CreatedAt, Result, CustomerId?, Trace?)`. Numbers increase from 1.
- `OrderTrace(Conversation, Provider, Model, Audit: AuditEntry(At, Kind, Detail)[], AgUi: event log)`.
- `OrderStore` (singleton, `ConcurrentDictionary`): `NextNumber()`, `Add(result, customerId?, trace?, number?)`, `Get(number)`, `ListNewestFirst()`, `ListByCustomer(customerId)`.
- **HTTP**:
  - `GET /orders?customerId=` → `OrderRecord[]`, newest first. Omit `customerId` to get every order.
  - `GET /orders/{number:int}` → `OrderRecord`, or 404.
- **In chat**: Gate outcome `HistoryRequested` → `show_history` with the Customer's last 10 **Completed** Orders.

## Rules

- **In memory only**; lost on restart. This is a PRD non-goal and needs no ADR.
- The AG-UI path stores the Customer id and the trace. The legacy SSE path stores neither.
- The order is stored **before** the final AG-UI events stream, so a client that receives an `OrderNumber` can always fetch it.

## Acceptance criteria

`EndpointTests` (orders) and WebApp acceptance A5 (history) and A8 (order details) pass.
