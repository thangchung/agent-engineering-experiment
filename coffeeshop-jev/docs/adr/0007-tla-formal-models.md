# TLA+ models check the ask loop, fulfilment and the answer channel

Three behaviours are hard to cover with example-based tests: whether Clarifications are bounded across Turns and hostile clients, whether every Order Line reaches a Ticket under any agent failure, and whether answers match questions when two requests race. Small TLA+ models in `formal/` (run with TLC through `formal/run.sh`) check these invariants against configs that mirror the code. Each counterexample found is replayed as a .NET regression test (`FormalReplayTests`).

## Consequences

- A model's `expected.txt` records known failures (`agui-hostile`, the answer channel's `code.cfg`). A fix must flip that file and add a replay test.
- The models drift if the code changes without them. Changing the ask loop, the Split/Station fan-out or `RunRegistry` means updating the matching model.
