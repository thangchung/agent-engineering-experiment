# A new workflow instance is built for every run

`OrderWorkflow.Build(...)` is called per run (each AG-UI Turn, each SSE order) rather than once at startup. MAF workflow instances can't run concurrently: a second run on the same instance fails, which a test confirms. Per-run building also lets each run carry its own Customer id, `OrderState` and `DecisionProfile` without global mutable state.

## Consequences

- Never register the built workflow as a singleton or cache it.
- Building is cheap (no I/O). Agents and clients are singletons injected into it.
