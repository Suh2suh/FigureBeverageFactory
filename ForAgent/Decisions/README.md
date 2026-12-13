# FBF Decision Records

Use this folder for durable records of decisions whose reasoning would be costly to reconstruct or whose reversal would change architecture or production semantics. Keep ordinary progress notes in Capacities.

## What goes where

- `FBF_CONTEXT.md`: stable concepts and accepted invariants that apply beyond one open implementation task.
- `FBF_CURRENT_STATE.md`: current version status, unresolved decisions, and the active implementation/design queue.
- `Decisions/`: concise rationale for consequential decisions, including alternatives considered and conditions that could justify revisiting them.
- Capacities: chronological work and discussion history; never the source of current truth.

## When a decision is made

1. Update the relevant pending item in `FBF_CURRENT_STATE.md` to show its outcome and implementation status separately.
2. Add a record here only if the decision is durable, cross-cutting, or likely to be revisited. Avoid duplicating the whole current-state document.
3. Promote generally applicable principles to `FBF_CONTEXT.md` only after they prove stable.
4. Keep superseded records and mark them superseded with a link to the replacement; do not rewrite history as if the earlier decision never existed.
5. Record date and commit when known. If the implementation has not been checked in code, label it as a design decision, not an implemented behavior.

Suggested record: `YYYY-MM-DD-short-topic.md` with sections `Context`, `Decision`, `Alternatives`, `Consequences`, and `Revisit when`.
