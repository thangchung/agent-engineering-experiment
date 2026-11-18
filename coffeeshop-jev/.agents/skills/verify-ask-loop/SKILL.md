---
name: verify-ask-loop
description: "Check a change to the order clarify loop (Gate, Extract, Clarify, MaxAsks, ask cap) on both transports, POST /orders (SSE) and POST /agui. Use when editing IntentPolicy, GateExecutor, ExtractExecutor, ClarifyExecutor, CoffeeShopAgent.Finish/ReadClientState, or PlaceOrderCommand, or when asked whether a customer can be asked too many questions."
---

# Verify the ask loop

**Property:** in one order, the customer is asked at most `IntentPolicy.MaxAsks` (2) questions. **Harm if broken:** the order never ends, and every turn costs a decision-model call and an LLM call.

Tool: TLA+ / TLC 1.7.4. It checks every order of Gate / Extract / customer-answer steps, which tests cannot enumerate. Model: `formal/ask-loop/AskLoop.tla`. Run: `formal/run.sh formal/ask-loop` (about 1 s). TLC and Java come from mise; if `mise where http:tla2tools` is empty, run `/statechart` once (it installs both) or set `TLA2TOOLS` and `JAVA`.

## What the check says today (commit 5439b7c)

| config | transport | result | meaning |
|---|---|---|---|
| `agui.cfg` | /agui | pass | cap holds |
| `sse.cfg` | /orders | pass | cap holds. **Fixed**: `ExtractExecutor` used to send `Unclear` without counting the ask, so Gate-accepts / Extract-fails looped forever. It now spends an ask, and gives up with `Rejected(AskCap)` (new `Rejected -> reply` edge after Extract in `OrderWorkflow`). Pinned by `FormalReplayTests.Sse_ExtractFailureLoop_IsCappedByMaxAsks`. |
| `sse-uncounted.cfg` | /orders | **fail** `QuestionsBounded` | mutant: the old behaviour; proves the property can fail |
| `agui-hostile.cfg` | /agui | **fail** `QuestionsBounded` | **finding, open**: `asks` and `history` live in the browser; `ReadClientState` clamps them but cannot tell a reset to 0 from the truth, so the cap is advisory |

`formal/ask-loop/expected.txt` records exactly these results; `run.sh` exits 1 on any difference. The open finding and the mutant are expected failures. Do not edit the model or weaken the property to make them pass. When someone fixes the open finding, change its line in `expected.txt` to `pass`.

## Coverage (what each model part means)

| model | code |
|---|---|
| `GateUnclear`, `GateAccept`, `GateOffTopic`, `GateShow` | `IntentPolicy.Decide` / `UnclearOrGiveUp`; `GateExecutor.HandleAsync` (`newAsks = decision is Unclear ? Asks + 1 : Asks`) |
| `ExtractOk`, `ExtractFails` | `ExtractExecutor.HandleAsync` (no usable lines -> `IntentPolicy.UnclearOrGiveUp`, `Asks + 1`) |
| `ExtractFails` cap on agui | `ExtractExecutor` (first line of defence) and `CoffeeShopAgent.Finish`, case `ClarifyRequest when working.Asks >= MaxAsks` (backup) |
| `Answer` with `Hostile` | `CoffeeShopAgent.ReadClientState` (`Math.Clamp(n, 0, MaxAsks)`), `OrderSession.CreateAgent` (echoes `asks`) |
| `Transport = "sse"` | `PlaceOrderCommand.StreamAsync`, `OrderWorkflow.Build` (RequestPort -> Gate edge) |

Left out: what the model says (it is only pass/fail), menu and history intents beyond "ends the order", concurrency between turns of one customer, `History` contents.

Sync commit: `5439b7c` plus the uncommitted Extract fix (update this line to the commit that lands it). Covered files: `IntentPolicy.cs`, `GateExecutor.cs`, `ExtractExecutor.cs`, `ClarifyExecutor.cs`, `CoffeeShopAgent.cs`, `PlaceOrderCommand.cs`, `OrderWorkflow.cs`. If `git diff 5439b7c -- <those files>` is not empty, the model needs another look. Move the sync commit forward only after you confirm the model still describes the code at the new commit.

## When you change the covered code

1. Run `formal/run.sh formal/ask-loop`. Read any result with `/statechart` (it shows each violation as its shortest path in plain words, and draws the flow when a config passes).
2. A mismatch means a real change in behaviour OR a stale model. Decide which by reading the table above, not by editing `expected.txt` first.
3. The guard is pinned in real code: replacing `IntentPolicy.UnclearOrGiveUp(..., state.Asks)` in `ExtractExecutor` with a plain `new Unclear(...)` fails `FormalReplayTests.Sse_ExtractFailureLoop_IsCappedByMaxAsks` (checked, then reverted). `AguiEndpointTests.ExtractKeepsFailing_AfterTwoAsks_...` still covers the agui path.
4. Intended change to the loop: edit `AskLoop.tla`, keep each action pointing at the code it models, update `expected.txt` and this coverage table.
