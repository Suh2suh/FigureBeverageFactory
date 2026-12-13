<!-- Snapshot carried over from the supplied context archive. The recorded HEAD matches the repository HEAD observed on 2026-12-12, but the working tree has user changes in LineController.cs, two inspector scripts, a material, and two ProjectSettings assets. Claims affected by those files must be checked against the live diff before implementation decisions. -->

> Snapshot provenance: supplied context ZIP; recorded HEAD 5bf3984700b8afb0a4284355ae8f3401985e18c5. The checked-out branch and HEAD matched this snapshot on 2026-12-12. The working tree was dirty at that time, including LineController.cs and two inspector scripts; verify those files before treating their recorded implementation status as current.

# Figure Beverage Factory — Current V2 State

> Volatile document. Update whenever a design is finalized or implementation materially changes.
> Always re-check current repository HEAD before implementation.

## Repository
Repository: `Suh2suh/FigureBeverageFactory`
V2 branch: `develop/v2`

Last inspected HEAD while this context was prepared:
`5bf3984700b8afb0a4284355ae8f3401985e18c5`

This SHA is historical context, not a permanent pin.

## V2 exit goal
Production flow must be correct enough that V3 Monitoring/Analytics and V4 What-if results can be trusted.

V2 needs:
- correct material flow,
- correct multi-order transitions,
- no order mixing/overtaking at sensitive boundaries,
- meaningful Reject/Rework behavior,
- reliable completion/drain semantics.

## Implemented/established at last inspection
- EquipmentBase / ProcessingUnit / LogisticsUnit hierarchy.
- Conveyor capacity/logistics and ConverterConveyer.
- PackML async transition foundation.
- Unit ProcessTime / ChangeoverTime.
- BOM / Material Master / runtime material setup.
- MESOrderData / ProductionOrderData.
- OrderId / ProductionSequence.
- Figure and Normal ProductionPaths / LineConnections.
- LineController-centered order/route coordination.
- ProcessingOrder / ReservedOrder and staggered per-unit ChangeOver.
- Converter direction command by LineController.
- Conveyor no longer automatically stopped for ordinary ProcessingUnit ChangeOver.
- FactoryMaterial.ProductionOrderId.
- Bottle OrderId assignment.
- Conveyor OrderId WIP query.
- Pack/Pallet homogeneous OrderId validation and provenance propagation.
- Old-order material check before Converter and pending route/start logic.
- Inspectors for filling/cap/figure/label/code state.
- MES Yield/Scrap foundation.

Re-check code because later commits may have changed these.

# Design Topic 1 — Order-specific ChangeOver / Rework Drain

## 이미 설계된 부분 (내 결정이 필요없는 부분)
- IsStarved is not an Order Drain condition.
- Conveyor Empty is not an Order Drain condition.
- ProductionOrderId is the provenance key.
- ProcessingUnit must not selectively process by OrderId.
- Unit-owned material waiting for downstream release remains WIP even if IsProcessing=false.
- Rework must participate in old-order reachability.
- Empty rework Conveyor does not prove no future old-order rework.

Known issue at last inspection:
`CanCompleteCurrentOrder()` still required `IsStarved()`, so incoming N+1 could block N→N+1 ChangeOver.

## 내가 결정해야 하는 부분
### A. "Order N이 이 Unit에서 Drain됐다"의 정확한 범위

Option 1 — Incoming only
- Pros: simplest.
- Cons: misses Unit-owned N, upstream releasable N, future rework N.

Option 2 — Unit-owned + Incoming
- Pros: captures release-waiting WIP.
- Cons: may still be early if upstream can later release N.

Option 3 — Unit-owned + Incoming + Future-arrival
- Pros: strongest semantics; handles rework.
- Cons: future-arrival query must remain minimal and avoid generic graph/tracker overengineering.

Current recommendation: Option 3, implemented only with minimum ProductionPath/connection/upstream state required by V2.

### B. Minimum query surface
Decide whether V2 needs concepts similar to:
- ProcessingUnit.HasWipOfOrder(orderId)
- Connection/Conveyor HasWipOfOrder(orderId)
- LineController "can old-order WIP still reach this Unit?"

Names/API are not finalized.
Do not build a generic material-tracking framework.

# Design Topic 2 — Controlled Gap / Route Overtaking / Converter

## 이미 설계된 부분 (내 결정이 필요없는 부분)
- Conveyor remains running during normal ProcessingUnit ChangeOver.
- Converter remains order-agnostic.
- LineController owns route/order interpretation.
- Fixed timer gap is not correctness.
- N and N+1 may coexist.
- N+1 must not overtake/mix with N at order-sensitive downstream equipment.
- Converter direction transition and ProcessingUnit ChangeOver are different events.
- Source-wide hold is not automatically required.

## 내가 결정해야 하는 부분
### A. Where to hold First N+1

Option 1 — Source Hold
- Pros: simple, conservative, easy correctness.
- Cons: sacrifices upstream parallelism; weakens Flying Batch Change behavior; hides useful buffer/blocking phenomena.

Option 2 — Merge/Connection Flow Permission
- N old branch open, N+1 branch closed until safe.
- N+1 can be produced/buffered upstream.
- Pros: preserves parallelism and passive ProcessingUnit model; useful DES behavior.
- Cons: merge-only does not automatically solve same-route transitions.

Option 3 — General moving/order-sensitive boundary
- Pros: can cover same-route/divergent-route cases.
- Cons: highest overengineering risk.

Current recommendation: start from Option 2 and add only the minimum boundary required for same-route cases. Do not build a universal gap framework in V2.

### B. Same-route transition
Explicitly solve:
- Normal → Normal
- Figure → Figure

Figure → Figure is sensitive because N rework can return after N+1 begins moving.

### C. Future arrival at Converter/Merge
Current-old-WIP absence is not necessarily enough if upstream can still release N.
Reuse Topic 1's drain/reachability semantics instead of inventing a second definition.

# Design Topic 3 — Defect / Reject / Rework / Yield

## 이미 설계된 부분 (내 결정이 필요없는 부분)
- Inspector detects defects; it is not the primary random defect generator.
- Relevant production Units create defect states probabilistically.
- Defect rate is configurable per relevant Unit.
- Fill/Cap fail = Scrap.
- Label/Code fail = Scrap.
- Figure loop fail = Rework, not Scrap.
- Rework retains ProductionOrderId.
- Unit processing count != Finished Goods count.

Potential defect examples:
Filler underfill; Capper missing/incorrect cap; FigureInserter missing/incorrect figure; Labeler missing/incorrect label; Coder missing/incorrect code.

## 내가 결정해야 하는 부분
### A. TargetQuantity meaning

Option 1 — source/input target
Target 1000 → source makes 1000 → Scrap 20 → FG 980.
- Pros: simple.
- Cons: production-order quantity does not represent delivered good output.

Option 2 — good-output target
Target 1000 good → source may make 1027 → Scrap 27 → FG 1000.
- Pros: useful order semantics; defect affects throughput/input; good DES/KPI behavior.
- Cons: requires replenishment policy; existing ProcessedQuantity>=Target cannot be universal stop condition.

Current recommendation: Option 2.

### B. Who controls Scrap replenishment?
Candidates:
- MES
- LineController
- Source Unit

Constraints:
- MES owns target/status semantics.
- LineController owns line/order coordination.
- ProcessingUnit should not become production planning.

Requires user decision.

### C. Rework accounting
Define:
- Rework != Scrap.
- Reprocessing increases Unit workload/count.
- Reprocessing does not increase final order target.
- Determine how unit ProcessedQuantity participates in ChangeOver when one entity can be processed multiple times.

# Design Topic 4 — Pack / Pallet Order Boundary

## 이미 설계된 부분 (내 결정이 필요없는 부분)
- Mixed ProductionOrderId input must not silently create a mixed Pack/Pallet.
- Flow correctness should prevent mixing upstream.
- Mixed input should be treated as invariant violation, not normal production strategy.

## 내가 결정해야 하는 부분
### A. Partial final Pack/Pallet

Option 1 — allow partial packaging
- Pros: arbitrary order quantity.
- Cons: more packaging semantics/edge cases.

Option 2 — disallow partial packaging in V2 and validate target against packaging multiples
- Pros: simple; avoids modeling a non-core phenomenon.
- Cons: constrains MES quantities.

Current recommendation: Option 2.
Exact validation point depends on final TargetQuantity semantics.

# Design Topic 5 — Final Order Line Drain

## 이미 설계된 부분 (내 결정이 필요없는 부분)
Unit Production Complete != Order Complete != Line Complete.

Stopping outgoing Conveyor immediately when a Unit reaches its last-order target can strand WIP.
Conveyors should remain available until final drain.

## 내가 결정해야 하는 부분
### A. Line Complete condition

Option 1 — all Units/Conveyors empty
- Pros: conservative.
- Cons: broad global state query.

Option 2 — final Finished Goods target reached
- Pros: simple.
- Cons: may leave internal/rework WIP.

Option 3 — final good-output target reached + last-order WIP fully drained/no future arrival
- Pros: strongest semantics; reuses Topic 1.
- Cons: depends on Topic 1.

Current recommendation: Option 3.

### B. Conveyor shutdown order
After Line Complete, determine whether all route Conveyors stop together or a downstream→upstream sequence is needed.
Inspect actual Conveyor/scene behavior during implementation; do not decide from intuition alone.

# Known implementation gaps at last inspection
- `CanCompleteCurrentOrder()` still used `IsStarved()`.
- Relevant production Units did not yet have independent probabilistic defect generation.
- Fill/Cap and Label/Code discard paths were not consistently connected to MES Scrap.
- Source/unit target logic could stop after TargetQuantity processing even if Scrap reduced final good output.
- Rework processing vs unit target/changeover semantics were not finalized.
- Final-order Conveyor stop logic did not represent full line drain.
- Flow Permission/order-boundary mechanism was not present in inspected LineConnection.

Re-check all of these against current HEAD before acting.

# Recommended design dependency
1. Order-specific WIP / Drain
2. Controlled Gap / Order Boundary
3. Defect / Reject / Rework / Yield
4. Pack / Pallet boundary
5. Final Line Drain / Stop

# V2 final Play Mode scenarios
- Normal → Normal
- Figure → Figure
- Figure → Normal
- Normal → Figure
- Figure Rework
- Scrap/Reject
- 3+ consecutive orders

Verify:
- no material loss/bottle fall from line-control policy,
- no order mixing/overtaking,
- no wrong ChangeOver,
- no wrong Converter direction,
- Rework works,
- Scrap accounting works,
- ProductionOrderId persists,
- no mixed Pack/Pallet,
- TargetQuantity policy is satisfied,
- final WIP drains,
- no deadlock/infinite wait.

# Immediate next design task
Define exactly:

> What proves that Order N is drained for a specific ProcessingUnit?

Resolve Unit-owned N, incoming N, upstream releasable N, and future Rework N before mechanically replacing `IsStarved()`.
