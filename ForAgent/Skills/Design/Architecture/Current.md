# Active Instructions

version: v001
status: active

Preserve the shared responsibility boundaries: FactoryMaterial carries provenance; ProcessingUnit processes and owns material; LogisticsUnit transports and buffers; ConverterConveyer applies direction; LineController coordinates orders, paths, changeovers, and line-level flow.

Before proposing an API, identify ownership, state transitions, invariants, and the smallest interface that makes the current behavior correct. Keep stable architecture separate from version-specific policy and later-version features.
