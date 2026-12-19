# Backend Instructions

## Architecture

- Use a modular monolith architecture.
- Use separate Application, Services and Infrastructure projects.
- Keep controllers and HTTP concerns in Application, business operations in Services, and EF Core entities, configurations, context and migrations in Infrastructure.
- Keep controllers thin and dispatch business operations through MediatR.
- Organize MediatR requests in Commands and Queries folders; keep each request and its handler in one file. Suffix their names with Command/CommandHandler or Query/QueryHandler.
- Keep models and entities limited to data and constructors; keep validation and mapping outside these classes.
- Use one type per file and match the file name to the type name. A command or query file may contain its request and handler. Keep generated EF migrations in their generated format.
- Place FluentValidation validators in the Services Validations folder.
- Avoid direct access to another module's internal data.
- Prefer explicit dependencies through constructor injection.
- Avoid generic repositories over Entity Framework Core.
- Record new framework or architecture decisions in an ADR.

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

- Use standard ASP.NET Core controllers, grouped in the Application Controllers folder. Bind action inputs with FromBody, FromQuery and FromRoute; leave business logic to handlers.
- Follow the OpenAPI contract.
- Return standardized ProblemDetails responses.
- Validate request models.
- Never expose EF Core entities directly.
- Document expected HTTP response codes.

## Database

- Use Entity Framework Core for runtime database access. Do not execute hand-written SQL in application code.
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