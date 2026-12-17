---
name: poker-complete-task
description: Revalidate a Poker AI backlog task against its acceptance criteria and update status only when all required evidence passes. Use for Revalidate FND-02 or Complete FND-02; never infer missing evidence.
---

Follow [AGENTS.md](../../../AGENTS.md) and the shared
[development workflow](../../../docs/workflows/development-workflow.md).

1. Resolve the task ID and load its full backlog card, dependencies, AC/TC criteria,
   progress and relevant approved design.
2. Re-run available acceptance-critical checks and inspect recorded external/CI evidence.
3. Report each criterion as verified, failed or outstanding, with exact evidence.
4. Update backlog/progress to Complete only when every required criterion has verified
   evidence and prerequisites are satisfied. Otherwise retain In progress and describe
   the missing evidence.

Do not modify application code unless separately requested and approved. Do not start
another task or commit, push or deploy.
