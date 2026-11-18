------------------------- MODULE Fulfilment -------------------------
(* After the Gate accepts: Split -> Barista and Kitchen in parallel -> fan-in barrier -> Deliver.
   Code: SplitExecutor (line -> station), StationExecutor.HandleAsync + CoversExactly (R-T2),
         StationTicket.Empty/Fallback, DeliverExecutor.HandleAsync (tickets.Count < 2 barrier),
         OrderWorkflow.Build (AddFanOutEdge, AddFanInBarrierEdge).
   Assumption: Deliver handles one ticket at a time and sees the previous ticket's queued state update. *)
EXTENDS Naturals, FiniteSets

CONSTANTS Lines,             \* the order lines, e.g. {1, 2}
          ValidateTicket,    \* TRUE: StationExecutor rejects a ticket that drops a line (CoversExactly)
          FallbackOnError    \* TRUE: a failing agent yields StationTicket.Fallback, never nothing (B4/B8)

Stations == {"barista", "kitchen"}
VARIABLES stage, assign, sent, got, covered, out   \* out = [done, lines]: the yielded OrderResult
vars == <<stage, assign, sent, got, covered, out>>

Init == stage = "split" /\ assign = [l \in Lines |-> "kitchen"] /\ sent = [s \in Stations |-> [st |-> "todo", t |-> {}]]
        /\ got = {} /\ covered = {} /\ out = [done |-> FALSE, lines |-> {}]

Mine(s) == {l \in Lines : assign[l] = s}

\* SplitExecutor: every line gets exactly one station (also when the model is down: all Kitchen)
Split == stage = "split" /\ stage' = "run" /\ assign' \in [Lines -> Stations] /\ UNCHANGED <<sent, got, covered, out>>

\* StationExecutor: empty -> Empty ticket (no LLM call); else the agent returns ok, a ticket missing a line, or throws
Ticket(st, t) == [st |-> st, t |-> t]
Result(s) == IF Mine(s) = {} THEN {Ticket("sent", {})}
             ELSE {Ticket("sent", Mine(s))}                                                       \* agent returns the right ticket
                  \cup {Ticket("sent", IF ValidateTicket THEN Mine(s) ELSE Mine(s) \ {l}) : l \in Mine(s)}  \* agent drops a line (caught -> Fallback)
                  \cup {IF FallbackOnError THEN Ticket("sent", Mine(s)) ELSE Ticket("lost", {})}  \* agent throws

Run(s) == /\ stage = "run" /\ sent[s].st = "todo"
          /\ \E r \in Result(s) : sent' = [sent EXCEPT ![s] = r]
          /\ UNCHANGED <<stage, assign, got, covered, out>>

\* DeliverExecutor: one call per ticket; the second one writes the reply and yields the OrderResult
Deliver(s) == /\ sent[s].st = "sent" /\ s \notin got /\ ~out.done
              /\ got' = got \cup {s} /\ covered' = covered \cup sent[s].t
              /\ out' = [done |-> Cardinality(got') >= 2, lines |-> covered']
              /\ UNCHANGED <<stage, assign, sent>>

Done == out.done /\ UNCHANGED vars   \* an order that completed may stop; anything else stopped is a hang

Next == Split \/ (\E s \in Stations : Run(s) \/ Deliver(s)) \/ Done
Spec == Init /\ [][Next]_vars

\* The OrderResult accounts for every line the customer ordered, exactly once.
OutputCoversAllLines == out.done => out.lines = Lines
=============================================================================
