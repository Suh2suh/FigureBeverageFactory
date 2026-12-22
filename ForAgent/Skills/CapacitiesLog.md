# FBF Capacities Daily Work Log

## Purpose and sources

Create a daily decision and work history, not a source of truth for current architecture. Use today's conversation, repository and code inspected today, research performed today, and changes and verification actually performed today. Include earlier work only when explicitly requested. Distinguish the current repository from discussed state.

## Attribution and status

In the user's reasons section, record only concerns, questions, hypotheses, alternatives, intentions, and choices actually expressed by the user. Do not attribute agent proposals, inferred motives, rejected recommendations, or invented reasoning to the user. Leave gaps unfilled.

Distinguish discussion, accepted decision, implementation, and successful verification. Inspect the repository before claiming implementation. Never present an undecided proposal as accepted, or an unrun check as passed. Code and current project context take precedence over historical logs.

## Output structure

Write the actual log in Korean, using the user's established Korean equivalents of these headings. Use a date title and these sections in order:

```text
# YYYY.MM.DD — Work done
## ① Summary of today's work
## ② For each task — why I considered it
## ③ How external sources or real systems changed the decision
## ④ Final decisions and implementation
## ⑤ Next steps
```

Omit section ③ if no external evidence changed a decision. Do not add extra top-level sections unless the user explicitly requests a different format. Do not apply the shared conversational bracket hierarchy or identifiers. Use `###` for topics and `####` or bold labels for subtopics; use bold for important concepts, inline code for code identifiers, bullets for lists, ordered lists for dependent next steps, blockquotes for key principles, and `---` for major divisions where useful.

## Section guidance

1. Summarize the day's main work without detailed reasoning.
2. Organize by topic, focusing on the user's actual motivation: problem, question, and options considered where evidenced.
3. Only when external evidence changed a judgment, explain the source or system, previous view, findings, and resulting change. Do not present an FBF proposal as a confirmed Krones implementation.
4. Separate decisions, implementation, and verification. Describe each only to the extent supported by evidence.
5. List concrete next steps directly connected to this work, not a generic long-term roadmap.

Write top-down: conclusion, necessary evidence, then detail. Preserve enough reasoning to reconstruct why the decision was made without inventing it.

## Final check

Check date and scope, attribution, decision versus implementation versus verification, external evidence, accurate repository claims, heading hierarchy, restrained emphasis, inline code, and actionable next steps. The log should reconstruct why, what was checked, what was decided and implemented, and what comes next.
