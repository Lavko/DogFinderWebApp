# ADR 0003 — Layered backend with controllers and MediatR

Accepted for #50. Supersedes the organization and framework decisions in ADR 0001.

## Decision

Keep a single ASP.NET Core deployment with three projects:

- Application owns controller actions, routing, HTTP concerns, authentication configuration and dependency registration.
- Services owns business operations. Dispatch commands and queries via MediatR. Put each request and its handler in one file in `Commands` or `Queries`; keep FluentValidation validators under `Validations`. Name requests and handlers with the `Command`, `CommandHandler`, `Query` and `QueryHandler` suffixes.
- Infrastructure owns the EF Core context, entity classes, explicit mapping configurations and migration history.

Use one type per file named after its type. Command and query files may contain their request and handler. Preserve the generated EF migration file conventions. Controllers use standard MVC parameter binding (`FromBody`, `FromQuery`, `FromRoute`), and business validation and operations run in handlers.

Application references Services, which references Infrastructure. Keep entities and DTOs limited to data members and constructors. Perform validation and mapping outside them. Preserve strict JSON input, ProblemDetails, authorization and OpenAPI behavior.

Use EF Core LINQ and update APIs for runtime database access. In ingestion, acquire a transaction-scoped write lock on the tracker with an EF Core `ExecuteUpdateAsync` that retains the binding value. Check the exact binding and existing measurement while holding that lock. The unique measurement index remains the final database invariant. Existing migration definitions, database constraints, migration-review SQL and operator-only local setup scripts remain valid historical or operational artifacts.

## Consequences

Controller actions replace Minimal API route registration. MediatR and FluentValidation are backend dependencies. Database migrations live in Infrastructure and use Application as the startup project. Existing API contracts, authorization rules and schema remain in effect.
