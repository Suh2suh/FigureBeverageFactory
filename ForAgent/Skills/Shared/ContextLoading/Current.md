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

Reuse documents already read in the same session when they have not changed. Re-read after context compaction, after a document changes, or when current repository state may invalidate the earlier reading. Do not treat a file's presence in the project root as free memory.
