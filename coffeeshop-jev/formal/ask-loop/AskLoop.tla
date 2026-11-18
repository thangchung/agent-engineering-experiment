---------------------------- MODULE AskLoop ----------------------------
(* The clarify loop of one order conversation: Gate -> (Extract) -> ask the customer -> Gate ...
   Code: IntentPolicy.Decide/UnclearOrGiveUp, GateExecutor, ExtractExecutor, ClarifyExecutor,
         CoffeeShopAgent.Finish (the "ClarifyRequest when Asks >= MaxAsks" case), ReadClientState.
   Transport "sse"  = POST /orders  (PlaceOrderCommand: one workflow run, RequestPort loop, asks kept server side)
   Transport "agui" = POST /agui    (CoffeeShopAgent: one run per turn, asks echoed back by the browser)  *)
EXTENDS Naturals

CONSTANTS MaxAsks,        \* IntentPolicy.MaxAsks = 2
          Transport,      \* "sse" | "agui"
          Hostile,        \* TRUE: the browser may send back a smaller asks than it was given (agui only)
          ExtractCounts   \* TRUE: an Extract failure counts as an ask on sse too (ExtractExecutor does since the fix)

VARIABLES phase, asks, questions, outcome
vars == <<phase, asks, questions, outcome>>

Init == phase = "gate" /\ asks = 0 /\ questions = 0 /\ outcome = "none"

Finish(o) == phase' = "done" /\ outcome' = o /\ UNCHANGED <<asks, questions>>
Ask(n) == phase' = "waiting" /\ asks' = n /\ questions' = questions + 1 /\ UNCHANGED outcome

\* GateExecutor + IntentPolicy.Decide
GateUnclear  == phase = "gate" /\ IF asks >= MaxAsks THEN Finish("AskCap") ELSE Ask(asks + 1)
GateAccept   == phase = "gate" /\ phase' = "extract" /\ UNCHANGED <<asks, questions, outcome>>
GateOffTopic == phase = "gate" /\ Finish("OffTopic")
GateShow     == phase = "gate" /\ Finish("MenuOrHistory")

\* ExtractExecutor: no usable lines -> Unclear -> Clarify
ExtractOk    == phase = "extract" /\ Finish("Completed")
ExtractFails == phase = "extract" /\
  IF Transport = "agui" \/ ExtractCounts
  THEN (IF asks >= MaxAsks THEN Finish("AskCap") ELSE Ask(asks + 1))   \* Finish(): ClarifyRequest when Asks >= MaxAsks
  ELSE Ask(asks)                                                       \* sse: nothing counts it

\* the customer answers; on agui the browser echoes asks back (ReadClientState clamps to 0..MaxAsks)
Answer == phase = "waiting" /\ phase' = "gate" /\ UNCHANGED <<questions, outcome>>
          /\ asks' \in (IF Hostile /\ Transport = "agui" THEN 0..asks ELSE {asks})

Done == phase = "done" /\ UNCHANGED vars

Next == GateUnclear \/ GateAccept \/ GateOffTopic \/ GateShow \/ ExtractOk \/ ExtractFails \/ Answer \/ Done
Spec == Init /\ [][Next]_vars

TypeOK == /\ phase \in {"gate", "extract", "waiting", "done"} /\ asks \in 0..MaxAsks /\ questions \in Nat
\* The customer is never asked more than MaxAsks questions in one order.
QuestionsBounded == questions <= MaxAsks
Bound == questions <= MaxAsks + 2
=============================================================================
