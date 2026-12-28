<!-- Snapshot carried over from the supplied context archive. The recorded HEAD matches the repository HEAD observed on 2026-12-12, but the working tree has user changes in LineController.cs, two inspector scripts, a material, and two ProjectSettings assets. Claims affected by those files must be checked against the live diff before implementation decisions. -->

> Snapshot provenance: supplied context ZIP; recorded HEAD 5bf3984700b8afb0a4284355ae8f3401985e18c5. The checked-out branch and HEAD matched this snapshot on 2026-12-12. The working tree was dirty at that time, including LineController.cs and two inspector scripts; verify those files before treating their recorded implementation status as current.

# Figure Beverage Factory — Current V2 State

## QA status

QA event logging and the conservative BlowModular source drain gate are implemented. Their validation was limited to static C# compilation; Play Mode QA remains outstanding. The Packager infeed trigger was extended to the guard after a missed-material observation, but this scene change has not been Play Mode validated.

## Conservative Order Gap A

LineController now holds only BlowModular's next-order transition until the prior order has stopped at the source, all required units have completed it, active unit/conveyor WIP is absent, and MES source quantity equals yield + scrap + retained. Downstream units retain progressive changeover. Incomplete packs and pallets use the existing retained-material handling. Optional QA logging records `order-drain-blocked` and `order-drain-unblocked` for the source gate.

The C# static build passed with the unlisted working-tree QA logger explicitly included in a temporary MSBuild override. Unity Play Mode and multi-order drain behavior remain unverified. A quantity mismatch or stranded WIP keeps the source blocked.

## Recent implementation and remaining validation

- Packager and Palletizer now claim and deactivate accepted infeed WIP for the current order, with bounded batch queues and trigger-stay retry. C# build passed. Multi-order Play Mode validation remains outstanding.

- Figure inspection failures now move to the configured discard point and report scrap. The saved scene's Figure-to-Figure rework connection was removed; the original scene was backed up. Play Mode validation remains outstanding.
- Processing units expose order-specific owned WIP; LineController uses order-specific incoming WIP and direct-upstream completion history for changeover. This implementation needs multi-order verification, especially paths that skip and later reuse Figure units.
- Packing and palletizing retain incomplete batches separately in memory. Finished-goods yield is recorded on pallet arrival. Physical retention and accounting require Play Mode verification.
- The five existing per-unit defect rates preserve 0% and 100% endpoints. Their configured scene values are 0%.
- A conservative shared-conveyor boundary, per-unit admission checks, converter-route waits, order reconciliation, and final shutdown have been implemented but are not validated. In a two-order Unity Play Mode test at 5x, each source released 120 bottles; order 0 reconciled to 96 finished and 19 retained, leaving 5 missing. Several bottles were observed on the floor near the merge. The mismatch correctly prevented successful line completion. The speculative upright insertion adjustment did not resolve the loss and was removed. A separate temporary Continuous Dynamic collision test still produced a mismatch of 120 released versus 96 finished and 21 retained. That collision mode was not saved to the project. Physical material loss and all multi-order/defect scenarios still require investigation and QA; V2 is not complete.
- After those tests, five existing side walls on the two affected conveyor sections were raised while preserving their horizontal footprint. A separate scene backup was created; actual effectiveness is unverified because the Unity MCP stopped responding before the next Play Mode test. Final reconciliation was also reordered to check conveyor WIP before reporting a quantity mismatch.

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
- meaningful Reject/Scrap behavior,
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

# Design Topic 1 — Order-specific ChangeOver / WIP Drain

## Already designed (no user decision needed)
- IsStarved is not an Order Drain condition.
- Conveyor Empty is not an Order Drain condition.
- ProductionOrderId is the provenance key.
- ProcessingUnit must not selectively process by OrderId.
- Unit-owned material waiting for downstream release remains WIP even if IsProcessing=false.
- FigureInspector-to-FigureInserter Rework Future Arrival is removed from the V2 direction.

Known issue at last inspection:
`CanCompleteCurrentOrder()` still required `IsStarved()`, so incoming N+1 could block N→N+1 ChangeOver.

## User decisions needed
### A. Exact scope of "Order N is drained for this Unit"

Option 1 — Incoming only
- Pros: simplest.
- Cons: misses Unit-owned N, upstream releasable N, future rework N.

Option 2 — Unit-owned + Incoming
- Pros: captures release-waiting WIP.
- Cons: may still be early if upstream can later release N.

Option 3 — Unit-owned + Incoming + Future-arrival
- Pros: strongest semantics; handles upstream future release.
- Cons: future-arrival query must remain minimal and avoid generic graph/tracker overengineering.

Current recommendation: Option 3, implemented only with minimum ProductionPath/connection/upstream state required by V2. The Figure Rework-specific future-arrival branch is excluded because Figure Inspection Fail is now Reject/Scrap.

### B. Minimum query surface
Decide whether V2 needs concepts similar to:
- ProcessingUnit.HasWipOfOrder(orderId)
- Connection/Conveyor HasWipOfOrder(orderId)
- LineController "can old-order WIP still reach this Unit?"

Names/API are not finalized.
Do not build a generic material-tracking framework.

# Design Topic 2 — Controlled Gap / Route Overtaking / Converter

## Already designed (no user decision needed)
- Conveyor remains running during normal ProcessingUnit ChangeOver.
- Converter remains order-agnostic.
- LineController owns route/order interpretation.
- Fixed timer gap is not correctness.
- N and N+1 may coexist.
- N+1 must not overtake/mix with N at order-sensitive downstream equipment.
- Converter direction transition and ProcessingUnit ChangeOver are different events.
- Source-wide hold is not automatically required.

## User decisions needed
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

Figure → Figure still requires boundary consideration because order-sensitive route/setup transitions remain, but not because of the removed Figure Rework loop.

### C. Future arrival at Converter/Merge
Current-old-WIP absence is not necessarily enough if upstream can still release N.
Reuse Topic 1's drain/reachability semantics instead of inventing a second definition. Figure Rework Future Arrival is excluded under the new V2 direction.

# Design Topic 3 — Defect / Reject / Scrap / Yield

## Already designed (no user decision needed)
- Inspector detects defects; it is not the primary random defect generator.
- Relevant production Units may create defect states; configurable defect-rate experiments are not required for V2.
- Fill/Cap fail = Scrap.
- Label/Code fail = Scrap.
- FigureInspector fail, including NoFigure = Reject/Scrap.
- Physical Reject and MES Scrap accounting are separate implementation concerns.
- Unit processing count != Finished Goods count.

Potential defect examples:
Filler underfill; Capper missing/incorrect cap; FigureInserter missing/incorrect figure; Labeler missing/incorrect label; Coder missing/incorrect code.

## User decisions needed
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

### C. V2 Figure Reject accounting
The Figure Rework loop is removed from the V2 direction. Verify separately whether physical Figure Reject and MES Scrap accounting are connected in the live Repository.

# Design Topic 3-B — V4 Agent-assisted Production Quantity Planning

## Existing direction (Future Scope)
- The purpose of removing Figure Rework is to focus the long-term extension on the closed production-management loop: production → inspection reject → Reject/Scrap/Yield result accumulation → monitoring/analysis → next-order quantity planning → next production.
- V2 establishes the Reject/Scrap DES flow and production-result semantics.
- V3 observes and analyzes Yield/Reject/Scrap.
- V4 experiments with What-if and production planning using accumulated production results.
- Use prior Production Order results such as Yield, Reject, and Scrap to assist the next Order's planned production quantity.
- The goal is to improve the probability of achieving a target Finished Goods quantity.
- V2 must preserve meaningful result data and responsibility boundaries for later use.

## Unresolved V4 research candidates
- Average Scrap Rate vs recent Order window.
- SKU/Recipe-specific statistics.
- Statistical model vs rule/optimization.
- LLM/Agent role and whether it is combined with deterministic logic.
- Offline planning vs runtime quantity changes.

Do not implement an Agent system or generic Production Policy framework in V2.

# Design Topic 4 — Pack / Pallet Order Boundary

## Already designed (no user decision needed)
- Mixed ProductionOrderId input must not silently create a mixed Pack/Pallet.
- Flow correctness should prevent mixing upstream.
- Mixed input should be treated as invariant violation, not normal production strategy.

## User decisions needed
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

## Already designed (no user decision needed)
Unit Production Complete != Order Complete != Line Complete.

Stopping outgoing Conveyor immediately when a Unit reaches its last-order target can strand WIP.
Conveyors should remain available until final drain.

## User decisions needed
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
- Figure Rework Path removal and Figure Reject-to-MES Scrap connection still require live Repository verification.
- Final-order Conveyor stop logic did not represent full line drain.
- Flow Permission/order-boundary mechanism was not present in inspected LineConnection.

Re-check all of these against current HEAD before acting.

# Recommended design dependency
1. Order-specific WIP / Drain
2. Controlled Gap / Order Boundary
3. Defect / Reject / Scrap / Yield
4. Pack / Pallet boundary
5. Final Line Drain / Stop

# V2 final Play Mode scenarios
- Normal → Normal
- Figure → Figure
- Figure → Normal
- Normal → Figure
- Figure Reject/Scrap
- Scrap/Reject
- 3+ consecutive orders

Verify:
- no material loss/bottle fall from line-control policy,
- no order mixing/overtaking,
- no wrong ChangeOver,
- no wrong Converter direction,
- Figure Reject/Scrap works,
- Scrap accounting works,
- ProductionOrderId persists,
- no mixed Pack/Pallet,
- TargetQuantity policy is satisfied,
- final WIP drains,
- no deadlock/infinite wait.

# Immediate next design task
Define exactly:

> What proves that Order N is drained for a specific ProcessingUnit?

Resolve Unit-owned N, incoming N, and upstream releasable N before mechanically replacing `IsStarved()`. Do not add the removed Figure Rework Future Arrival branch.
