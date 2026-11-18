# Gate fails closed, Split fails open, when the Decision Model is down

If the Decision Model is unavailable at the **Gate**, the Turn is Rejected (`DecisionModelDown`). Without the Gate nothing stops off-topic or abusive input from reaching the LLM agents, and the shop can't tell an order from anything else. If it is unavailable at the **Split**, the order has already passed the Gate and its lines are known menu items. Every line goes to Kitchen with Flag **Review**, so staff correct the routing by hand instead of the Customer losing an order that is already valid.

This asymmetry is deliberate. Don't "fix" it into one policy.

## Consequences

- The Customer may see a Review-flagged order where everything went to Kitchen. That is expected while the Decision Model is down.
- An LLM failure (as opposed to a Decision Model failure) has no policy yet (PRD OQ1).
