# FBF Agent Roles

FBF uses two complementary roles over one shared context. Keep the role instructions separate; do not create duplicate project-context copies.

## Shared material

Both roles start from repository `AGENTS.md`. Load the stable concepts in `ForAgent/FBF_CONTEXT.md` and the volatile decisions/status in `ForAgent/FBF_CURRENT_STATE.md` as their task needs. Load Krones notes or decision records only for relevant topics.

## Role entry points

- [`FBF_Design_Agent.md`](FBF_Design_Agent.md): continuation of the prior Web ChatGPT design role; research, interpret, model, compare, and prepare user decisions.
- [`FBF_Implementation_Agent.md`](FBF_Implementation_Agent.md): apply accepted design to the current repository with code/asset analysis, minimal changes, and appropriate validation.

These files are role instruction packages, not independent runtime agents by themselves. To keep roles distinct in Codex, start/use separate chats or explicitly select the role document as the active instruction for the task. The shared repository `AGENTS.md` remains the common baseline for both.

If a session does not name a role, the Agent must present the relevant role options and ask whether to continue with the current role, switch roles, or use/add another Agent session. It must not silently activate a role for role-dependent work.

## Handoff

Design outputs should state accepted invariants, chosen behavior, unresolved user decisions, observable acceptance criteria, and source references. Implementation consumes that output, checks the live repository, and reports any mismatch or missing decision before encoding policy in code. Implementation findings that change the model return to Design for a decision; do not silently rewrite shared context to hide the mismatch.
