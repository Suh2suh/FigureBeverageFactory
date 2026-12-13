# Krones Reference Notes

Load this document only for design or research involving real beverage-line operation, line coordination, conveyors, controlled gaps, or claims about Krones. It records operational meanings, not a reverse-engineered implementation.

## Reference policy

- Krones is FBF's primary industry reference for beverage production lines and equipment.
- Use official Krones material to verify claims when the exact claim matters; cite the specific source in research answers and record when evidence changes a design judgment.
- Krones' non-public PLC, tracking, or coordination algorithms are unknown. Never assert that an FBF proposal reproduces them.
- Carry into FBF only the real-system meaning that affects the current DES question.
- Figure insertion, Figure vision, and automatic Figure rework are fictional FBF processes.

## Operational concepts represented in the project context

- **Line Management:** production routes, SKU/BOM, involved machines/components, routing, parameterization/changeover, material requests, order progress, and coordinated line operation.
- **SynCo / container conveyors:** transport, distribution, routing, buffering/back-up, capacity-sensitive coordination, signal exchange, and dynamic-speed concepts.
- **LineXpress / Flying Batch Change:** a line need not always empty completely between orders. Old-order material may remain downstream while the next order starts upstream. Controlled gaps/boundaries and coordinated machine transitions prevent mixing. Last bottle/product/preform/cap boundary concepts are relevant at the operational level.
- **Controlled gap:** treat as a production-boundary problem under route-length, buffer, blocking, and rework variability. A fixed timer alone is not robust correctness.

These are reference-level meanings collected from official Krones material in prior research. Re-verify exact wording and current product details before presenting them as sourced facts. The proposed FBF `Flow Permission` / `Transfer Permission` is an abstraction under consideration; it is not a confirmed Krones internal mechanism.
