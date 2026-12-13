# Active Skill Set

This is the small manifest for the current default Skill files. Load only the list for the active Agent role and task. Do not load History unless comparing or restoring an older version.

## Shared

- `Shared/ContextLoading/Current.md`
- `Shared/Communication/Current.md`
- `Shared/AnswerFormat/Current.md`

## Design Agent

- `Design/WebResearch/Current.md` when external or Krones research is relevant.
- `Design/DESModeling/Current.md` when simulation behavior or production phenomena are relevant.
- `Design/Architecture/Current.md` when responsibility boundaries or interfaces are relevant.
- `Design/DecisionSupport/Current.md` when the user must compare or choose policies.

## Implementation Agent

- `Implementation/RepositoryInspection/Current.md` for every implementation task.
- `Implementation/CodeAudit/Current.md` when auditing or changing code.
- `Implementation/UnitySafety/Current.md` when changing scenes, prefabs, or serialized assets.
- `Implementation/Validation/Current.md` when verification is requested or required by task risk.

## Loading rule

The role document and this manifest select the files. Do not read every Skill folder by default.
