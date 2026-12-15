# ADR 0007 — Multi-agent triage as an Agent Framework workflow

**Status:** accepted

## Context
After ADR 0003 and ADR 0004 the triage was one class that called six agents in a fixed order. It worked, but the order was buried in `TriageAgent.TriageAsync`, a step could not be skipped or replaced without editing it, and nothing checked the classifier's choice: one small model decided alone.

## Decision
The triage is a graph of executors built with `Microsoft.Agents.AI.Workflows` (`TriageWorkflow`):

```
Screen ──► Classify ──► Extract ──┬──► Review ──► Decide
                                  └─(flagged or unknown code)──► Decide
```

| Executor | Agents | Job |
|---|---|---|
| `Screen` | injection screener | Removes sentences that talk to the assistant (ADR 0004) |
| `Classify` | triage agent (catalogue tools) + extractor | Picks the procedure and the priority (ADR 0003) |
| `Extract` | summariser + requirement verifier | Writes the English summary and finds what is missing from verified quotes |
| `Review` | second reviewer, no tools | Says whether the procedure fits the request |
| `Decide` | none (code) | Applies `TriageAgent.Sanitize` and the warnings, and yields the `CaseTriagedIntegrationEvent` |

- **Agents propose, code decides.** A disagreeing reviewer can only set the confidence to 0 and prefix the summary, so the case goes to a person. It cannot change the procedure. The domain rule in `Case.ApplyAutomaticTriage` stays the final gate.
- **Conditional edge.** `Review` is skipped when the request was flagged as an injection attempt or the procedure code is unknown: both go to a person anyway, and it saves a model call.
- **One workflow per case.** A `Workflow` cannot be reused while another run owns its executors (found by the integration tests; the unit tests ran only one case). `TriageAgent` builds the graph for each case over the shared, stateless agents. A unit test runs several cases one after another and at once.
- `ITriageAgent` does not change, so the API, the events and the front end are untouched.

## Consequences
- ✅ The steps, their order and the skip rule are visible in one place, and each step has its own agent and instructions.
- ✅ A second opinion catches classifications that the first agent got wrong, and errs towards human review.
- ✅ Executors show up as spans in the Aspire dashboard (`Microsoft.Agents.AI*` is already a traced source).
- ⚠️ One more model call per case (about 15 to 30 seconds on CPU).
- ⚠️ A small model can disagree without reason. That costs a review by a person, never a wrong automatic acceptance. See `docs/evaluation.md` for how often it happens.
- ⚠️ Messages between executors are plain in-memory records. Checkpointing (resuming a half-finished triage) would need them to be serialisable; it is not used yet.
