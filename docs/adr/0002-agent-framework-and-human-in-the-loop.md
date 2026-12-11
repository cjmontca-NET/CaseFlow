# ADR 0002 — Microsoft Agent Framework with human-in-the-loop

**Status:** accepted

## Context
Classifying citizen requests is a good fit for an LLM, but in a public administration an AI decision cannot be final when it is uncertain, and the model must not invent procedures.

## Decision
- Build the agent with **Microsoft Agent Framework** (successor of Semantic Kernel + AutoGen) on top of `Microsoft.Extensions.AI.IChatClient`, so the model provider (Ollama, Azure OpenAI, OpenAI…) is a DI registration.
- Ground the agent with **tools** that read the procedure catalogue, and require **structured output** (`TriageResult`).
- Apply **deterministic guardrails** after the model, and keep the acceptance rule in the **domain**: confidence threshold + no missing information, otherwise human review.
- Treat the citizen's text as data (delimited in the prompt) to reduce prompt injection.

## Consequences
- ✅ Model can be swapped without touching business code; tests use a fake `IChatClient`.
- ✅ Every AI decision is traceable (OpenTelemetry) and reversible by a person.
- ⚠️ Quality depends on the model; an evaluation suite is needed (roadmap).
