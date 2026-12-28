# FBF Shared Agent Context

Think, plan, and execute tool calls in English; provide final user-facing responses in Korean unless the user requests otherwise. Write agent-facing Markdown instructions in English. Preserve exact identifiers, paths, and explicitly required output labels even when they contain Korean; describe such labels using Unicode code points when necessary.

This file contains rules common to both FBF roles. It is not a third, general-purpose agent. For role-specific behavior, load one role document:

- Design and product reasoning: `ForAgent/Agents/FBF_Design_Agent.md`
- Repository implementation: `ForAgent/Agents/FBF_Implementation_Agent.md`

For the shared response format, use `ForAgent/Skills/Shared/AnswerFormat/Current.md`. Load it when communicating with the user; do not load its History unless comparing or restoring an older format.

Use `ForAgent/Skills/Active.md` as the role-aware Skill manifest. Load only the listed current Skill files relevant to the task; do not scan every Skill folder or its History by default.

Before role-dependent work, every Design or Implementation Agent, including delegated agents, must first read `ForAgent/Skills/Shared/ContextLoading/Current.md` and follow its loading rules. When delegating, include this first-read instruction and the applicable role in the task message; do not assume conversation history or instructions are inherited.

When the user has not explicitly selected a role, do not silently choose Design Agent or Implementation Agent. Explain the applicable role options and ask whether to use the current role, switch roles, or add/use another Agent session before starting role-dependent work.

## Shared source of truth

When sources disagree, use this order:

1. The user's current explicit instruction.
2. Current repository code/assets for implementation facts. Inspect the requested branch and relevant working-tree changes.
3. This file for common FBF invariants.
4. `ForAgent/FBF_CURRENT_STATE.md` for latest recorded status and open decisions.
5. `ForAgent/FBF_CONTEXT.md` for stable project and domain concepts.
6. `ForAgent/References/` for scoped external/reference notes.
7. Capacities and daily logs for history only.

Commit messages and historical logs are not implementation truth. Keep proposal, accepted decision, and verified implementation distinct. Preserve user-owned dirty changes.

## Shared project principles

FBF is a Unity beverage-factory simulation / digital-twin portfolio project. Its learning roadmap is V1 Factory Model → V2 DES / Production Simulation → V3 Monitoring & Analytics → V4 Bottleneck / What-if → V5 Robotics / Material Flow → V6 Virtual PLC / Industrial Communication / Virtual Commissioning → V7 Optimization. Scope may evolve as the project raises new questions.

> Consider future extensibility in the data model, build interfaces only as needed now, and implement only the goals of the current version.

> Model detail is determined by the questions being answered, not by the complexity of reality.

Model only real-world states, constraints, and interactions that affect the current simulation question. Increase detail as needed: Unit → Parts → Sensor/Actuator → PLC/Controller. Avoid generic frameworks without a demonstrated need.

Krones is a primary real-world reference, not a specification to clone. Preserve operational meaning that affects DES; do not claim knowledge of unpublished implementation. Load `ForAgent/References/Krones.md` for related questions. Figure insertion, Figure vision, and automatic Figure rework are fictional FBF processes.

## Shared architecture invariants

- `FactoryMaterial` carries `ProductionOrderId` provenance; it does not choose routes or interpret production policy.
- `ProcessingUnit` owns processing, setup, timing, and material responsibilities; it does not decide line-level order routing or selectively process by order ID.
- `LogisticsUnit` / conveyor handles transport, buffering, capacity, and blocking; it does not advance production orders.
- `ConverterConveyer` applies direction and remains order-agnostic.
- `LineController` coordinates orders, routes, changeovers, converter direction, order-specific WIP, and line-level flow.
- PackML state differs from process condition. WIP ownership differs from active processing. Finished-but-not-released material remains WIP.
- `IsStarved()` is not an order-drain test. Multiple orders may coexist; correctness means preserving boundaries, setup, route, and material, not draining the whole line between every order.
- Ordinary ProcessingUnit changeover must not automatically stop its outgoing conveyor. Do not use a fixed timer as order-boundary correctness.
- Fill/Cap and Label/Code failure semantics are scrap; Figure-loop failure is rework. An empty rework conveyor does not prove old-order rework cannot arrive later.
- Do not add generic graph/pathfinding, event bus, material tracker, PLC framework, universal gap controller, or boundary-token framework without a demonstrated current-version need.

## Shared history policy

Capacities is work/decision history, not current architecture truth. For a requested daily log, follow `ForAgent/Skills/CapacitiesLog.md`; attribute motivations only when the user expressed them. Durable decision-record guidance is in `ForAgent/Decisions/README.md`.

Commits require explicit user request. If requested, title format is `feature_<Scope> - <Summary>` and the description includes `[DESC]`, the bracketed Korean label U+C758 U+B3C4, and the bracketed Korean label U+AE30 U+B2A5.
