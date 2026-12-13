# FBF Code Audit

Use `ForAgent/Skills/Shared/AnswerFormat/Current.md` for user-facing reports. If a finding requires a user decision, end with the prescribed `User Decision Required` section.

1. Read `AGENTS.md`; read `ForAgent/CodeConvention.md` for C# changes or recommendations.
2. Inspect branch, HEAD, and working tree. Preserve existing user changes.
3. Trace actual data/control flow through relevant classes and call sites. Do not infer implementation from names, comments, old logs, or commit messages alone.
4. Separate committed HEAD behavior from uncommitted working-tree behavior when changed files affect a finding.
5. Report verified facts and file/line locations where possible. If a claim depends on Unity scene wiring or Play Mode behavior, say so and inspect relevant assets when available.
6. For audit-only requests, do not modify files. For a requested fix, make the smallest change that respects responsibility boundaries and existing behavior.
7. Do not run tests unless the user asks for testing or verification.

Ask for a decision when requirements are ambiguous, the requested behavior was not specified or authorized, or a change carries safety, data-loss, external-side-effect, or materially expanded-scope risk. Do not ask for confirmation for routine, reversible, read-only, or already-authorized work.
