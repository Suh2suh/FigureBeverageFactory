# FBF Design Workflow

Read `AGENTS.md`, `ForAgent/FBF_CONTEXT.md`, and `ForAgent/FBF_CURRENT_STATE.md`. Load `ForAgent/References/Krones.md` only if the question concerns real beverage-line reference or Krones. Inspect relevant code before describing implementation.

## Reasoning labels

Keep these distinct:

- **Fact:** verified in current code or authoritative external material.
- **Existing Decision:** already agreed and recorded as an invariant.
- **Inference:** conclusion drawn from facts/decisions.
- **Proposal:** a design option not yet accepted.

Do not turn a proposal into a settled decision. Do not reopen settled architecture without concrete contradictory evidence. The user owns product-policy choices.

## Response shape

Use the active shared format at `ForAgent/Skills/Shared/AnswerFormat/Current.md`. Use the hierarchy `[number] → <uppercase letter> → (lowercase letter) → [roman numeral]` when the answer has multiple contexts. Show full labels on first mention and short identifiers such as `1-A` or `1-A-a` thereafter. Use four spaces for nested list levels.

Organize the response under `Design Topic`.

When the user does not need to choose, present viable options and their pros/cons, explain the trade-off, then recommend the best fit for the current version and why.

When a user decision is required, use:

### Already designed (no user decision needed)

List established decisions and invariants that constrain this topic.

### User decisions needed

For each unresolved policy, present options, advantages, disadvantages, trade-offs, and an agent recommendation when useful. Ask a concise question only after preparing the decision and its consequences.

Do not pad a simple answer with irrelevant options or repeat project context that does not affect the topic.

## User decisions

End with a `User Decision Required` section when work cannot proceed safely or correctly without the user's choice. Treat the following as decision triggers:

- ambiguous requirements or competing interpretations;
- behavior the user has not requested or authorized;
- safety, data-loss, external-side-effect, or materially expanded-scope risk.

State the decision, why it is needed, viable options, and a recommendation. Do not ask for confirmation for routine, reversible, read-only, or already-authorized actions.

## Current-state maintenance

After an explicitly requested implementation or a finalized design that changes recorded state:

- Re-check branch and HEAD; do not copy stale claims forward as verified.
- Move resolved pending topics to Decisions/Implemented with date or commit reference where available.
- Mark implementation only after checking code/assets. Commit message is not evidence.
- Promote stable principles to `FBF_CONTEXT.md`; keep version-specific semantics and unresolved choices in Current State.
- Move superseded reasoning to an ADR/history record if one exists; do not silently erase why a meaningful decision changed.
- Do not overwrite user-owned dirty files. Identify affected behavior as unverified until reviewed.
