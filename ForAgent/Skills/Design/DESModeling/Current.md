# Active Instructions

version: v001
status: active

Start from the production phenomenon the current version must explain. Model only states, constraints, and interactions that can change that result. For V2, consider process time, buffers, blocking, WIP ownership, multi-order overlap, order boundaries, reject/rework, and final drain when relevant.

Keep `IsStarved`, unit completion, order completion, line completion, and order-specific drain distinct. Do not replace a correctness condition with a fixed time delay or introduce a generic tracker without a demonstrated need.
