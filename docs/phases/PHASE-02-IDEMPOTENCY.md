# Phase 2 · Durable Booking idempotency

Phase 1 can commit a reservation and lose its HTTP response. The client cannot recover its reservation ID from a second POST. Phase 2 gives the client a durable request identity and returns the original creation result after a successful retry.

## Plan and ownership

| Work | Owner | Files |
| --- | --- | --- |
| Verify the Phase 1 baseline and integrate Phase 2 | Technical lead | Solution verification, migration checks, phase report and progress |
| Header validation, application request and fingerprint | Backend (Luna) | Booking Application and Presentation |
| Atomic claim, replay, retention and EF model | Persistence (Luna) | Booking Infrastructure |
| A–O PostgreSQL and HTTP verification | QA (Luna) | Booking integration tests and their fixtures |
| Lease and fencing experiment and Persian guide | Luna | Separate test-only experiment and Phase 2 education file |
| Independent critical review | Sol | Read-only review of the integrated diff and evidence |

Installed Codex CLI was `0.169.0`. Session metadata verified `gpt-6.2-sol` with high reasoning for the technical lead. The three delivery agents used explicit `gpt-6-luna` High overrides. Backend also implemented the lease experiment and drafted the Persian guide. The read-only review used explicit `gpt-6.2-sol` High. QA and the reviewer resumed after the execution pause, with at most three active subagents throughout. The technical lead integrated the migration, ran the database gates, and independently reviewed the application, persistence and test diffs.

```mermaid
flowchart LR
  A[Verify Phase 1] --> B[Booking request contract]
  B --> C[Atomic PostgreSQL workflow]
  B --> D[HTTP and concurrency tests]
  C --> E[Upgrade, replay and failure tests]
  D --> E
  A --> F[Test-only lease and fencing]
  E --> G[Independent review and final gate]
  F --> G
```

## Architecture

- Require one bounded `Idempotency-Key` for reservation creation. Scope keys by actor, operation and key. Include the screening and an order-independent set of seat IDs in a versioned SHA-256 fingerprint. The application validation pipeline runs before acquiring a key.
- Let Booking own one Read Committed transaction for the claim, reservation, seat ownership change, and stored creation result. Replay reads the original result, with its original ID, timestamps, state and Location. The reservation status query remains the source of current lifecycle state.
- Keep successful keys eligible for replay for at least 24 hours after completion. Cleanup uses bounded PostgreSQL batches in the existing worker. A deleted key becomes eligible for a new attempt.
- Measure recovery using injected failures on specific database and response boundaries. The test-only lease experiment uses an independent work table and fencing checks to illustrate a different transaction model.

## Acceptance and verification

- Verify Phase 1 at `9e0146f0e829894e638ca910c3524c3160b0b6b9` on a disposable PostgreSQL server before checking Phase 2.
- Verify all 15 scenarios A–O, preserving Phase 1's race and failure assertions. In particular, prove failure rollback at two positions, capture one committed outcome after a lost response, and observe a canceled waiting request without durable incomplete state.
- Verify a fresh migration and an upgrade over existing Phase 1 reservations. Check ownership, rollback, reapplication and all EF model snapshots.
- Run the lease experiment against PostgreSQL using explicit lock synchronization and prepared timestamps. Inspect the integrated diff in a separate Sol review, then run restore, build, both test filters, the complete suite, package audit, migration checks and `git diff --check`.

## Public contract

Send exactly one `Idempotency-Key` on `POST /api/v1/booking/screenings/{screeningId}/reservations`, together with the existing actor header and seat IDs. The key is case-sensitive and accepts 1–64 ASCII characters from `A–Z`, `a–z`, `0–9`, `.`, `_`, `~` and `-`. Missing or invalid keys use the existing 400 validation response with `Booking.IdempotencyKey.Required` or `Booking.IdempotencyKey.Invalid`. The client supplies an opaque request token.

The 400 validation response has the top-level code `Application.Request.ValidationFailed` and places the key-specific code in `validationCodes.IdempotencyKey`. A successful response contains JSON fields `id`, `screeningId`, `seatIds`, `createdAtUtc`, `expiresAtUtc`, and `status` with the original Held value `0`. Both creation and replay use the relative Location `/api/v1/booking/reservations/{id}`.

| Outcome | Response |
| --- | --- |
| First successful execution | 201 with the Held creation representation and a Location pointing to its status resource. |
| Same actor, operation, key and fingerprint after success | The same 201 creation representation and Location, including the original ID, ordered seat IDs, and UTC timestamps. Poll Location for current lifecycle state. |
| Same actor, operation and successful key, different seats or screening | 409 with `Booking.Idempotency.FingerprintMismatch`. |
| Bounded key acquisition times out | 503 with `Booking.Idempotency.Busy`. Retry using the original key and request. |
| Business rejection | The existing Booking error. The transaction rolls back the claim, so a failed request may later succeed and a failed key can be used with a changed request. |

Keep the same key and semantic request when retrying a submission whose outcome is unknown. A durably committed success can be recovered throughout the 24-hour retry window measured from completion. Successful keys can also be replayed after that window until cleanup deletes them. After deletion, the same key can create a new reservation if the seats are available. Replay leaves the reservation's deadline intact, including after an expiration or confirmation.

The existing Booking worker runs one retention batch per poll when `Booking:Expiration:Enabled` is true. It removes only completed rows strictly older than 24 hours. Physical retention can exceed 24 hours when the worker is disabled, falls behind, or skips locked rows.

The scope uses case-sensitive `actor_id`, `operation`, and `idempotency_key` columns. The reservation creation operation is `Booking.Reservations.Create`. Fingerprint version 1 hashes the ASCII domain separator `CinemaTicket.Booking.Reservations.Create` with a trailing NUL, followed by a two-byte big-endian version, the 32 lowercase ASCII hex digits of the screening UUID, a four-byte big-endian seat count, and each seat UUID encoded the same way in ordinal order. The actor is already part of the scope. Seat order is irrelevant and duplicate IDs fail validation.

## Transaction ownership and recovery

| Option | Consequence for Booking |
| --- | --- |
| Module-specific application workflow with a persistence port | The request owns validation and semantics. Booking Infrastructure already controls the PostgreSQL reservation transaction and can add the claim and completion to that transaction. |
| CQRS command decorator or pipeline behavior | A generalized transaction wrapper would have to know which context owns which writes, what a rejected Result means, and how to join raw SQL. The existing scoped pipeline still runs validation and logging for this use case. |
| Automatic EF Core save transaction | A single `SaveChanges` can protect its own EF writes. It cannot cover surrounding SQL statements unless they join an explicit transaction. |
| Explicit EF transaction with raw SQL | One scoped context shares a connection and transaction for mixed operations. EF can use savepoints for `SaveChanges` inside the transaction. The workflow rolls back the entire transaction on a failed business operation or infrastructure error, even if a savepoint itself succeeds. [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions) |

The claim happens before seat locks. Replays compare the fingerprint and read immutable creation data. Fresh reservations retain Phase 1's deterministic seat lock order and conditional affected-row checks. An unexpected error goes through the normal Host boundary. Connection loss or cancellation while PostgreSQL is committing leaves the outcome uncertain, so Booking performs no automatic write replay. The next matching request determines the outcome from durable state. Durable keys can cover a local database transaction. An external provider call needs its own idempotency contract or reconciliation strategy.

The scoped primary key arbitrates `INSERT ... ON CONFLICT DO NOTHING`. In Read Committed a subsequent statement can see the winner's completed record. If cleanup removed an eligible record between those statements, the claim path may try again up to three times before any reservation writes. The acquisition uses a five-second PostgreSQL lock timeout per lock wait. Booking restores the prior setting before touching seats and maps only acquisition's lock-not-available SQLSTATE to 503. Expected contention, canceled requests and unexpected database failures remain distinct. [PostgreSQL Read Committed](https://www.postgresql.org/docs/18/transaction-iso.html#XACT-READ-COMMITTED) · [PostgreSQL lock timeout](https://www.postgresql.org/docs/18/runtime-config-client.html)

The replay row stores bounded typed creation fields and links to the Booking reservation through a local foreign key. Its deferred constraint rejects an incomplete row at commit. EF tracks the model's table, check constraints and indexes. The deferred trigger is migration SQL and is tested separately against the database. [PostgreSQL constraint triggers](https://www.postgresql.org/docs/18/sql-createtrigger.html)

## Future payment confirmation

Phase 1 returns a rejection when an already confirmed reservation is submitted again. With at-least-once delivery, the same trusted payment operation may reach Booking more than once. Future processing should durably bind the reservation to a stable payment operation identity and its confirmation result. A replay of that trusted operation can reuse the recorded result. A different payment for the same reservation needs reconciliation and a separate resolution, even if the seat was already booked. An expired reservation with a captured payment needs compensation, such as a void or refund with its own operation identity. Payment binding and payment-specific confirmation behavior belong in the Payments and Inbox phase.

## Captured PostgreSQL statements

The integration test command log masked parameter values. The separately numbered parameter sets belong to their own statements.

```sql
INSERT INTO booking.reservation_idempotency
    (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
VALUES (@p0, @p1, @p2, @p3, @p4, clock_timestamp())
ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING
```

```sql
UPDATE booking.reservation_idempotency
SET completed_at_utc = clock_timestamp(), reservation_id = @p0, screening_id = @p1,
    seat_ids = @p2, original_created_at_utc = @p3, original_expires_at_utc = @p4
WHERE actor_id = @p5 AND operation = @p6 AND idempotency_key = @p7
  AND completed_at_utc IS NULL
```

The first statement precedes seat locks. The second runs after the guarded inventory update. The transaction commits only after the store confirms exactly one completion row was affected.

## Review and remediation

| Finding | Resolution |
| --- | --- |
| Direct store callers could bypass header validation | Check the key grammar before opening a transaction. The database enforces the same key grammar. |
| An incomplete marker could be persisted by an accidental early commit | PostgreSQL checks completion when the transaction tries to commit. A deliberately incomplete transaction fails and leaves no row. |
| A nullable column could let the completion check evaluate to SQL unknown | The completed branch explicitly requires every replay field and bounds the seat array to 1–20 entries. |
| Key waiting could overwrite the existing seat lock timeout | The store restores the connection's previous setting before locking inventory. |
| Full expiration batches could starve retention | The worker runs a bounded cleanup in a separate scope on every enabled poll. |
| The first QA draft did not prove the injection and lock boundaries | The remediated tests distinguish client loss and post-commit failure, observe database lock waits and cancellation, and assert state on both sides of the completion failure. The original migration test explicitly targets the original schema. |

## Verification report

The Phase 1 baseline at `9e0146f0e829894e638ca910c3524c3160b0b6b9` passed all 178 tests, including 54 PostgreSQL tests. The baseline was built before Phase 2 code changes. A detached WSL server shut down when its foreground session ended during the first attempt. A dedicated foreground wait kept the otherwise disposable service available for the successful baseline and final runs.

| Case | PostgreSQL and HTTP evidence |
| --- | --- |
| A · Sequential | One reservation and one replay record persisted. The retry returned the identical creation JSON and Location. |
| B · Concurrent | Twelve requests reached a blocked scoped key before release. All returned 201 for one reservation, with one reservation-seat link and one completed replay record. |
| C · Mismatch | Changing only the seats or only the screening returned `Booking.Idempotency.FingerprintMismatch` with 409. The other screening acquired no reservation. |
| D · Canonical order | The reversed two-seat request replayed the identical creation representation and Location. One reservation and two links persisted. The unit test froze the version 1 hash against an independently computed byte vector. |
| E · Scope | The same key created independent holds for two actors. A completed row in another operation scope with the same actor and key coexisted with the Booking row. |
| F · Pre-business failure | A trigger failed the reservation insert after the claim. A fresh query found zero claim, reservation, and link rows. The identical retry succeeded. |
| G · Post-mutation failure | The completion trigger verified the held seat and its link were already visible in the transaction, then raised the intended fault. The response was 500. The database had no remaining claim, reservation or link, and the seat was Available. A retry succeeded. |
| H · Response loss | The test discarded the successful HTTP response. A fresh HTTP scope recovered the committed reservation ID and expiration with the original key. |
| I · Post-commit exception | A test-only EF interceptor threw after PostgreSQL acknowledged a real commit. The first request returned 500. A fresh host replayed the exact committed ID and original creation and expiry timestamps. Actual database-network acknowledgement loss was outside this test. |
| J · Seat conflict | Phase 1's 24 requests with different keys still produced one owner and 23 conflicts. A losing key left zero records and could be reused with a changed request for another available seat. |
| K · Restart | A replacement Host and scope returned the original creation representation from PostgreSQL after disposing the first host. |
| L · Expired replay | After the worker released the expired hold, replay returned the original Held creation JSON. The seat stayed Available and no new reservation was created. |
| M · Input | HTTP covered missing, duplicate, malformed and oversized keys, malformed bodies, duplicate seats, and the existing Phase 1 validation. PostgreSQL also rejected a malformed persisted key. |
| N · Retention | Two aged records and one recent record tested the batch limit. Cleanup selected one aged key per call, preserved the recent key and left the reservations and inventory unchanged. A deleted key then created a reservation for an available seat. |
| O · Cancellation and contention | PostgreSQL showed the canceled follower leave the uniqueness wait before the five-second timeout while the winner was still seat-blocked. The winner committed once, and a fresh request replayed it. A separate lock timeout returned 503 and left no claim or hold. |

The new Booking migration applied from empty and upgraded a populated Phase 1 schema. It preserved the existing reservation, seat link, ownership and timestamps. Rolling it back in the disposable fixture and reapplying also preserved those records. The test exercised the local replay foreign key and commit-time rejection of incomplete claims. Phase 1 reservations have no backfilled replay keys.

### Lease and fencing experiment

The experiment used PostgreSQL 18.7 and a separate test-only schema. It staged one claim transaction per race and observed all eight competing connections blocked behind it before releasing it. PostgreSQL prepared the expired timestamp. After all connections from the first stage were closed, the durable work item still showed Processing.

| Observation | Result |
| --- | --- |
| Initial claim | 1 winner, fencing token 1 |
| Takeover | 1 winner, fencing token 2 |
| Stale owner | 0 rows changed by completion, 0 by renewal |
| Current owner | 1 row renewed, 1 completed, final state Completed |

The experiment establishes fencing for SQL writes that enforce owner and token. Provider calls need a provider-side request identity or reconciliation.

### Changed areas

- Booking Application and Presentation add the request key, validation and fingerprint to the reservation command and POST.
- Booking Infrastructure adds the scoped store workflow, worker retention, mapped replay record, and `20261210144910_DurableReservationIdempotency` migration and snapshot.
- Integration tests add HTTP replay, failure and cancellation cases, migration verification and the isolated lease experiment. The existing Booking test harness supplies distinct keys for Phase 1 requests. Unit tests add a fingerprint vector.
- The database guide, architecture, progress, and reusable guidance record the transaction and operational rules. The Persian guide includes captured SQL, experiment evidence and 26 interview answers. [Persian engineering guide](../education/PHASE-02-IDEMPOTENCY.fa.md)

### Final quality gate

| Check | Result |
| --- | --- |
| Restore and build | Passed with 0 build warnings and 0 errors. |
| Database-independent filter | 126 passed (73 unit, 27 architecture, 26 integration). |
| PostgreSQL filter | 72 passed, including all 54 Phase 1 database tests. |
| Complete solution | 198 passed (73 unit, 27 architecture, 98 integration), zero skipped. |
| Migration consistency | EF reported no pending model changes in Catalog, Scheduling or Booking. The generated idempotent Booking script included the deferred check. |
| Package vulnerability audit | NuGet Audit enabled in all mode. The transitive scan reported no known vulnerable packages from the configured sources. |
| Working tree | `git diff --check` passed. The Phase 1 migration files were preserved. |

**APPROVED for Phase 2 laboratory use.** Verification used only fixture-owned disposable databases on the isolated WSL PostgreSQL server. The retry window lasts 24 hours from recorded completion. Deleting a retained row or rolling back the migration ends its replay guarantee. Physical cleanup depends on the enabled worker. The actor remains an educational identity and payment event binding belongs to a later phase.
