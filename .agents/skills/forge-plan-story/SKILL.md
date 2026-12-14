---
name: forge-plan-story
description: Plan a DogFinder story or refine a GitHub backlog before coding.
---

# Forge Plan Story

Read the root and affected directory AGENTS.md files, relevant architecture notes and available issue context. Follow the project language and reporting rules.

1. Read the story, parent epic, linked tasks, blockers and relevant architecture. Use gh issue view NUMBER for repository issues. Distinguish project drafts from issues. If offline, use supplied text and mark unverified dependencies.

2. Number the original acceptance criteria. Separate unanswered product decisions from implementation details. For tracking, clarify what latest means when fixes arrive late, tie or never arrive.

3. Map each criterion to independently reviewable tasks. Reuse existing issues. Put OpenAPI before dependent implementations, allow UI mocks after contract agreement and schedule integrated verification last. Include tests with each behavior.

4. Return an English task table with scope, exclusions, dependencies, criterion IDs and observable checks. Check for cycles and uncovered criteria. Identify the first unblocked task. Publish only when requested.
