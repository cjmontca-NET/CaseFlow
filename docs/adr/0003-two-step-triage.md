# ADR 0003 — Multi-step triage: tools, classification, evidence check

**Status:** accepted

## Context
The first version asked for tools and structured output in the same run (`RunAsync<TriageResult>`). With Ollama, the JSON schema response format constrains the whole generation, so the model never called the catalogue tools and invented procedure codes. Unit tests did not catch it because the fake `IChatClient` returned the JSON directly.

## Decision
- **Step 1:** the triage agent reasons with the catalogue tools, with no response format.
- **Step 2:** a tool-less agent turns that conversation into a typed `TriageClassification`.
- **Step 3:** a call that only sees the request writes a one-sentence English summary, with a cap on output tokens. Code keeps the first sentence and redacts identity numbers and emails.
- **Step 4:** another call quotes, for each catalogue requirement, the words of the request that provide it. Code (`RequirementVerification`) treats a requirement as missing unless the quote really appears in the request.
- Guardrails and the domain acceptance rule stay as in ADR 0002.

## Consequences
- ✅ The model reads the catalogue, and the output is still typed and validated.
- ✅ A test checks the order: tool calls without a response format, then structured output without tools.
- ✅ The model cannot claim information was provided by quoting words that are not there.
- ⚠️ More model calls per case, so more latency (about 1.5 to 4 minutes on CPU).
- ⚠️ A real quote can still be irrelevant, and a small model can miss information that is there; the evaluation suite (roadmap) should measure both.
