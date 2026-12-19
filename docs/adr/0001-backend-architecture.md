# ADR 0001 — DogFinder backend architecture

Accepted for #3 under #1. Superseded by [ADR 0003](0003-layered-backend.md) for backend organization and framework choices.

## Context

The first tracker features will ingest positions and query route history.
They share a deployment and persistence technology. There is no current
requirement to scale or deploy them independently.

## Decision

Use one ASP.NET Core .NET 10 Minimal API host as a modular monolith.
Organize each business capability into vertical slices with thin endpoints.
Keep domain rules independent of HTTP. Introduce DDD patterns where
invariants warrant them. Keep module data private and communicate through
explicit contracts.

Inject dependencies directly and map DTOs explicitly. EF Core with Microsoft
SQL Server provides persistence without a generic repository. Use SQL Server
Developer in local Compose and disposable SQL Server instances in xUnit
tests to exercise the real provider.

## Consequences

One deployment simplifies local development. Module boundaries require
review because they share a process. Explicit mapping keeps data exposure
visible at the cost of some repetition. Defer MediatR until a dispatch
requirement emerges, avoid AutoMapper, and reconsider FluentValidation
only for complex validation rules. Record any such change in a future ADR.

The initial host defines no public operations or business tables. Future
slices must define OpenAPI operations first and review migrations separately.
