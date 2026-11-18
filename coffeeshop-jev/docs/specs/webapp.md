# Spec: WebApp (Blazor UI)

Slice: `WebApp/` (repo root). Blazor Server on net11, using `Microsoft.AspNetCore.Components.AI` (preview). Terms: [GLOSSARY.md](../../GLOSSARY.md). The UX of record is the click-through mock in `ui-prototypes/`.

## Pages

| Route | Purpose | Calls |
|---|---|---|
| `/` Order | chat (AG-UI), suggestion chips, `TicketRail` showing the order state | `/agui` |
| `/menu` | menu board, cart (≤ 20 per item). "Place order" sends "N × Name, …" as a chat message | `GET /menu`, then `/agui` |
| `/orders` | Order History, Mine / Everyone, status filters | `GET /orders[?customerId]` |
| `/orders/{n}` | Order detail: result, raw JSON, audit log, AG-UI event log | `GET /orders/{n}` |
| `/not-found` | fallback | – |

## Session (`OrderSession`, one per circuit)

- Guest id `guest-xxxxxxxx`, kept in localStorage key `cs.guest`.
- Cart, and an event log capped at 300 entries.
- A `UIAgent` pointed at `/agui` that echoes back only `customerId`, `asks` and `history`.

## Rules

- The WebApp **never** calls the legacy `POST /orders` or `/answer`.
- DTOs in `WebApp/Models/Dtos.cs` are hand-kept copies of the server shapes, with enums as strings. When a server contract changes, update them in the same change.
- The `Components.Web ExcludeAssets="all"` workaround in `WebApp.csproj` stays while `Components.AI` is in preview: the preview pulls in Components.Web 12.0-alpha, and removing the workaround fails restore with NU1109.

## Acceptance criteria

`WebApp/acceptance/run.sh` passes A1–A8 (golden path, clarify, off-topic, menu and cart, history, ask cap, UI/UX, order details).
