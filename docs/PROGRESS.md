# Progress

## Completed

- Solution, SDK pin, shared build settings, and initial project graph.
- Minimal API host, health routes, OpenAPI registration, and Catalog status route registered by Catalog Presentation.
- Architecture boundary tests and foundation documentation.
- Tactical domain foundation: entity identity, aggregate event collection, Catalog IDs and value objects, unit tests, ADR-0002, and Persian DDD notes.
- Task 002.1 review: entity IDs reject default/change-after-init while retaining protected EF materialization; API integration coverage exercises health, Catalog status, and OpenAPI; expanded ID/value equality and validation tests.

## Last verified

- `dotnet restore`: succeeded.
- `dotnet build --no-restore`: succeeded with 0 warnings and 0 errors.
- `dotnet test --no-build`: 15 passed across unit, architecture, and integration projects.
- `dotnet package list --include-transitive --vulnerable`: completed; no vulnerable packages reported across the solution.

## Pending

- Catalog business aggregates and workflows, database connectivity and readiness checks, migrations, authentication, and all out-of-scope capabilities.
