---
name: forge-verify-story
description: Validate a completed DogFinder story across UI, API and persistence using evidence from the integrated build.
---

# Forge Verify Story

Read the root and affected directory AGENTS.md files, relevant architecture notes and available issue context. Follow the project language and reporting rules.

1. Read the story and linked tasks. Record the tested revision and environment. Map every acceptance criterion to an observable result. Identify missing integrations independently of task status.

2. Inspect e2e instructions and existing Playwright configuration. Use isolated synthetic accounts and fixtures. Exercise the real UI and API together. For location stories cover no fix, fresh fix, delayed duplicate, refresh and a second owner where applicable.

3. Run targeted Playwright tests via the repository runner. Distinguish mock results from integrated evidence. Record sanitized failure steps and clean up only your fixtures.

4. Return a criterion table with expected result, observed result, evidence and Pass, Fail or Blocked. Mark the story verified only when all criteria pass. Draft follow-up defects without changing GitHub state.
