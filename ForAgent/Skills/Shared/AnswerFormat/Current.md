# Active Answer Format

version: v001
status: active

## Hierarchy

Use this order when the answer has multiple related contexts:

```text
[number] → <uppercase letter> → (lowercase letter) → [roman numeral]
```

Example:

```markdown
# **[1. Main context]**

## **<A. Sub-context>**

### **(a. Detail)**

#### **[i. Specific item]**
```

## Short references

Show the full label on first mention. Later references may use only the identifier:

```text
1
1-A
1-A-a
1-A-a-i
```

Use four spaces per nested list level. Keep headings at the left margin so Markdown does not interpret them as code blocks.

## Decision-needed section

When a response contains a choice that the user must make, add a final section:

```markdown
# **[N. User Decision Required]**

## **<A. Decision point>**

### **(a. Why a decision is needed)**

- Ambiguous information
- A requirement the user has not specified
- A safety, data-loss, external-side-effect, or scope risk

### **(b. Options)**

- Option A: ...
- Option B: ...

### **(c. Recommendation)**

- Recommended option and reason
```

Add this section only when a decision materially affects the work. Do not ask for confirmation for routine, reversible, read-only, or already-authorized actions.

## Concision

Use only the levels needed by the answer. A short answer may use one top-level section and one sub-section. Do not create headings merely to satisfy the template.
