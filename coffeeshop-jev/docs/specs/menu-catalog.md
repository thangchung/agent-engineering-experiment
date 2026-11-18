# Spec: Menu catalog

Slices: `src/ProductCatalogService/` (server) and `src/CounterService/Features/Menu/` plus `CatalogClient` (client). Terms: [GLOSSARY.md](../../GLOSSARY.md).

## Purpose

The single source of Menu Items, their prices and their Stations, served over MCP ([ADR-0004](../adr/0004-menu-over-mcp.md)).

## Interface

- **Server**: MCP over HTTP at `/mcp`. One tool, `get_menu`, returns `MenuItem(Id, DisplayName, PriceUsd, Station)[]` (`MenuTools.cs`).
- **Data**: a fixed list of 11 items, 6 Barista and 5 Kitchen (`ProductCatalogService/Domain/MenuItem.cs:16-29`).
- **Client** `CatalogClient`: calls `get_menu` with a **5 s timeout** and keeps the **last good menu** in memory as a fallback. If there is no fallback, it throws `CatalogUnavailableException`.
- **HTTP**: CounterService `GET /menu` → `MenuItem[]`, or **503** problem details when the catalog is unavailable (`GetMenuQuery.cs`).

## Rules

- `MenuItem` and `Station` are **deliberately duplicated** in CounterService and ProductCatalogService, because they are separate deployables. Keep the two copies' shapes in sync by hand.
- Prices are `decimal` (enforced by an architecture test).
- `OrderLine.Name` holds the Menu Item **Id**, not its display name.

## Acceptance criteria

`CatalogClientTests` and WebApp acceptance A4 (menu and cart) pass.
