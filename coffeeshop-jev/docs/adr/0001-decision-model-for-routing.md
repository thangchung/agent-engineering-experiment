# Decision Model, not an LLM, routes Turns and Order Lines

The Gate (Intent, on-menu) and the Split (Station per Order Line) ask a Decision Model (choice, score and noul primitives, each with a confidence) instead of prompting an LLM. Routing then becomes fast, cheap, deterministic enough to calibrate, and auditable: every decision has a confidence that maps to Accepted / Unclear / Rejected and to a Flag. LLM agents only write text (extracting lines, Clarifications, Tickets, replies).

## Considered options

- **LLM classifier prompt**: no calibrated confidence, slower and costlier per Turn, and harder to evaluate.
- **Menu lookup rules only**: can't tell order from off-topic, and can't flag uncertain Stations.

## Consequences

- Thresholds are per Provider and need calibrating on labelled examples ([ADR-0002](0002-provider-profiles-by-config.md)).
- When the Decision Model is down, a fallback policy is needed ([ADR-0003](0003-gate-fails-closed-split-fails-open.md)).
