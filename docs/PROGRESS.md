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
- Task 006.2 live check: the Catalog health check authenticated to PostgreSQL 18.7 through `127.0.0.1:5432`. The APIâ€™s readiness and liveness routes were separately verified with an isolated unavailable-database test configuration.
- Task 006.3 converter tests exercise model/provider CLR types, round trips, invalid stored values, normalization, and record equality. These are converter-level tests; no entity mappings or PostgreSQL converter round trips are included.
- Task 006.3 verification: restore/build succeeded with zero warnings and errors; 97 tests passed (58 unit, 16 architecture, 23 integration), and NuGet vulnerability audit found no vulnerable packages.
- Task 006.4.1 originally used the fixed disposable database `cinematicket_task00641_test`; Task 006.4.R replaces that unsafe setup with uniquely named fixture-owned databases. Temporary test schema creation is test-only and is not production migration behavior.
- Task 006.4.1 restore/build succeeded with zero warnings and errors; all 101 tests passed (58 unit, 16 architecture, 27 integration) with no skipped PostgreSQL materialization tests; NuGet vulnerability audit reported none. The disposable test database was removed afterward, and the development database remained present.
- Task 006.4.2 restore/build succeeded with zero warnings and errors; all 104 tests passed (58 unit, 16 architecture, 30 integration), including PostgreSQL Auditorium/Seat materialization and relationship tests with no skips. NuGet vulnerability audit reported none.
- Task 006.4.2 used the guarded disposable PostgreSQL database and removed it after the run; no development database reset was performed.
- Task 006.4.3 restore/build succeeded with zero warnings and errors; all 112 tests passed (60 unit, 16 architecture, 36 integration), including actual PostgreSQL change-tracking and SQL-capture tests with no skips. NuGet vulnerability audit reported none.
- Task 006.4.3 ran against the guarded disposable PostgreSQL database; the fixture removed it after testing. No development database changes were made.

## Pending

- Before exposing layout modification endpoints, future application persistence workflows must guarantee complete Auditorium aggregate loading. Aggregate concurrency and seat-swap uniqueness protection are implemented; REV-19 remains open.
- Task 006.4.1 and 006.4.2 verified CinemaName and Address Country/City lengths 120, Address Street 240, AuditoriumName 80, SeatNumber 8, and optional Address PostalCode.
- Production migration execution and automatic production schema creation remain out of scope; module migrations are applied only through explicit commands.
- Catalog application workflows, authentication, and all out-of-scope capabilities.

Task 005 review findings deferred:

- REV-07: RESOLVED in Task 006.4.3 with incremental updates and PostgreSQL EF ChangeTracker state verification.
- REV-08: RESOLVED in Task 006.4.3 with ID-based dictionary matching and hash-set validation.
- REV-09: Inconsistent archived Movie failure semantics.
- REV-10: Aggregate constructor binding.
- REV-11: Explicit UTC offset test assertions.
- REV-12: Outdated Task 005 acceptance documentation.

Task 005.2 remains approved to proceed with documented limitations, not fully verified: additional regression tests pass, but the individual acceptance matrix and remaining edge-case coverage are incomplete.

## Task 006.4.R — Independent Persistence Review Remediation

- REV-14: the PostgreSQL fixture now creates a unique `cinematicket_test_<guid>` database and tracks ownership only after successful creation. It only drops the database it owns. The two-fixture coexistence regression passed; after test runs, PostgreSQL contained `cinematicket` and no `cinematicket_test_*` databases.
- REV-15: seat deletion counts are scoped to the deleted Auditorium. A second populated Auditorium's Seat IDs remain present after deletion. Other PostgreSQL entity queries were reviewed for shared-state assumptions.
- REV-16: signature-based replacement rejection now applies only to new Seat IDs. Retained IDs can exchange number and position. Unit and PostgreSQL regressions verify references, one version/event increment, capacities, seat SQL updates, and fresh-context persisted values.
- REV-18: metadata-only persistence tests run in UnitTests; database-required tests are marked `Category=Database`. Missing test-server configuration fails clearly, with no silent skip. `docs/Development-Database.md` documents the test server requirement and independent, database-only, and full-suite commands.
- Verification: restore and build succeeded with 0 warnings/errors. Database-independent tests passed (63 unit, 16 architecture, 20 integration); PostgreSQL tests passed (16); full suite passed (115: 63 unit, 16 architecture, 36 integration), with no skips. NuGet vulnerability audit found no vulnerable packages.
- At Task 006.4.R completion, pending work included REV-13, REV-17, REV-19, REV-20, REV-21, and REV-22. REV-13 was resolved in Task 006.5.1; REV-17 and REV-19 through REV-22 remain open. See [Persistence Review 001](audits/PERSISTENCE-REVIEW-001.md).

## Task 006.5.1 — Auditorium aggregate concurrency

- Added application-managed `Auditorium.Revision` (initially 0), independent of `LayoutVersion`. Meaningful rename, layout, activation, and deactivation mutations increment Revision exactly once; meaningful layout changes also increment LayoutVersion once. No-op and rejected operations change neither. Checked values are computed before state mutation, with overflow regression coverage.
- EF maps Revision to required PostgreSQL `bigint`, `revision`, `IsConcurrencyToken`, and `ValueGeneratedNever`; LayoutVersion is not a token. SQL interception verifies root update SQL includes the new revision and original revision predicate, even for seat-only changes. No-op SaveChanges emits no modification SQL.
- PostgreSQL tests use two fully loaded DbContexts at the same initial revision and cover layout/layout conflict, activation winning, layout winning, disjoint rename/layout conflict, mixed Seat add/update/delete rollback after a stale root update, and independent Auditorium updates. The losing write is followed by fresh-context assertions of winner state and all original children.
- Verification: restore/build succeeded with zero warnings/errors; database-independent tests passed (69 unit, 16 architecture, 20 integration); PostgreSQL tests passed (24, no skips); full suite passed (129: 69 unit, 16 architecture, 44 integration); NuGet audit reported no vulnerable packages.
- REV-13 is resolved by application-managed aggregate Revision and the real PostgreSQL stale-write and rollback tests. REV-19 remains open: future application persistence workflows must guarantee complete aggregate loading. Cinema and Movie concurrency policies remain undecided before their mutable endpoints.

## Task 006.5.F — Finalize Catalog Persistence

- Added the initial Catalog migration and model snapshot. Test database fixtures apply migrations to an empty uniquely named database; they no longer use `EnsureCreated`. The migration history table remains `catalog.__CatalogMigrationsHistory`; applying twice and rolling back to `0` then reapplying passed.
- Added unique auditorium name per cinema, positive seat coordinates, nonnegative layout/revision counters, positive Movie duration, and valid persisted enum checks. Persisted enum values now state their existing numeric assignments explicitly.
- Seat number and auditorium-local row/position uniqueness are PostgreSQL `DEFERRABLE INITIALLY DEFERRED` constraints installed by migration SQL. They stay outside the EF model/snapshot to avoid EF's unique-index swap ordering cycle. Future migrations must manage them explicitly because snapshot drift checks cannot see them.
- PostgreSQL tests verified successful full seat number/position swaps, duplicate final states rejected with SQLSTATE 23505, failed-transaction rollback preserving the original seats, and all check-constraint failures with SQLSTATE 23514. Existing concurrency and mixed-child rollback tests passed on the migrated schema.
- Explicit tooling: `dotnet tool restore`, then `dotnet ef migrations list|script|database update --project src/Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj --startup-project src/Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj --context CatalogDbContext`. Set `ConnectionStrings__Catalog` in the local shell; no credential is stored in source. The API does not auto-apply migrations. The development database was not migrated or reset.
- Verification: restore/build succeeded with 0 warnings/errors; database-independent tests passed (69 unit, 16 architecture, 20 integration); PostgreSQL tests passed (32, no skips); full suite passed (137: 69 unit, 16 architecture, 52 integration); NuGet audit found no vulnerable packages.
- REV-17, REV-20, and REV-22 are resolved. REV-19 remains open (complete aggregate loading); REV-21 remains open (bounded readiness, diagnostics, and schema readiness). Cinema and Movie concurrency policy remains to be decided before exposing mutable endpoints.


## Task 007 - Minimal Scheduling

- Added Scheduling module, detached read-only Catalog contract, POST and GET endpoints, independent schema and initial migration. API startup does not apply migrations. See Task-007-Vertical-Slice.fa.md.
- Restore and build passed; database-independent tests passed (69 unit, 17 architecture, 21 integration). NuGet audit found no vulnerable packages.
- Phase 1 reran the original 34 PostgreSQL tests on a dedicated PostgreSQL 18.7 server in WSL using owned disposable databases. All passed. A fresh-database check also confirmed separate Catalog and Scheduling histories and a clean model snapshot after migration replay.
- The database tests exercised Scheduling POST and GET, persisted enabled-seat snapshots across Catalog layout changes, and missing, inactive, archived, and wrong-owner Catalog references. The Scheduling contract projects the same persisted snapshot and defensively copies its read-only seat collection.

## Phase 1 - Advanced Booking

- Approved for the Phase 1 laboratory scope. Booking owns inventory, temporary holds, confirmation, and expiration in its PostgreSQL schema. Scheduling supplies the immutable snapshot through a read contract.
- Verified A-K against PostgreSQL, including one winner from 24 contenders, overlapping and disjoint holds, inventory initialization, stale ownership, rollback, and durable recovery after an injected expiration commit failure. Four HTTP endpoints exercised the Host, dispatcher, validation, and ProblemDetails.
- Restore and build passed with zero warnings and errors. The database-independent filter passed 124 tests. The PostgreSQL filter passed 54 tests. The full suite passed 178 tests with zero skips. NuGet Audit reported no known vulnerable packages and all three EF models matched their snapshots.
- Verified on a dedicated WSL PostgreSQL 18.7 server with fixture-owned disposable databases. Booking expiration is opt-in after migration. The actor header represents an educational identity and confirmation uses the trusted Booking contract.
- See the [phase plan and verification report](phases/PHASE-01-BOOKING.md) and [Persian engineering guide](education/PHASE-01-BOOKING.fa.md).

## Phase 2 - Durable Booking idempotency

- Approved for the Phase 2 laboratory scope. Reservation POST requires one scoped idempotency key and replays the original successful 201 result through the 24-hour retry window. The claim, business writes, and replay result share one PostgreSQL transaction.
- Verified A-O against PostgreSQL, including twelve concurrent replays of one committed reservation, both pre-commit rollback positions, cancellation, retention, and recovery after an injected post-commit exception. The separate lease experiment observed one initial claim and one takeover, fence 1 to 2, and zero stale-owner writes.
- Restore and build passed with zero warnings and errors. The database-independent filter passed 126 tests. The PostgreSQL filter passed 72 tests. The full suite passed 198 tests with zero skips. NuGet Audit found no known vulnerable packages and all EF models matched their snapshots.
- Verified the new Booking migration on a fresh PostgreSQL 18.7 database and over existing Phase 1 reservation data. Rollback and reapplication preserved the underlying Phase 1 records in the disposable fixture. Test databases used a separate WSL server.
- See the [phase plan and verification report](phases/PHASE-02-IDEMPOTENCY.md) and [Persian engineering guide](education/PHASE-02-IDEMPOTENCY.fa.md).


## Phases 3 and 4 - Messaging and Payments

- Phase 3 passed 226 local Release tests at b22e17c459a2515efe7991c0377cd0ea2cb3c388. [Phase 3 report](phases/PHASE-03-MESSAGING.md) and [hosted CI run](https://github.com/sbeigi/CinemaTicket/actions/runs/49007327925).
- Phase 4 passed 238 local Release tests. Payments owns the simulated charge and reconciliation lifecycle. Booking confirms using stable payment identity. [Phase 4 report](phases/PHASE-04-PAYMENTS.md) and [Persian guide](education/PHASE-04-PAYMENTS.fa.md).

## Phase 6 - Performance, Observability, and Resilience

- CONDITIONAL, local quality gate passed. Added opt-in OpenTelemetry, published-Outbox retention, read-first Booking idempotency replay, reproducible resource-capped k6/Compose workloads, and Persian performance/recovery guidance. See the [Phase 6 report](phases/PHASE-06-PERFORMANCE.md), [load report](performance/LOAD-TEST-REPORT.md), and [Persian guide](education/PHASE-06-PERFORMANCE.fa.md).
- Final sequential workloads passed: 5-minute read soak (293,981 requests), 20-VU stress, 50/50 disjoint seat reservations, hot-seat with expected conflicts, 66,204 exact replays, and 5/5 simulated Payment-to-Booking completion flows. Each measured run ended at Booking confirmation; post-run SQL separately verified Ticketing issuance and exact seat matching. RabbitMQ outage and API restart recovered the same durable Outbox ID once in Fulfillment.
- Final gate: audited Release restore/build passed (0 warnings/errors); 253 tests passed with zero skips (73 unit, 32 architecture, 26 infrastructure-independent integration, 100 PostgreSQL, 22 RabbitMQ). All six EF contexts had no pending model changes; 34 projects had no transitive NuGet vulnerabilities; Compose, actionlint, and git diff --check passed. Separate TRX files are under TestResults/phase6-final/.
- At Phase 6 close, readiness was conditional because Inbox identities are retained indefinitely while replay age is unbounded, and PostgreSQL post-commit/pre-ack network loss was not reliably injectable in the disposable container (no tc or NET_ADMIN). No production-capacity claim was made. Phase 7 subsequently resolved review findings while retaining these two accepted limits.

## Phase 7 - Final Engineering Audit

- **COMPLETE FOR EDUCATIONAL SCOPE.** Phase 6 hosted CI run 49216844134 passed on the resume commit before Phase 7 began. No Critical or High defects were demonstrated; PERF-01 and PERF-03 findings were corrected, PERF-04/05/06 addressed, and PERF-02 evaluated without speculative optimization.
- Full local gate passed with 260 tests and zero skips: 80 Unit, 32 Architecture, 26 infrastructure-independent Integration, 100 PostgreSQL, 22 RabbitMQ. Separate TRX outputs are outside tracked files under `/tmp/cinematicket-phase7-results/`.
- Six EF model/migration checks passed; transitive NuGet Audit reported no vulnerabilities across 34 projects; both Compose configurations, actionlint 1.7.7, k6 2.4.0 script inspection, and `git diff --check` passed. A fresh source copy restored and built successfully.
- See [Phase 7 audit](phases/PHASE-07-FINAL-AUDIT.md), [architecture](ARCHITECTURE.md), [Persian roadmap](education/STUDY-ROADMAP.fa.md), [Persian interview guide](education/INTERVIEW-GUIDE.fa.md), [known limitations](KNOWN-LIMITATIONS.md), and [execution evidence](EXECUTION-STATE.md). Readiness is educational only; Inbox retention and PostgreSQL commit-ack-loss remain documented lab limits.
