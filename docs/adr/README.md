# Architecture decision records

## Authority and purpose

The approved product and architecture baseline is [decision register D001–D145](../decision-register.md), including D142 TECH-01–TECH-12. Existing [high-level](../high-level-design.md) and [low-level designs](../low-level-design.md) explain its approved boundaries. This index is for future implementation-level trade-offs that are not already decided. An ADR does not supersede an approved decision.

No implementation ADRs have been recorded yet. Do not create one simply to restate an approved decision or to imply that an unresolved proposal is accepted.

## When to add an ADR

Record a concise ADR when a material implementation choice has lasting consequences, multiple reasonable options, or affects module boundaries, data migration, API compatibility, security/privacy, reliability, cost, or developer workflow. Routine implementation details belong in code review and directly related documentation.

Each ADR should state:

1. **Title and status:** Proposed, Accepted, Rejected, or Superseded.
2. **Context:** The concrete problem and constraints.
3. **Decision:** One clear outcome; distinguish a proposal from an approved choice.
4. **Alternatives:** The credible options considered and why they were not selected.
5. **Consequences:** Benefits, costs, risks, migration and operational effects.
6. **Traceability:** Relevant FR/NFR, approved D/TECH IDs, task ID, and validation evidence.
7. **Approval:** Who approved a material change and where the approval is recorded.

Use sequential identifiers for ADR files only when the first implementation ADR is needed (for example `ADR-001-short-title.md`). Do not renumber or duplicate the D001–D145 decision register.

## Approval and change control

- Mark unapproved choices **Proposed**. A proposal is not permission to implement, provision resources, spend money, or change the approved baseline.
- If an implementation choice appears to conflict with an approved decision, stop and identify the conflict. Do not resolve it by editing this index or an ADR.
- Changes to approved requirements, architecture, security, cost or privacy decisions require the owner's explicit approval and an update to the authoritative decision/design records as authorized.
- Link code and tests back to the accepted ADR when it materially affects implementation. Supersede an ADR by linking a new one; do not erase decision history.

## Index

| Record | Status | Scope |
|---|---|---|
| [Approved decision register](../decision-register.md) | Approved baseline | Product/business decisions D001–D145, including D142 technical package |
| Implementation ADRs | None yet | Create only when an approved implementation task identifies a material unresolved technical choice |
