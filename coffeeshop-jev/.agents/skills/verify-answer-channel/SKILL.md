---
name: verify-answer-channel
description: "Check a change to how a running order on POST /orders receives the customer's answer through POST /orders/{runId}/answer. Use when editing RunRegistry, AnswerClarificationCommand, or the RequestInfoEvent/finally blocks of PlaceOrderCommand.StreamAsync, or when asked whether an answer can be applied to the wrong question."
---

# Verify the answer channel

**Property:** an answer is only ever used for the question the customer was looking at when they sent it. **Harm if broken:** the customer double-clicks "send", and the second click answers their *next* question, so the order runs on text they never wrote for it.

Tool: TLA+ / TLC 1.7.4, because the bug is one specific interleaving of the SSE loop and a second HTTP request. Model: `formal/answer-channel/AnswerChannel.tla`. Run: `formal/run.sh formal/answer-channel` (about 1 s). If TLC is missing, run `/statechart` once or set `TLA2TOOLS` and `JAVA`.

## What the check says today (commit 5439b7c)

| config | result | meaning |
|---|---|---|
| `code.cfg` | **fail** `AnswerMatchesQuestion` | **finding, open, model only**: `WaitForAnswerAsync` reads the answer, then sets `Pending = false` on the next statement. A second `TrySubmitAnswer` landing between the two sees `Pending == true` and an empty channel, so it is accepted and sits in the channel. The next question's `WaitForAnswerAsync` reads it at once. Path: ask Q1, submit, read, **submit again**, clear pending, ask Q2, Q2 consumes the stale answer. |
| `atomic-consume.cfg` | pass | the fix as modelled: take the answer and clear `Pending` in one step |

The window is one statement wide, so no test replays it deterministically. Treat the finding as a plausible race that the model proves is reachable under the stated step granularity, not as a reproduced failure. One way to close it: clear `Pending` before the channel read and re-check on `TryWrite`, or guard both with a lock.

Do not weaken `AnswerMatchesQuestion`. When fixed, set the `code.cfg` line in `expected.txt` to `pass`.

## Coverage

| model | code |
|---|---|
| `Register`, `Remove`, `Disconnect` | `RunRegistry.Register` / `Remove`; `StreamAsync` try/finally (`runs.Remove`) |
| `Ask` | `runs.MarkPending` in the `RequestInfoEvent` case |
| `Read`, `ClearPending` | `RunRegistry.WaitForAnswerAsync` (`ReadAsync`, then `state.Pending = false`) |
| `Send` | `run.SendResponseAsync` |
| `Submit` | `RunRegistry.TrySubmitAnswer` (`NotFound` / `NotPending` / `Ok`), `AnswerClarificationCommand.Handle` |

Assumptions: each C# statement is one atomic step; the channel is bounded to 1; `Remove` only runs in the loop's own `finally`, so it cannot race the loop's `_runs[runId]` lookup. Left out: the 400 on empty text, run ids, multiple runs.

Sync commit: `5439b7c`. Covered files: `RunRegistry.cs`, `AnswerClarificationCommand.cs`, `PlaceOrderCommand.cs`. If `git diff 5439b7c` on them is not empty, the model needs another look. Move the sync commit only after confirming the model describes the new code.

## When you change the covered code

1. `formal/run.sh formal/answer-channel`; read any failure with `/statechart`.
2. If you add a statement between the read and the clear, or another way to write the channel, add it as its own model action. Do not merge it into an existing one.
3. Intended change: update `AnswerChannel.tla`, `expected.txt`, and this table together.
