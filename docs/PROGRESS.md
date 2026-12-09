# Progress

## Completed

- Solution, SDK pin, shared build settings, and initial project graph.
- Minimal API host, health routes, OpenAPI registration, and Catalog status route registered by Catalog Presentation.
- Architecture boundary tests and foundation documentation.
- Tactical domain foundation: entity identity, aggregate event collection, Catalog IDs and value objects, unit tests, ADR-0002, and Persian DDD notes.
- Task 002.1 review: entity IDs reject default/change-after-init while retaining protected EF materialization; API integration coverage exercises health, Catalog status, and OpenAPI; expanded ID/value equality and validation tests.
- Task 003: immutable Application Result/Error abstractions, RFC 9457 mapping in Presentation, global exception handling in Host, test-only failure routes, unit/integration/architecture coverage, Persian guidance, and ADR-0003.
- Task 004: typed CQRS command/query contracts and dispatchers, scoped pipeline with deterministic logging/performance/validation order, FluentValidation integration, and tests for dispatching, behavior order, cancellation, ambiguity, and scope boundaries.

- Task 004.2: runtime typed dispatch, validation over HTTP, cancellation and error handling regressions, scope safety, and compiled architecture checks. See [AUDIT-001 resolution](audits/AUDIT-001-RESOLUTION.md) for accepted limits and deferred requirements.

- Task 005 in progress: initial Catalog aggregates and physical layout model; acceptance coverage and persistence-readiness review remain incomplete.

## Last verified

- `dotnet restore`: succeeded.
- `dotnet build --no-restore`: succeeded with 0 warnings and 0 errors.
- `dotnet test --no-build`: 88 passed (52 unit, 16 architecture, 20 integration), 0 failed.
- `dotnet package list --include-transitive --vulnerable`: completed; no vulnerable packages reported across the solution.
- Task 006 verification requirement: test EF Core materialization of entities using the protected parameterless constructor and one-time protected ID setter, including identity/hash behavior after materialization.

## Pending

- Catalog application workflows, database connectivity and readiness checks, migrations, authentication, and all out-of-scope capabilities.

Task 005.2 remains in progress: additional regression tests pass, but the individual acceptance matrix and remaining edge-case coverage are incomplete.
