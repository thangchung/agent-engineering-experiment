# AG-UI front door, with the Conversation held by the client

The WebApp talks to one custom MAF agent, `CoffeeShopAgent`, over AG-UI. Each AG-UI run is exactly one Turn: a Clarification ends the run (`turnBoundary`), and the next Turn starts a fresh workflow. The Conversation (`history`, `asks`) is sent back by the client every Turn, so the server keeps no session. This was chosen because .NET AG-UI hosting doesn't map MAF workflow interrupts (`RequestPort`) onto AG-UI, so a run can't pause and wait for the Customer's answer.

## Consequences

- Client state is **untrusted**: the server validates and clamps `customerId`, `asks` and `history`.
- Clamping alone doesn't make the Ask Limit hold: a client can always send `asks: 0` (`formal/ask-loop/agui-hostile`). The Ask Limit needs a server-side count, which is open defect D1 in `specs/front-door-agui.md`. That count is the one piece of state this decision has to give up.
- The older `RequestPort`-based SSE channel (`POST /orders` + `/answer`) is deprecated, not removed.
