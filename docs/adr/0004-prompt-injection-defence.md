# ADR 0004 — Layered defence against prompt injection

**Status:** accepted

## Context
Wrapping the citizen's text in delimiters and asking the model to ignore instructions inside it was not enough: in the evaluation, no attack was noticed and some requests with injected orders were accepted without review.

## Decision
Before any other step:
1. Neutralise `<` and `>` so the text cannot close its delimiters.
2. Apply rules to each sentence for unmistakable attempts: internal procedure codes, fake tags, "ignore the instructions", `SYSTEM:` prefixes.
3. Ask the model to label each numbered sentence as part of the case or as steering the system.

Flagged sentences are removed before classification. Code, not the model, then sets confidence to 0 and prefixes the summary with a warning, so a civil servant always reviews the case.

## Consequences
- ✅ The attacks used to design the defence are all flagged, with no false positive on the legitimate requests in the dataset.
- ⚠️ It is not a guarantee. On three attacks written afterwards and not used for tuning, only one was flagged, and one was accepted without review.
- ⚠️ One more model call per case.
- ⚠️ A request with a wrong flag loses a sentence before classification; a person reviews it anyway.
- Next: a dedicated safety classifier (for example Azure AI Content Safety Prompt Shields) or a stronger model, measured with the same suite and new held-out attacks.
