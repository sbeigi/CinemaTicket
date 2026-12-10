# Persistence Review 001

Independent persistence review findings and their current disposition.

| Finding | Status | Record |
| --- | --- | --- |
| REV-13 | RESOLVED | Auditorium has an application-managed `Revision` distinct from `LayoutVersion`; rename, meaningful layout change, activation, and deactivation increment Revision. EF writes it as a required bigint concurrency token and predicates updates on the original value. Real PostgreSQL tests verify stale conflicts for layout/layout, activation/layout in both save orders, disjoint rename/layout, transactional rollback of mixed Seat changes, and independent aggregates. |
| REV-14 | RESOLVED | PostgreSQL fixtures create a unique `cinematicket_test_<guid>` database and track ownership only after successful creation. Cleanup drops only that owned name. A regression test runs two fixture instances concurrently, disposes one, verifies the other still exists and accepts a SQL connection, then verifies both are cleaned up. |
| REV-15 | RESOLVED | Auditorium deletion assertions filter seats by their shadow `AuditoriumId`; a second populated auditorium is verified to retain its seats and IDs. Other PostgreSQL queries were reviewed: persisted entities are selected by generated IDs, and no global row-count assertion remains. |
| REV-16 | RESOLVED | Seat IDs determine retained identity. The old-signature replacement rejection applies only to a new ID, so retained seats can exchange number and position attributes. Unit and PostgreSQL tests verify references, version, event count, capacities, SQL updates, and persisted values. No uniqueness constraints were added. |
| REV-17 | RESOLVED | The initial migration installs seat number and row/position constraints as PostgreSQL `DEFERRABLE INITIALLY DEFERRED` unique constraints. They are intentionally maintained in module-owned migration SQL and excluded from the EF model/snapshot to prevent EF unique-index command ordering cycles. Real PostgreSQL swap, duplicate-final-state, and rollback tests pass. |
| REV-18 | RESOLVED | Persistence registration, scoped lifetime, schema metadata, and missing-configuration tests run in UnitTests. Actual PostgreSQL tests have the `Database` category. Documentation gives independent, database-required, and full-suite commands; missing DB configuration fails clearly instead of skipping tests. |
| REV-19 | OPEN | Callers that mutate an auditorium must load the complete aggregate, including its seats. Enforce this in the subsequent persistence/application boundary before exposing layout endpoints. |
| REV-20 | RESOLVED | PostgreSQL checks enforce positive seat row/position, nonnegative layout version/revision, positive Movie duration, and valid persisted enum values. Migration tests inspect and exercise the checks. |
| REV-21 | OPEN | Readiness needs bounded checks, diagnostics, and schema readiness work. |
| REV-22 | RESOLVED | Persisted CinemaStatus, AuditoriumStatus, SeatType, and MovieStatus values now have explicit numeric assignments preserving current values (0-based). EF check constraints and Catalog mapping documentation use those values. |

## Verification evidence

See `docs/PROGRESS.md` for Task 006.4.R, Task 006.5.1, and Task 006.5.F restore, build, migration, test-category, full-suite, PostgreSQL constraint/concurrency, and package-audit evidence. Database isolation is verified by fixture coexistence and cleanup tests.

REV-19 must be addressed before exposing layout modification endpoints. REV-21 remains pending. REV-17 and REV-20 are implemented in the initial migration; REV-22 is documented with explicit persisted enum values. HTTP conflict mapping, client expected-revision contracts, and application retry orchestration are deferred. Cinema and Movie concurrency policies must be decided before exposing their mutable endpoints.
