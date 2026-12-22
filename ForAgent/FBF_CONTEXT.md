# Figure Beverage Factory — Stable Project Context

This document contains concepts expected to change slowly. For current implementation and open design work, see [`FBF_CURRENT_STATE.md`](FBF_CURRENT_STATE.md). Krones-specific notes are loaded separately from [`References/Krones.md`](References/Krones.md).

## Purpose and roadmap

Figure Beverage Factory (FBF) is a Unity manufacturing simulation / digital-twin portfolio project. The project demonstrates a small factory that progressively supports:

`MODEL → SIMULATE → OBSERVE → ANALYZE/TEST → AUTOMATE → CONNECT/TWIN → OPTIMIZE`

The roadmap is a learning sequence, not a fixed contract:

- V1 — Factory Model / operational production flow.
- V2 — DES / process time, buffers, queues, and trustworthy production flow.
- V3 — Monitoring & Analytics: explain what is happening.
- V4 — Bottleneck / What-if: explain why results changed and compare scenarios.
- V5 — Robotics / Material Flow: deepen equipment and intralogistics behavior.
- V6 — Virtual PLC / Industrial Communication / Virtual Commissioning.
- V7 — Optimization: scheduling, routing, and resource allocation.

Scope and order may change as implementation reveals better questions. Current hardware construction is outside scope; V6 is software-based control integration.

## Modeling philosophy

- Do not reproduce a real factory 1:1. Model only the real states, constraints, and interactions that affect the question the current simulation must answer.
- Data models may account for future extension, while interfaces and implementations stay within the current version's needs.
- Increase resolution only when needed: `Unit → Parts → Sensor/Actuator → PLC/Controller`.
- Before adding detail, ask whether it changes a production phenomenon or result that the current version needs to observe.
- Avoid premature generic frameworks. The real system is a reference for meaning, not a mandate to copy all its complexity.

## Factory and equipment concepts

The intended line flow is:

`Raw Material → Blow Moulder → Filling → Capping → Fill/Cap Inspection → Bottle Buffer → Figure or Bypass path → Merge → Labeling → Coding → Label/Code Inspection → Packaging → Pack Buffer → Palletizing → Stretching → Finished Goods`.

The Figure insertion/vision/rework processes are fictional FBF processes. The primary equipment responsibility split is:

- `EquipmentBase`: common identity and equipment/PackML state and commands.
- `ProcessingUnit`: processing time, changeover, setup, processing, and material ownership.
- `LogisticsUnit` / conveyor: transport, buffering, capacity, and blocking.
- `ConverterConveyer`: physical direction application.
- `LineController`: production-order and route coordination, changeover sequencing, and line-level boundary decisions.

Keep Equipment state separate from material processing state. PackML is an operational-state reference, not a replacement for process conditions. `Execute` can include processing, starving, or blocking. Product reject is not an equipment fault. The approximate changeover sequence is `Execute N → Stopping → Stopped → Setup/Changeover → Starting → Execute N+1`; existing transitions use asynchronous UniTask and guards.

`ProcessTime` represents an equivalent simulation interval informed by machine throughput relationships, not necessarily literal dwell time. `ChangeoverTime` is separate and may be compressed. Processing lifecycle is `Acquire → Processing → Complete → Release`; a completed item still owned by a unit and waiting for release is WIP.

## Orders, paths, and material provenance

- External order input is `MESOrderData`; runtime order data is `ProductionOrderData`.
- `OrderId` identifies an order; `ProductionSequence` gives execution order.
- `ProcessingOrder` means the order currently assigned for processing; `ReservedOrder` is the next order reserved for changeover. Per-unit changes may be staggered.
- Units do not independently advance production orders. `LineController` coordinates them, and different units may process different orders at the same time.
- BOM / Material Master data determines order-specific setup. `OrderMaterialSetup` maps BOM data to runtime unit setup. Figure material determines Figure versus Normal/Bypass routing.
- `ProductionPath` is an ordered sequence of `LineConnection`s. Connections describe previous unit, conveyors, converter direction settings, next unit, and connection type. Reject/rework connections have distinct semantics from normal traversal.
- `FactoryMaterial.ProductionOrderId` is DES provenance: which production order the material lineage belongs to. Preserve it through Bottle → Pack → Pallet. A mixed-order group must never silently inherit an arbitrary order ID.
- WIP includes material introduced into production and not yet Finished Goods. Unit ownership and `IsProcessing` are different; order-specific WIP uses provenance.

## Multi-order and order-boundary invariants

Orders may overlap: an old order can remain downstream while a new order starts upstream and units change over at different times. A full-line drain between every order is not inherently required. The correctness risks are overtaking, mixing, wrong route/setup, lost old-order WIP, or a collapsed boundary at an order-sensitive downstream process.

Do not stop a conveyor just because a ProcessingUnit changes order. Past stop-on-changeover behavior caused accumulation, material loss/falls, and downstream quantity errors; allow WIP to drain/buffer and let capacity/blocking propagate naturally. A conveyor may stop for line stop, fault, emergency, jam, maintenance/interlock, explicit flow control, or final shutdown after drain.

`IsStarved` and order-specific drain are different. An order-specific drain must consider material owned by a unit, material on incoming connections, and upstream material that can still be released. The previous Figure Rework loop is being removed from the V2 direction, so FigureInspector-to-FigureInserter future rework arrival is not part of the new V2 drain condition.

At an order-sensitive downstream process, N+1 must not overtake or mix with remaining N. Fixed time gaps are not a robust correctness condition when buffer, blocking, or rework conditions vary. Any Flow/Transfer Permission abstraction is an FBF design proposal, not a verified Krones mechanism. Same-route transitions require separate consideration. Do not turn this into a universal boundary framework without a V2 need.

## Quality and packaging concepts

Intended V2 defect semantics: Fill/Cap fail → Scrap; Label/Code fail → Scrap; FigureInspector fail, including `NoFigure`, → Reject/Scrap. Inspectors detect defects; relevant production units may create defect states, but configurable defect-rate and replenishment experiments are not required V2 scope. Physical Reject and MES Scrap accounting are separate implementation concerns and must be verified independently. Unit processed count is not the same as Finished Goods count.

The reason for removing the Figure Rework loop is not merely to reduce implementation or Multi-Order complexity. FBF's longer-term production-management direction is to treat Figure Inspection Fail as Reject/Scrap, accumulate meaningful `Reject` / `Scrap` / `Yield` results, observe and analyze those results, and use them before a later Production Order to support a revised production-quantity plan. The version progression is: V2 establishes Reject/Scrap DES flow and result semantics; V3 observes and analyzes Yield/Reject/Scrap; V4 experiments with What-if and production planning based on accumulated results. V4 may extend production planning with an Agent-assisted quantity-planning experiment: use prior `Yield`, `Reject`, and `Scrap` results to recommend the next `ProductionOrder` quantity needed to achieve a target Finished Goods quantity. The algorithm, statistics window, SKU grouping, rule/model choice, runtime timing, and Agent/optimization composition are intentionally unresolved V4 research candidates. V2 must preserve meaningful result data and responsibility boundaries without implementing a generic Production Policy framework.

Packs and pallets should preserve homogeneous `ProductionOrderId`. Mixed-order input is an invariant violation, not a normal production strategy. Partial packaging policy and exact target-quantity / scrap-replenishment semantics remain version-specific decisions; see Current State.

## Operational boundaries

Unit production complete, order complete, and line complete are distinct conditions. Stopping an outgoing conveyor as soon as a unit meets a target can strand WIP. Final line completion must account for final good output and last-order WIP/future arrivals; shutdown sequencing should be grounded in actual conveyor/scene behavior.

V2 establishes trustworthy material flow, order transitions, reject/rework, and completion/drain semantics. V3 observes factory status; V4 compares causes and scenarios. Do not use future monitoring or optimization as a substitute for V2 correctness.
