------------------------- MODULE AnswerChannel -------------------------
(* One order run on POST /orders waiting for the customer's answers via POST /orders/{runId}/answer.
   Code: RunRegistry (Register, MarkPending, WaitForAnswerAsync, TrySubmitAnswer, Remove),
         PlaceOrderCommand.StreamAsync (the RequestInfoEvent case + finally), AnswerClarificationCommand.Handle.
   Atomic steps = single statements; RunState.Pending is volatile, the channel is bounded(1).
   Answer tags: the number of the question the browser saw when it answered (ghost, not in the code). *)
EXTENDS Naturals

CONSTANTS MaxQ,           \* questions the run asks (IntentPolicy.MaxAsks + 1 at most)
          MaxSubmits,     \* accepted answers the customer can make
          AtomicConsume   \* TRUE: reading the answer and clearing Pending are one step (not what the code does today)

VARIABLES pc, reg, pending, chan, q, consumed, subs
vars == <<pc, reg, pending, chan, q, consumed, subs>>

Init == pc = "start" /\ reg = FALSE /\ pending = FALSE /\ chan = 0 /\ q = 0 /\ consumed = 0 /\ subs = 0

Register == pc = "start" /\ reg' = TRUE /\ pc' = "ask" /\ UNCHANGED <<pending, chan, q, consumed, subs>>

\* RequestInfoEvent: runs.MarkPending, yield the question, then WaitForAnswerAsync
Ask == /\ pc = "ask"
       /\ IF q < MaxQ THEN pending' = TRUE /\ q' = q + 1 /\ pc' = "wait"
                      ELSE UNCHANGED <<pending, q>> /\ pc' = "end"
       /\ UNCHANGED <<reg, chan, consumed, subs>>

\* await state.Answers.Reader.ReadAsync(...) -- then, on the next statement, state.Pending = false
Read == /\ pc = "wait" /\ chan # 0
        /\ consumed' = chan /\ chan' = 0
        /\ IF AtomicConsume THEN pending' = FALSE /\ pc' = "send" ELSE pc' = "clear" /\ UNCHANGED pending
        /\ UNCHANGED <<reg, q, subs>>
ClearPending == pc = "clear" /\ pending' = FALSE /\ pc' = "send" /\ UNCHANGED <<reg, chan, q, consumed, subs>>
Send == pc = "send" /\ pc' = "ask" /\ UNCHANGED <<reg, pending, chan, q, consumed, subs>>   \* run.SendResponseAsync

\* client disconnect: cancellation jumps to the finally block
Disconnect == pc \in {"ask", "wait", "clear", "send"} /\ pc' = "end" /\ UNCHANGED <<reg, pending, chan, q, consumed, subs>>
Remove == pc = "end" /\ reg' = FALSE /\ pending' = FALSE /\ pc' = "closed" /\ UNCHANGED <<chan, q, consumed, subs>>

\* TrySubmitAnswer: Ok only when registered, Pending, and the 1-slot channel is free
Submit == /\ reg /\ pending /\ chan = 0 /\ subs < MaxSubmits
          /\ chan' = q /\ subs' = subs + 1 /\ UNCHANGED <<pc, reg, pending, q, consumed>>

Done == pc = "closed" /\ UNCHANGED vars

Next == Register \/ Ask \/ Read \/ ClearPending \/ Send \/ Disconnect \/ Remove \/ Submit \/ Done
Spec == Init /\ [][Next]_vars

\* An answer is only ever used for the question the customer was looking at when they sent it.
AnswerMatchesQuestion == pc \in {"clear", "send"} => consumed = q
\* A run that is gone never looks pending.
NoOrphanPending == ~reg => ~pending
=============================================================================
