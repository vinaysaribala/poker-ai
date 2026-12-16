# AI architecture

## Principles

- Use Microsoft Foundry for model access/orchestration and Azure Speech for speech capabilities through server-side adapters.
- AI is an assistant, not a financial authority. Deterministic .NET domain logic owns validation, balance computation, and settlements.
- All commands execute under the authenticated user's permissions. The model cannot select an identity, bypass authorization, call arbitrary tools, or write directly to storage.
- The owner-approved baseline requires explicit user confirmation before any AI-originated financial write.
- Minimize prompts and telemetry; do not include unnecessary contact data or secrets.

## Proposed flow

```mermaid
sequenceDiagram
  actor U as User
  participant UI as Web / mobile assistant
  participant S as Azure Speech adapter
  participant O as .NET AI orchestration
  participant F as Microsoft Foundry
  participant D as Domain application
  participant DB as PostgreSQL
  U->>UI: Typed or spoken request
  opt Voice request
    UI->>O: Audio with informed permission
    O->>S: Authorized transcription request
    S-->>O: Transcript
    O-->>UI: Show transcript
  end
  UI->>O: Text + authorized game context
  O->>F: Constrained prompt and tool schema
  F-->>O: Intent, typed arguments, or clarification
  O->>D: Read-only query or validated preview request
  D->>DB: Read canonical state
  DB-->>D: Authorized state
  D-->>O: Grounded result / proposal
  O-->>UI: Answer or exact proposed action
  U->>UI: Explicitly confirm or cancel
  UI->>O: Confirmation bound to proposal/version
  O->>D: Reauthorize and execute use case
  D->>DB: Commit audited change
  D-->>UI: Canonical result
```

## Tool/function design

Initial tool set should be small and typed, for example: find an authorized game, list participants, read balance/statistics, draft a buy-in/return command, request a settlement preview. Add mutation confirmation only after the user-facing preview contract is proven.

For every tool:

- Define an explicit schema with bounded fields/enums and required units.
- Bind actor and resource scope from server-side authentication, not model output.
- Recheck access, state version, and domain rules at execution time.
- Set timeouts, input/output size limits, rate limits, and safe retry semantics.
- Return stable errors and ask clarification instead of defaulting ambiguous values.
- Record tool name, policy result, actor, and correlation id; avoid recording full user audio/transcript by default.

## Safety and failure handling

- Treat user text, speech, retrieved profiles, and tool outputs as untrusted input; defend against prompt injection and data exfiltration.
- Do not expose system prompts, credentials, unrelated profiles, hidden reasoning, or model-provider internals.
- Constrain output to a schema; validate every argument independently.
- Require user confirmation before financial changes, with a preview bound to exact parameters, current game version, and expiry.
- A confirmation must be explicit, not inferred from silence, a generic "yes" after context changed, or a transcription with unresolved ambiguity.
- If Foundry/Speech is unavailable, manual workflows continue. Do not fabricate answers or present a failed tool call as success.
- Keep provider output separate from domain audit records; store only approved minimal decision metadata.

## Evaluation and observability

Create a synthetic, owner-approved evaluation set covering common commands, ambiguous names, unit confusion, unsupported actions, unauthorized resources, prompt injection, noisy speech, and provider failures. Track intent/slot accuracy, clarification rate, unsafe-action attempts blocked, tool authorization outcomes, latency, and cost. Define thresholds before release. Human-review samples under an approved privacy process.

## Approved later capabilities (D054–D059)

Support authorized historical insights, game and player management, buy-ins, returns, expenses, settlement previews and calculation explanations. Let users press and hold or tap to start with automatic speech-end detection. Always show text and make speech output optional.

Preview every action in a batch with its exact target, unit and value. Resolve duplicate names by asking. One confirmation covers the reviewed batch. Voice may confirm routine buy-ins, returns and expenses. Require an on-screen action for settlement and financial corrections. Proposed mixed-batch rule: use the strictest confirmation method and reject the whole batch if any action fails. Resolve Q16 before implementation. Test changes to permissions or arguments between preview and execution.

## Baseline constraints

D141 defaults to no application retention of prompts or voice recordings. Exclude raw content from diagnostics and evaluation traces. Check provider retention separately. Under D142 the deterministic domain alone computes settlements. Agents can request a preview and explain authorized results. They cannot independently approve settlement or bypass the separate Auto Adjust review.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
