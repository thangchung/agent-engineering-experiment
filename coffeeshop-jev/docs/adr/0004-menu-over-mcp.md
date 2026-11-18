# The menu is served by a separate catalog service over MCP

ProductCatalogService owns the Menu Items and exposes a single MCP tool, `get_menu`, over HTTP. CounterService calls it through `CatalogClient`, which has a 5 s timeout and keeps the last good menu as a fallback. MCP rather than plain REST is a **requirement of the original brief** (`PROMPT.md` §5: `ModelContextProtocol.AspNetCore` for the MCP server and client). The point is to demonstrate MCP in a MAF app. No technical trade-off against REST was recorded.

## Consequences

- `MenuItem` and `Station` exist in both services and are kept in sync by hand.
- The catalog becomes a startup dependency: `counter` waits for `catalog` in the AppHost. A cold catalog with no cached menu gives `GET /menu` a 503.
