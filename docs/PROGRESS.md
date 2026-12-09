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

- Task 005 approved to proceed with documented limitations; it is not fully verified. Initial Catalog aggregates and physical layout model are in place, while acceptance coverage and persistence-readiness review remain incomplete. See the Task 005 acceptance matrix and deferred findings below.
- Task 006.1: local PostgreSQL 18 development infrastructure (Compose, ignored local environment file, and usage documentation); no application persistence integration is included.
- Task 006.1 runtime verification: PostgreSQL 18.7 reported healthy; authenticated SQL, Windows host port reachability, Compose service-name connectivity, and named-volume persistence after container recreation were verified. Docker Hub referrers returned 403; the matching Docker Library image was pulled from the public AWS mirror and locally tagged for Compose.
- Task 006.2: Catalog-owned EF Core 10 DbContext and `catalog` schema, scoped DI registration through Catalog.Infrastructure, PostgreSQL readiness check, isolated tests, and host connection-string configuration. No mappings or migrations were added.
- Task 006.3: explicit Catalog.Infrastructure converters for all current Catalog IDs and scalar value objects. IDs map to `Guid`/PostgreSQL `uuid`; names and seat numbers map to `string`.
- Task 006.4.1: explicit Cinema and Movie entity configurations, table/column/type/requiredness mapping, inherited ID converters with `ValueGeneratedNever()`, and explicit exclusion of pending domain events.
- Task 006.4.1 uses EF Core 10 `ComplexProperty` for immutable Address with separate snake_case columns. Real PostgreSQL materialization succeeded with the existing private Address constructor; Address domain code did not need modification. Cinema required a private parameterless materialization constructor and private setter for its stored timestamp because EF could not bind its `Address` complex property or `now` constructor argument. The validated factory and public mutation boundaries remain unchanged.
- Cinema and Movie portion of REV-10 is resolved by real PostgreSQL fresh-context round-trip tests. This does not resolve other aggregate constructor/mapping review findings.
- Task 006.4.2 adds Auditorium and Seat tables with strongly typed UUID keys, domain-aligned lengths, integer enums, and persisted LayoutVersion. CinemaId is the required Cinema FK with Restrict deletion; Seat has a shadow typed AuditoriumId FK and Cascade deletion as an Auditorium-owned entity.
- Auditorium's private `_seats` field is EF's navigation collection; its public `Seats` remains a read-only wrapper. PhysicalCapacity, EnabledCapacity, and PendingEvents are excluded from the EF model.
- Seat required a private parameterless materialization constructor and private field-property setters after EF reported that `Seat(SeatSpecification)` cannot bind persisted columns. This leaves public creation through Auditorium.ConfigureLayout and public properties unchanged. Auditorium's existing constructor bound successfully and needed no domain change.
- Auditorium and Seat portions of REV-10 are resolved after real PostgreSQL fresh-context materialization tests pass.
- Task 006.4.3 refactors `ConfigureLayout` to validate all proposed IDs, numbers, positions, types, and values before mutation, then update retained Seat instances in place, append new IDs, and remove only absent IDs. HashSet/Dictionary lookups give expected O(n) matching and validation; deterministic layout sorting remains O(n log n).
- Task 006.4.3 EF tracking tests use complete tracked aggregates and `DetectChanges` without setting states manually. They verify unchanged/modified/added/deleted entries, retained object identity, and no-op/rejection behavior.
- Test-only SQL interception captured seat-specific `UPDATE`, `INSERT`, and `DELETE` commands. Single-row changes included only the intended Seat ID; combined changes referenced only the modified, added, and removed Seat IDs, not untouched Seat IDs. The expected separate `catalog.auditoriums.layout_version` update was also observed.
- REV-07 is resolved by incremental collection mutation plus tracked PostgreSQL tests. REV-08 is resolved by ID-based dictionary matching and hash-set validation, with expected O(n) lookups excluding sort.

## Last verified

- `dotnet restore`: succeeded.
- `dotnet build --no-restore`: succeeded with 0 warnings and 0 errors.
- `dotnet test --no-build`: 88 passed (52 unit, 16 architecture, 20 integration), 0 failed.
- `dotnet package list --include-transitive --vulnerable`: completed; no vulnerable packages reported across the solution.
- Task 006.2: `dotnet restore` and `dotnet build --no-restore` succeeded; `dotnet test --no-build` passed 91 tests (52 unit, 16 architecture, 23 integration), including authenticated PostgreSQL connectivity; NuGet vulnerability audit reported none.
- Task 006.2 live check: the Catalog health check authenticated to PostgreSQL 18.7 through `127.0.0.1:5432`. The API’s readiness and liveness routes were separately verified with an isolated unavailable-database test configuration.
- Task 006.3 converter tests exercise model/provider CLR types, round trips, invalid stored values, normalization, and record equality. These are converter-level tests; no entity mappings or PostgreSQL converter round trips are included.
- Task 006.3 verification: restore/build succeeded with zero warnings and errors; 97 tests passed (58 unit, 16 architecture, 23 integration), and NuGet vulnerability audit found no vulnerable packages.
- Task 006.4.1 tests use the explicitly guarded disposable database `cinematicket_task00641_test`; EF EnsureDeleted/EnsureCreated are limited to that test database. This temporary schema creation is test-only and is not production migration behavior.
- Task 006.4.1 restore/build succeeded with zero warnings and errors; all 101 tests passed (58 unit, 16 architecture, 27 integration) with no skipped PostgreSQL materialization tests; NuGet vulnerability audit reported none. The disposable test database was removed afterward, and the development database remained present.
- Task 006.4.2 restore/build succeeded with zero warnings and errors; all 104 tests passed (58 unit, 16 architecture, 30 integration), including PostgreSQL Auditorium/Seat materialization and relationship tests with no skips. NuGet vulnerability audit reported none.
- Task 006.4.2 used the guarded disposable PostgreSQL database and removed it after the run; no development database reset was performed.
- Task 006.4.3 restore/build succeeded with zero warnings and errors; all 112 tests passed (60 unit, 16 architecture, 36 integration), including actual PostgreSQL change-tracking and SQL-capture tests with no skips. NuGet vulnerability audit reported none.
- Task 006.4.3 ran against the guarded disposable PostgreSQL database; the fixture removed it after testing. No development database changes were made.

## Pending

- Before exposing layout modification endpoints, subsequent persistence/application work must add aggregate optimistic concurrency protection, database uniqueness constraints and safe seat number/position swap handling, and ensure the complete aggregate is loaded before mutation.
- Task 006.4.1 and 006.4.2 verified CinemaName and Address Country/City lengths 120, Address Street 240, AuditoriumName 80, SeatNumber 8, and optional Address PostalCode.
- Production migrations, migration execution, and automatic production schema creation remain out of scope.
- Catalog application workflows, migrations, authentication, and all out-of-scope capabilities.

Task 005 review findings deferred:

- REV-07: RESOLVED in Task 006.4.3 with incremental updates and PostgreSQL EF ChangeTracker state verification.
- REV-08: RESOLVED in Task 006.4.3 with ID-based dictionary matching and hash-set validation.
- REV-09: Inconsistent archived Movie failure semantics.
- REV-10: Aggregate constructor binding.
- REV-11: Explicit UTC offset test assertions.
- REV-12: Outdated Task 005 acceptance documentation.

Task 005.2 remains approved to proceed with documented limitations, not fully verified: additional regression tests pass, but the individual acceptance matrix and remaining edge-case coverage are incomplete.
