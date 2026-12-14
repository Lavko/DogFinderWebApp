# DogFinderWebApp – Agent Instructions

## Project Overview

DogFinder is a GPS tracking application for dogs.

The system collects location data from physical tracking devices,
stores location history and allows users to monitor their dogs
through a web application.

## Technology Stack

- Backend: .NET 10, ASP.NET Core
- Frontend: Angular, TypeScript, PrimeNG
- Database: Microsoft SQL Server
- ORM: Entity Framework Core
- API: REST, OpenAPI
- E2E testing: Playwright
- Infrastructure: Docker Compose
- CI: GitHub Actions

## Repository Structure

- /backend – backend application and tests
- /frontend – Angular application
- /contracts – API contracts
- /e2e – end-to-end tests
- /docs – product and architecture documentation

## Required Context

Before modifying code:

1. Read the assigned GitHub issue.
2. Read its parent story and acceptance criteria.
3. Identify dependencies and blocking issues.
4. Read relevant architecture documentation.
5. Read the AGENTS.md files for all affected directories.
6. Inspect existing implementations and conventions.

## Development Principles

- Follow KISS, SOLID and DRY principles.
- Prefer simple and maintainable solutions.
- Follow existing project conventions.
- Avoid speculative abstractions.
- Avoid unrelated refactoring.
- Keep changes focused on the assigned task.
- Do not introduce new dependencies without justification.
- Do not introduce architectural changes silently.
- Do not implement functionality outside the agreed scope.

## Task Execution

- Work on one assigned task at a time.
- Treat acceptance criteria as the source of truth.
- Identify ambiguities before implementation.
- Prepare a short implementation plan.
- Implement the smallest complete solution.
- Add or update relevant automated tests.
- Run all affected validation checks.
- Review your own changes before completion.
- Report unresolved issues and assumptions.

## Git Workflow

- Never commit directly to main.
- Use one feature branch per task.
- Use Conventional Commits.
- Reference the GitHub issue in the pull request.
- Keep pull requests focused and independently reviewable.
- Never merge your own pull request.
- Never force-push shared branches.

## Branch Naming

- feature/{issue-number}-{short-description}
- fix/{issue-number}-{short-description}
- refactor/{issue-number}-{short-description}
- chore/{issue-number}-{short-description}

## API Contracts

- OpenAPI is the source of truth for public API contracts.
- Update contracts before implementing API changes.
- Preserve backward compatibility unless explicitly approved.
- Keep frontend API clients synchronized with the contract.

## Security and Privacy

- Never commit credentials or secrets.
- Never expose sensitive location data in application logs.
- Validate all external input.
- Enforce resource ownership on the backend.
- Treat tracking device data as untrusted input.
- Never use production data in automated tests.

## Testing

- Add automated tests for new behavior.
- Add regression tests for bug fixes.
- Never disable tests to make a build pass.
- Never claim that checks passed without running them.
- Report any checks that could not be executed.

## Documentation

- Update documentation when changing application behavior.
- Record significant architectural decisions as ADRs.
- Keep documentation consistent with implementation.

## Completion Report

After completing a task, provide:

- Issue number
- Summary of changes
- Modified components
- Acceptance criteria coverage
- Tests executed and results
- Assumptions
- Known limitations
- Remaining work

## Language

- Use English for code, documentation and GitHub content.
- Communicate with the project owner in Polish.