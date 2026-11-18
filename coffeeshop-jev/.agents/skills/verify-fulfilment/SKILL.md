---
name: verify-fulfilment
description: "Check a change to what happens after the Gate accepts an order: Split, Barista and Kitchen stations, the fan-in barrier and DeliverExecutor. Use when editing SplitExecutor, StationExecutor (CoversExactly, fallback), StationTicket, DeliverExecutor, StationPolicy, or the fan-out/fan-in edges of OrderWorkflow, or when asked whether an order can drop a line or hang."
---

# Verify fulfilment

**Properties:** (1) the finished `OrderResult` accounts for every line the customer ordered; (2) an accepted order always finishes, it never waits forever for a ticket. **Harm if broken:** a latte is paid for and never made, or the customer's stream hangs open.

Tool: TLA+ / TLC 1.7.4. It tries every line-to-station split and every agent outcome (right ticket, ticket missing a line, exception). Model: `formal/fulfilment/Fulfilment.tla`. Run: `formal/run.sh formal/fulfilment` (about 1 s). If TLC is missing, run `/statechart` once or set `TLA2TOOLS` and `JAVA`.

## What the check says today (commit 5439b7c)

| config | result | meaning |
|---|---|---|
| `code.cfg` | pass | both properties hold for 2 lines over both stations |
| `no-validate.cfg` | fail `OutputCoversAllLines` | mutant: `StationExecutor` without the `CoversExactly` check lets an agent drop a line (R-T2) |
| `no-fallback.cfg` | fail deadlock | mutant: an agent exception sends no ticket; the barrier needs 2 and waits forever (B4/B8) |

The two mutants prove each property can fail. Both are guards in the real code too. Verified by a scratch change on 5439b7c: replacing `if (dto is null || !CoversExactly(dto, mine))` with `if (dto is null)` in `StationExecutor.HandleAsync` fails `StationExecutorTests.HandleAsync_AgentDropsAnItem_FallsBack`; the scratch change was reverted.

## Coverage

| model | code |
|---|---|
| `Split` (any line -> any station) | `SplitExecutor.HandleAsync`, including the fail-open all-Kitchen path and `StationPolicy.Assign` |
| `Run` / `Result` | `StationExecutor.HandleAsync`: empty -> `StationTicket.Empty`; `CoversExactly`; `catch` -> `StationTicket.Fallback` |
| `Deliver` | `DeliverExecutor.HandleAsync` (`tickets.Count < 2` barrier, then `YieldOutputAsync`) |
| two stations always report | `OrderWorkflow.Build`: `AddFanOutEdge(split, [barista, kitchen])`, `AddFanInBarrierEdge` |

Assumption: Deliver handles one ticket at a time and sees the earlier ticket's queued state update (`QueueStateUpdateAsync`). If the MAF version changes superstep semantics, both calls could read an empty list and never deliver; re-check with `WorkflowTests.HappyPath_LatteAndCroissant_CompletesInOrder`. Left out: prices and totals, quantities, Confirm/Review flags, LLM text, duplicate tickets, `Clamped`.

Sync commit: `5439b7c`. Covered files: `SplitExecutor.cs`, `StationExecutor.cs`, `StationPolicy.cs`, `StationTicket.cs`, `DeliverExecutor.cs`, `OrderWorkflow.cs`. If `git diff 5439b7c` on them is not empty, the model needs another look. Move the sync commit only after confirming the model describes the new code.

## When you change the covered code

1. `formal/run.sh formal/fulfilment`; read any failure with `/statechart`.
2. A new way for a station to end (another failure mode, a third station) is a new `Result` case or station in the model, not a tweak to an existing one.
3. Intended change: update `Fulfilment.tla`, `expected.txt`, and this table together.
