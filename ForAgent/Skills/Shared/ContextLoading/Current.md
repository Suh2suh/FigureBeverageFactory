# Active Instructions

version: v001
status: active

Read the smallest set of project documents that can answer the current task.

- Every session: repository `AGENTS.md` and the active role document.
- Design work: relevant sections of `FBF_CONTEXT.md` and `FBF_CURRENT_STATE.md`.
- Implementation work: relevant code first, then the relevant Context/Current State sections.
- External reference: `References/Krones.md` only when Krones or real-line behavior matters.
- History: only when reconstructing why a decision changed.
- C# change: `CodeConvention.md` before editing.
- Unity serialized asset change: the Unity safety Skill before mutation.
- Production-flow questions: use the graph snapshot in `ForAgent/Data/Path/ProductionPaths.md`. Read its `SOURCE` and `READ_GUIDE` when needed to interpret provenance or notation, then only the relevant `NORMAL` or `FIGURE` chapter; read both routes only when the task requires both. The Unity Inspector generates this file. Treat it as a navigation aid, not authoritative scene state: unsaved or subsequent Scene changes may be absent, and indexed hierarchy paths can change when the hierarchy changes. If the file is missing, outdated, or exact current object identity or connections matter, inspect the live Scene and ask for or perform an authorized snapshot update as appropriate.
- For the production-flow questions above, the main agent must read the relevant path chapter directly; do not delegate that read to a subagent.

Reuse documents already read in the same session when they have not changed. Re-read after context compaction, after a document changes, or when current repository state may invalidate the earlier reading. Do not treat a file's presence in the project root as free memory.
