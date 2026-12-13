# Active Instructions

version: v001
status: active

Before changing scenes, prefabs, or serialized references, inspect the working tree and target asset. Preserve a rollback copy, understand serialized IDs and related scripts, and make the narrowest mutation.

Do not delete scene objects, broadly restructure hierarchy, or rewrite serialized references unless explicitly requested. Inspect the diff for unrelated serialization churn. Distinguish static inspection from Play Mode validation.
