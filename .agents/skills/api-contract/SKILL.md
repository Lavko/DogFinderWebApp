---
name: api-contract
description: Create or evolve a DogFinder REST contract before implementing endpoints or regenerating Angular clients.
---

# API Contract

Read the root and affected directory AGENTS.md files, relevant architecture notes and available issue context. Follow the project language and reporting rules.

1. Locate the canonical OpenAPI document under contracts and existing lint and generation commands. Compare the requested behavior with existing consumers. Report missing tooling explicitly.

2. Specify stable operation IDs, authentication, ownership, parameters, constraints, required versus nullable fields, success and ProblemDetails responses. For tracking distinguish measurement time from receipt time, use explicit UTC examples and WGS84 bounds. Resolve missing-location semantics with the story.

3. Edit the contract first. Check for removed fields, stricter inputs, changed status codes and enum compatibility. Obtain approval for breaking changes. Use synthetic examples only.

4. Run configured validation and regenerate affected clients with the repository generator. Inspect generated diffs, compile consumers and compare response tests to the schema. Report contract-only handoffs and any outstanding synchronization.
