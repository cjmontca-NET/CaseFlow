# ADR 0003 — Two-step triage: tools first, structured output second

**Status:** accepted

## Context
The first version asked for tools and structured output in the same run (`RunAsync<TriageResult>`). With Ollama, the JSON schema response format constrains the whole generation, so the model never called the catalogue tools and invented procedure codes. Unit tests did not catch it because the fake `IChatClient` returned the JSON directly.

## Decision
- **Step 1:** the triage agent reasons with the catalogue tools, with no response format.
- **Step 2:** a tool-less agent turns that conversation into a typed `TriageResult`.
- Guardrails and the domain acceptance rule stay as in ADR 0002.

## Consequences
- ✅ The model reads the catalogue, and the output is still typed and validated.
- ✅ A test checks the order: tool calls without a response format, then structured output without tools.
- ⚠️ One more model call per case, so more latency.
- ⚠️ With a small local model the list of missing information is unreliable; the evaluation suite (roadmap) should measure it.
