# Providers are swapped by a configuration profile, not by code

Each Provider (typesafe, openjev, microsoft, laya, custom) is a `DecisionProfile`: model, endpoint path, auth header, thresholds, gate mode (Choice or Noul) and whether the Split uses the model. `DecisionModel:Provider` selects one, and an unknown value fails at startup. Providers differ in more than their URL. Measured confidence ranges differ: laya argmax confidence sits at 0.1–0.3, and Microsoft-Decision-1 needed an intent cut-off of 0.7. Some providers can't separate classes at all: laya's on-menu signal doesn't, so laya turns model splitting off rather than using a threshold that hides the weakness.

## Consequences

- A new Provider means one profile entry, calibrated on labelled examples, and an eval run (R-G3, R-S2, R-S3). Executors don't change.
- `IntentPolicy` and `StationPolicy` constants duplicate the Typesafe values as defaults for a null profile.
