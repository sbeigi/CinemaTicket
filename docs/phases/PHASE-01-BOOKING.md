# Phase 1 · Booking

## Work and ownership

| Work | Owner | Files |
| --- | --- | --- |
| Verify Task 007 and Scheduling snapshot contract | Technical lead | Scheduling, Host, solution, architecture tests |
| Booking use cases, domain, and four HTTP routes | Backend (Luna) | Booking Domain, Contracts, Application, Presentation |
| Booking transaction protocol, worker, and migration | Persistence (Luna) | Booking Infrastructure only |
| PostgreSQL acceptance tests and concurrency experiments | QA (Luna) | Integration test files for Booking |
| Review, integration, and educational evidence | Technical lead | Docs, independent review, final suite |

Installed Codex CLI was `0.169.0`. The current session metadata reported `gpt-6.2-sol` with high reasoning for the technical lead. The three delivery agents used explicit `gpt-6-luna` and high reasoning overrides. After a Luna slot freed, the read-only architecture review used `gpt-6.2-sol` and high reasoning. The review and all integration decisions stayed within the three-concurrent-subagent limit.

```mermaid
flowchart LR
  A[Task 007 PostgreSQL gate] --> B[Scheduling snapshot contract]
  B --> C[Booking use cases]
  C --> D[PostgreSQL store and worker]
  C --> E[HTTP routes]
  D --> F[Database migration and race tests]
  E --> F
  F --> G[Experiments and independent review]
```

The immutable Scheduling read contract crosses the module boundary synchronously before Booking opens a transaction. Scheduling owns the source snapshot. Booking owns the copied metadata, state transitions, and migrations in its `booking` schema. Initialize by claiming a unique screening marker and inserting its seats in one transaction. Replays compare the snapshot while preserving inventory state.

Reservation acquisition locks only requested seat rows in PostgreSQL UUID order, checks all rows, and uses a conditional update with affected-row validation. Confirmation and expiration lock the reservation before its seat rows. Confirmation uses time observed after lock acquisition, and expiration uses an inclusive deadline. Release and confirmation use current ownership guards. The expiration worker claims work from PostgreSQL with `SKIP LOCKED` and commits each reservation independently.

## Acceptance and verification

- Apply Catalog, Scheduling, then Booking migrations to a fresh fixture database. Check module-owned histories, EF snapshots, and schema boundaries. Exercise Scheduling POST and GET and verify disabled-seat exclusion, Catalog eligibility, and snapshot immutability.
- Exercise all four Booking routes, actor-aware lookup, request bounds, validation, and 409 conflicts. Keep confirmation internal for a later trusted payment caller.
- Verify concurrent initialization, single-seat contention, overlapping and disjoint holds, multi-seat rollback, expiration, worker cooperation, confirmation races, stale ownership, fault rollback, and durable restart against PostgreSQL. Use explicit prerequisites and database synchronization for races.
- Run a bounded test-only comparison of four reservation strategies and capture actual timings and SQL. Check restore, build, filtered tests, full suite, audit, and `git diff --check`.

## API and transaction behavior

| Method | Route under `/api/v1/booking` | Behavior |
| --- | --- | --- |
| POST | `/screenings/{screeningId}/inventory` | Initialize from Scheduling or return the existing inventory for the same snapshot. Different snapshots return 409. |
| GET | `/screenings/{screeningId}/availability` | Read current recorded seat state. Uninitialized inventory returns 404. |
| POST | `/screenings/{screeningId}/reservations` | Hold 1–20 distinct seats using the `seatIds` JSON array, a body of at most 16 KiB, and `X-Actor-Id`. Success returns 201 and a status URL. Any missing or unavailable seat returns 409. |
| GET | `/reservations/{reservationId}` | Read status for the same actor. Unknown reservations and actor mismatches return 404. |

An empty UUID reaches validation and returns 400. A malformed UUID fails the route constraint. The caller-supplied actor header is an educational stand-in for an authenticated identity. Booking compares actor identifiers as stored and omits the actor from its public reservation responses. The trusted `IReservationConfirmation` contract is the future payment integration point.

Booking stores the physical seat UUID and copies number, row, position, and category. The screening marker stores layout version and a canonical snapshot digest. The inventory key `(screening_id, seat_id)` supports availability and exact row locking. The reservation UUID primary key supports status lookup, with actor as an additional predicate. A composite reservation key and historical link keep ownership scoped to a screening and seat. The partial Held index on `(expires_at_utc, id)` supports ordered candidate search. Additional indexes support the within-module foreign keys.

PostgreSQL `clock_timestamp()` supplies the hold creation instant and the final eligibility time after locking. A Held reservation is confirmable while `now < expires_at_utc` and expirable while `now >= expires_at_utc`. Expiration selects candidates using `statement_timestamp()`, then checks eligibility again under lock. A hold remains unavailable until release commits.

Transaction disposal rolls back on early business rejection and on pre-commit failures. Deadlocks, connection failures, and uncertain commits flow through the unexpected failure path. Booking performs no automatic retries. A connection loss or cancellation while a commit is in flight can leave the result unknown to the caller. The worker picks up durable Held rows on later polls. The worker uses one transaction per reservation and must be enabled after the Booking migration is applied. [Database configuration](../Development-Database.md#booking-configuration)

The status route needs the reservation ID from the creation response. If the caller loses that response during an uncertain commit, Phase 1 has no request-key lookup to recover the ID. A committed hold still expires through the worker. Confirmed and expired reservations are terminal, and a repeated confirmation yields a rejection for an already confirmed reservation.

Payment decisions, message-driven inventory initialization, and durable request deduplication are deferred. The experiment is a bounded local PostgreSQL comparison for one hot row. The verification report records the measured workload and environment.

## Review findings and remediation

| Finding | Resolution and evidence |
| --- | --- |
| Seat and reservation enums use different Held values | Use distinct SQL constants and production Domain state transitions. PostgreSQL tests check the resulting reservation and seat states together. |
| EF identity resolution could reuse stale state after a raw SQL write | All lock reads are untracked. Insert operations clear their change tracker in a finally block. A link-insert failure followed by a hold and confirmation in the same scope exercises both fixes. |
| A terminal reservation could be reclassified by its old deadline | Evaluate persisted status before checking the clock for Held. A confirmed reservation reread after its original deadline still rejects a repeat confirmation as terminal. |
| Inventory replay could recreate lost seats | Gate all seat inserts on the marker INSERT's affected count. A replay checks the stored digest and row count. The local marker FK ensures seats and reservations refer to initialized inventory. |
| The public response referenced the Domain enum directly from Presentation | Return the Application DTO. The declared graph and compiled references are checked independently. |
| Oversized request handling could fall through to a server error | Check Content-Length before reading and bound the read for streamed bodies. Expected body-read 400 and 413 errors map to safe ProblemDetails. |
| EF and the Host both logged the same persistence exception | The Booking context suppresses duplicate EF exception events. The HTTP fault test verified one exception-bearing log and safe response details. |
| EF design tooling pulled vulnerable transitive crypto packages in the first restore | Use the existing centrally managed Pkcs and Xml versions in Booking Infrastructure. Default restore with NuGet Audit enabled and the transitive vulnerability audit passed. |

An ownership mismatch rolls back the expiration attempt and preserves the newer owner's row. Persistent data corruption needs operator investigation. The suite injects a known failed commit and tests recovery with a new hosted worker. Loss of the server's acknowledgement after a successful commit remains outside the tested failure cases. The readiness decision applies to the Phase 1 laboratory scope.

## Changed areas

- Booking's five projects implement its domain, trusted confirmation contract, CQRS handlers, PostgreSQL operations and migration, worker, and HTTP endpoints.
- Scheduling adds its BCL-only snapshot read contract, a scoped adapter over its existing store, and registration. The Catalog and Scheduling migrations are preserved.
- The solution and Host compose the new projects. Dependency management adds the worker's Hosting abstractions version. Architecture tests verify declared project edges and compiled assembly references.
- Integration tests cover Scheduling verification, Booking validation, PostgreSQL races, migration, failure and recovery, and a test-only experiment. Domain tests exercise the exact deadline boundary.
- The plan, database setup guide, progress log, architecture notes, and Persian education guide record operating instructions and evidence. [Persian guide](../education/PHASE-01-BOOKING.fa.md)

## Verification report · 2026-12-10

| Requirement | Evidence |
| --- | --- |
| Task 007 baseline | All 34 original PostgreSQL cases ran. Scheduling POST and GET round-tripped the enabled-seat snapshot, including after a Catalog layout change. Tests covered missing cinema, auditorium, and movie references, ineligible entities, and mismatched ownership. A fresh database verified separate Catalog and Scheduling histories and the immutable Scheduling read contract. |
| Booking ownership and persistence | The module has separate Domain, Contracts, Application, Infrastructure and Presentation projects. Declared references and compiled assembly references passed the boundary tests. On a fresh database the Booking migration applied, replayed, rolled back and reapplied. All five Booking foreign keys point within `booking`. EF reported no pending model changes for any of the three contexts. |
| Inventory and lifecycle | Concurrent initialize and conflicting snapshot tests preserved seat metadata and existing holds. Same-scope recovery exercised replay of confirmed inventory. Domain tests exercised the exact deadline boundary and terminal states. PostgreSQL cases verified a confirmation waiting on a seat lock uses the clock after the wait. |
| HTTP and failure mapping | The four routes were exercised through the real Host and CQRS pipeline. Validation covered empty IDs, missing actor, duplicate seats, invalid seat counts, malformed JSON and oversized requests. A non-owner status request returned 404. Seat conflicts returned 409. An injected database fault returned a generic 500 and produced one exception-bearing application error log. |
| Expiration worker | Independent scopes competed using PostgreSQL claims. A fresh Host with the worker enabled recovered a durable hold after a forced failed commit. The expired hold remained durable until recovery. The worker passes its stopping token through polling and database operations. |

### PostgreSQL concurrency and failure cases

| Case | Observed outcome |
| --- | --- |
| A · Single seat | 24 contenders were launched and the test observed at least 20 database lock waiters before releasing the seat. Exactly one returned 201, 23 returned 409, and one reservation and ownership link persisted. |
| B · Atomic set | An unavailable seat, a missing seat, and a mismatched screening each rejected the request. Unrelated seats stayed Available. An additional trigger skipped one update in a two-seat request and the row-count guard rolled back the other update, reservation, and links. |
| C · Overlap | One overlapping two-seat set committed. The other returned conflict. The shared seat had one owner and the losing request persisted no partial state. |
| D · Independence | One request committed a disjoint seat while a second request remained blocked on the held row. Both eventually succeeded. |
| E · Initialization | Twelve initializers were launched and at least ten blocked on the marker INSERT before the PostgreSQL table lock was released. Replays preserved the Held seat. A conflicting snapshot returned 409 and left the original metadata and ownership intact. |
| F · Expiration | Expired Held seats were released. Unexpired and confirmed rows retained their states. A confirmation that crossed the deadline while waiting on a seat lock returned Expired. |
| G · Workers | One processor held a claim while waiting on its seat. Three separate processing scopes completed the other seven reservations. Each reservation produced one final transition and all seats were released. |
| H · Confirmation race | Confirmation was observed waiting on the reservation held by expiration. The worker committed Expired and released the seat. The waiting confirmation returned Expired. |
| I · Stale ownership | The test deliberately reassigned a seat while an expiration attempt was blocked. Upon resuming, the attempt rolled back and the newer hold retained ownership. The fixture repaired the deliberately inconsistent old state. |
| J · Rollback | A link-insert trigger failed after the reservation insert. A fresh read found zero reservations and links and unchanged inventory. A later reservation and confirmation succeeded in the same scope as a failed insert. |
| K · Restart | A fresh processing scope expired a durable hold and a second pass did no work. A separate hosted-worker test forced a commit failure, verified rollback of both state changes, and then recovered with a new host. |

The race tests use independently scoped database work. The blocked-operation cases observe PostgreSQL lock waiters before releasing their barriers. The stale ownership case uses controlled out-of-band SQL to prepare a state that the normal write paths prevent.

The reservation UPDATE recorded during verification uses parameters and retains both availability and owner predicates. The implementation locks the requested rows in PostgreSQL UUID order before the UPDATE and checks that its affected-row count equals the request size.

```sql
UPDATE booking.inventory_seats
SET availability = @p0, current_reservation_id = @p1
WHERE screening_id = @p2 AND seat_id = ANY (@p3)
  AND availability = @p4 AND current_reservation_id IS NULL
```

### Educational experiment

The test ran on a 12th Gen Intel Core i5-12400 with six cores and twelve logical CPUs. The client ran .NET 10.0.16 on Windows 11 build 26300. PostgreSQL 18.7 (x86-64 musl) ran in a local WSL2 Docker container backed by tmpfs. Connection pooling was enabled with a configured maximum of 40. Each strategy ran five waves of twelve contenders for the same row, with 60 attempts per strategy. The workload includes connection checkout, synchronization, reset and state checks in wall time. The order was fixed and the first strategy included cold-pool costs.

| Strategy | Acknowledged success | Expected conflicts | Unexpected failures | Attempts/s | P50 / P95 / P99 (ms) | Lock-wait samples | Deadlock / serialization failures |
| --- | ---: | ---: | ---: | ---: | --- | ---: | ---: |
| Naive read-then-write | 60 | 0 | 0 | 344.1 | 2.19 / 89.36 / 92.67 | 0 | 0 |
| Optimistic version token | 5 | 55 | 0 | 2973.3 | 1.97 / 5.37 / 5.42 | 0 | 0 |
| Pessimistic row lock | 5 | 55 | 0 | 1509.2 | 4.36 / 8.24 / 9.29 | 23 | 0 |
| Atomic conditional update | 5 | 55 | 0 | 5669.3 | 0.91 / 1.17 / 1.29 | 0 | 0 |

Every strategy left one held row per wave. The naive strategy acknowledged twelve successes for that one seat in each wave. Lock samples count waiting backends seen at roughly 10 ms intervals, so shorter waits can fall between samples. These measurements describe the local test-only single-row workload. Booking's production strategy combines ordered row locks, conditional writes and multi-row rollback.

### Final gate

| Gate | Result |
| --- | --- |
| `dotnet restore` and `dotnet build --no-restore` | Passed with 0 warnings and 0 errors in the build. |
| Database-independent filter | 124 passed (72 unit, 27 architecture, 25 integration). |
| PostgreSQL filter | 54 passed, including all original Task 007 database cases. |
| Complete suite | 178 passed (72 unit, 27 architecture, 79 integration), zero skipped. |
| NuGet Audit and transitive package scan | Audit enabled in all mode. No known vulnerable packages reported by the configured sources. |
| EF snapshot checks and `git diff --check` | Passed. Existing Catalog and Scheduling migrations are preserved. |

**APPROVED for Phase 1.** Verification used only fixture-owned disposable databases on the isolated server. Runtime configuration requires applying the module migrations explicitly and enabling expiration on the intended host. The actor header remains an educational stand-in. The working tree contains the Phase 1 changes.
