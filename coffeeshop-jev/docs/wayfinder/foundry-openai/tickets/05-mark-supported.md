---
title: Mark foundry-openai supported
type: wayfinder:task
status: closed
blocked_by: []
assignee: claude (session 2026-11-17)
---

## Question

Once the evals pass, record the outcome where the next reader will look:

- set the chosen thresholds in `DecisionProfile.FoundryOpenAI`;
- replace "Uncalibrated" in its doc comment with the measured spread and the probe date;
- drop "uncalibrated" from the provider table in `docs/specs/decision-model-client.md`;
- close PRD OQ5.

Offline tests must stay green.

## Resolution (2026-11-17)

Thresholds were already in `DecisionProfile.FoundryOpenAI` (ticket 08). Doc comment now says "Supported" with the date and eval results; the spec's provider table says supported; PRD OQ5 marked resolved and its backlog item removed. 160/160 offline tests pass.
