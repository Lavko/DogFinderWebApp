---
name: forge-implement-task
description: Execute a single DogFinder issue from readiness checks through implementation and PR preparation.
---

# Forge Implement Task

Read the root and affected directory AGENTS.md files, relevant architecture notes and available issue context. Follow the project language and reporting rules.

1. Confirm the repository with git remote -v. Load the task with gh issue view NUMBER --json title,body,state,url,labels and inspect its parent story, acceptance criteria and blockers. Use supplied issue text if offline. Never infer an issue number from a project row.

2. Inspect git status -sb and relevant docs. Preserve other work. Use the existing task branch or create a dedicated branch per AGENTS.md. Outline scope, affected files and checks. Resolve blocking missing requirements before coding.

3. Apply api-contract first for public changes, then backend-feature or frontend-feature as applicable. Implement only this issue. Add regression coverage for fixes. Run affected checks and review staged and unstaged diffs plus new files.

4. Report evidence per criterion and missing checks. Prepare an English PR summary linking the task. Only commit, push, open a PR or update Projects within granted scope. Verify remote results before reporting them. Leave merge and story closure to the owner.
