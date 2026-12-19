---
name: backend-feature
description: Implement or fix a DogFinder ASP.NET Core controller, domain rule or EF Core persistence feature.
---

# Backend Feature

Read the root and affected directory AGENTS.md files, relevant architecture notes and available issue context. Follow the project language and reporting rules.

1. Find the owning module, nearest command or query and OpenAPI operation. Apply api-contract before changing public behavior. Keep the controller thin and enforce ownership in the data access path.

2. Validate device input. Separate UTC fix and receipt times. Test reversed delivery and retries against the agreed ordering and deduplication rules. Avoid logging coordinates. Propagate cancellation and map errors to ProblemDetails.

3. Inspect EF provider and migration history. Use Microsoft SQL Server for both the application and integration tests. Flag unresolved conflicts before provider-specific changes. Do not silently substitute providers. Review migration SQL and data preservation on disposable infrastructure.

4. Add deterministic xUnit coverage for success, validation, forbidden access and relevant boundaries. Run the backend AGENTS.md commands. Report migration impact, test results and any unavailable integration environment.
