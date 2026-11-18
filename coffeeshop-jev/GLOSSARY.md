# Coffee Shop Ordering

A customer orders food and drinks from a coffee shop by chat. The shop decides what the customer wants, asks a follow-up question when the request is unclear, routes each item to the station that makes it, and replies with the finished order.

## Customer and conversation

**Customer**:
A person ordering through the shop's chat, identified by a guest id.
_Avoid_: user, guest, client

**Turn**:
One customer message together with the shop's reply to it.
_Avoid_: request, message, step

**Conversation**:
The Turns that lead to a single Order.
_Avoid_: history, chat history, session

**Clarification**:
One follow-up question the shop asks the Customer because the request was Unclear.
_Avoid_: ask, clarify request, question

**Ask Limit**:
The maximum number of Clarifications the shop asks in one Conversation before giving up.
_Avoid_: max asks, ask cap (as a number)

## Deciding

**Decision Model**:
The classifier that answers choice, score and yes/no questions about a Customer's message, each answer with a confidence. It decides what the customer wants; it doesn't write text.
_Avoid_: Jev, OpenJev, DecisionModel (as the concept name)

**Provider**:
One concrete Decision Model service and its settings, such as typesafe, openjev, laya or microsoft.
_Avoid_: backend, vendor, engine

**Refusal**:
The Decision Model declining to answer one question. It isn't a low-confidence answer, but the shop treats it as unsure.
_Avoid_: error, failure, no answer

**Intent**:
What the Customer wants from a Turn: to place an order, see the menu, see their Order History, or something off-topic.
_Avoid_: purpose, category, action

**Gate**:
The first decision on every Turn. It turns the Customer's Intent into one outcome: Accepted, Unclear, Menu request, Order History request, or Rejected.
_Avoid_: validator, classifier step, router

**Accepted**:
The Gate outcome for an order that is clearly for items on the menu.

**Unclear**:
The Gate outcome when the shop can't be confident what the Customer wants. It leads to a Clarification.
_Avoid_: ambiguous, needs clarification

**Rejected**:
An outcome that ends the Conversation without an Order being made, given with a reason: off-topic, Ask Cap, or Decision Model down.
_Avoid_: refused, denied, blocked

**Ask Cap**:
The Rejected reason given when the Ask Limit is reached and the request is still Unclear.

## Order and fulfilment

**Menu Item**:
Something the shop sells, with a display name, a price, and the Station that makes it.
_Avoid_: product, SKU, catalog item

**Off-Menu Item**:
Something the Customer asks for that isn't a Menu Item. An order that includes one leads to a Clarification; it is never silently dropped.
_Avoid_: unknown item, invalid item

**Order Line**:
One Menu Item and its quantity within an Order. The price always comes from the menu.
_Avoid_: item, line item, cart entry

**Order**:
The numbered result of a Conversation, either Completed (with Order Lines, Tickets and a total) or Rejected (with a reason).
_Avoid_: run, purchase, transaction

**Order History**:
A Customer's past Orders.
_Avoid_: history (alone), past runs

**Station**:
The place that prepares a Menu Item: Barista (drinks) or Kitchen (food).
_Avoid_: department, queue, worker

**Flag**:
How much staff should double-check the Station an Order Line was routed to: None, Confirm, or Review.
_Avoid_: band, badge, confidence band

**Ticket**:
One Station's list of work for an Order: each Order Line with preparation steps and an estimated time in minutes.
_Avoid_: job, work order

**Fallback Ticket**:
A Ticket made without preparation detail, used when the Station could not produce a proper one. It still lists every Order Line.
_Avoid_: empty ticket, error ticket
