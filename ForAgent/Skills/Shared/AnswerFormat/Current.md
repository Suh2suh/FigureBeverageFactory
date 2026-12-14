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

## Visual explanation

When the topic involves flow, topology, state transitions, ownership, branching, ordering, or dependencies, include a compact plain-text diagram, timeline, or other visual representation when it materially improves understanding. Keep it aligned with the established project context and label proposals separately from confirmed behavior.

## Semantic Markdown hierarchy

Use Markdown as semantic structure, not decoration:

- Use **bold** for core conclusions and important terms.
- Use blockquotes for design principles that should remain consistent across future decisions.
- Use inline code for code elements such as classes, methods, fields, enum values, and identifiers.
- In long design answers, do not stack headings without explanation. At the start of each topic, present the key judgment or conclusion first.
- The main conclusions and design principles should remain understandable by scanning only the bold text and blockquotes.
