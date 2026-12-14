---
name: forge-review
description: Review a DogFinder PR, branch or working tree for actionable defects without editing files.
---

# Forge Review

Read the root and affected directory AGENTS.md files, relevant architecture notes and available issue context. Follow the project language and reporting rules.

1. Identify the requested comparison. For a PR inspect the base-to-head merge-base diff. For local work inspect staged, unstaged and untracked files. Read the issue and parent criteria, changed code and callers.

2. Trace representative success and failure paths. Check cross-owner access, GPS data leakage, out-of-order fixes, migration safety, OpenAPI and client drift, UI failure states and test gaps. Focus on regressions introduced by the diff.

3. Run relevant non-destructive checks when possible. Report findings by severity with path, line, concrete trigger, impact and suggested regression test. Separate uncertainties from confirmed defects. If none, state that explicitly and list remaining coverage gaps. Do not post or approve a PR unless requested.
