# Backend Instructions

## Architecture

- Use a modular monolith architecture.
- Organize business functionality into vertical slices.
- Keep domain logic independent of HTTP concerns.
- Keep endpoints thin.
- Avoid direct access to another module's internal data.
- Prefer explicit dependencies through constructor injection.
- Avoid generic repositories over Entity Framework Core.
- Do not introduce MediatR or additional frameworks
  without an architectural decision.

## C# Conventions

- Enable nullable reference types.
- Use async/await for asynchronous I/O.
- Propagate CancellationToken.
- Prefer immutable DTOs.
- Use records for request and response models where appropriate.
- Use TimeProvider for time-dependent business logic.
- Use UTC for persisted timestamps.
- Avoid magic numbers and magic strings.

## API

- Use ASP.NET Core Minimal APIs.
- Follow the OpenAPI contract.
- Return standardized ProblemDetails responses.
- Validate request models.
- Never expose EF Core entities directly.
- Document expected HTTP response codes.

## Database

- Use Entity Framework Core.
- Use explicit entity configurations.
- Use AsNoTracking for read-only queries where appropriate.
- Avoid N+1 queries.
- Create migrations for schema changes.
- Review generated migrations.
- Never modify previously deployed migrations.
- Never apply migrations to production automatically.

## Testing

- Use xUnit.
- Use Testcontainers for Microsoft SQL Server integration tests.
- Test observable behavior.
- Cover successful and unsuccessful scenarios.
- Include authorization and ownership tests.
- Use deterministic test data.

## Validation

Run from the backend directory:

- dotnet restore
- dotnet build
- dotnet test

## Domain Rules

- Store coordinates using WGS84.
- Validate latitude and longitude ranges.
- Distinguish device timestamps from server timestamps.
- Handle duplicated and delayed location messages.
- Do not assume that messages arrive in chronological order.