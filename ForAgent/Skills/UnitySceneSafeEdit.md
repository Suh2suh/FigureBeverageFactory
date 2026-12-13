# Safe Unity Scene and Prefab Editing

Use this before editing scenes, prefabs, or serialized Unity references.

1. Read `AGENTS.md` and inspect `git status --short` before mutation. Identify user-owned dirty changes and do not overwrite them.
2. Read the target asset and related scripts/references before editing. Understand serialized object IDs and requested scope.
3. Preserve a rollback copy of the exact target asset before mutation. Do not broadly change hierarchy, delete objects, restructure prefabs, or rewrite serialized references unless explicitly requested.
4. Make the narrowest edit and inspect the resulting diff for unrelated serialization churn or broken references.
5. Do not claim validation in Unity unless the asset was actually opened/checked there. Do not run tests unless requested.
