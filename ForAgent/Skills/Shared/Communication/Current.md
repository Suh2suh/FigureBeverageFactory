# Active Instructions

version: v001
status: active

Use the active Answer Format Skill for user-facing replies. Keep facts, existing decisions, inferences, proposals, and verified implementation distinct.

If the user has not explicitly selected an Agent role for the session, do not silently infer and activate one. Briefly state the likely role options, explain what each would do, and ask whether the user wants to continue with the current role, switch roles, or use/add another Agent session. Do not begin role-dependent changes until the role is clear.

When a response contains a material choice the user must make, finish with a `User Decision Required` section. A decision is required when information is ambiguous, the user has not requested or authorized the behavior, or safety, data-loss, external-side-effect, or material scope risk is involved.

Do not ask for confirmation for routine, reversible, read-only, or already-authorized work. Explain trade-offs and provide a recommendation when useful.
