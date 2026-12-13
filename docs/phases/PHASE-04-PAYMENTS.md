# Phase 4 · Payments and gateway resilience

Status: APPROVED for the simulated Payments laboratory. Local gate completed on 2026-12-13.

| Acceptance area | Planned evidence |
| --- | --- |
| Payment admission | Actor-owned Booking quote, fixed amount/currency, one stable intent per reservation, compatible repeat, competing request rejection |
| Gateway operation | Three simulated strategies, durable operation identity allocated before call, independent simulator ledger, bounded timeout/retry and circuit breaker |
| Unknown result | Same gateway/key reconciliation after timeout, commit uncertainty or takeover. Failover only after a permanent operation-level guarantee of no charge |
| Atomicity | PostgreSQL state and Outbox commit together, authoritative time, lease/fence protects takeover, webhook identity replay deduplicated |
| Booking | Same payment confirmation replays, another payment conflicts, expired hold records a durable late charge disposition |
| RabbitMQ | Payment capture has a distinct durable subscriber queue. Preserve the existing reservation event inspection route for pending Phase 3 rows |
| Verification | Real disposable PostgreSQL and RabbitMQ, fault injection and regressions, architecture tests, audit, migration drift, Compose, CI syntax and whitespace |

One intent per reservation prevents concurrent charges under different request identifiers. Each gateway attempt has a stable provider operation ID. The simulator commits its decision in a separate database transaction, and local workers repeat that operation after unknown results. Reconciliation must be able to bypass a transient open circuit for an already ambiguous operation once the bounded cooldown elapses. An ambiguous operation remains on its current gateway. A confirmed capture is immutable and Booking's response is tracked separately so later compensation can recover from delayed delivery.

## Implementation and operational boundaries

- POST `/api/v1/payments/reservations/{reservationId}` admits an actor-owned hold at the fixed simulated price of 1,000 USD minor units. The reservation ID and actor identify the operation. Repetition returns the original immutable 202 acceptance. GET `/api/v1/payments/{paymentId}` reads current charge state and separate Booking disposition.
- `PaymentStore` claims one due job using `FOR UPDATE SKIP LOCKED`. It records the attempt, provider operation ID, lease, and fence before calling the independent simulator context. Completion re-locks the job, checks owner/fence and PostgreSQL time, and writes capture plus Outbox in one transaction.
- Each simulator commits an immutable operation receipt. An absent operation is sealed without a charge once its deadline passes. An existing capture can still be recovered after the deadline. Timeout after effects is an injected lost simulator response. Circuit breakers are process-local and durable job backoff is applied independently.
- The capture exchange routes to a dedicated durable confirmation queue. The disposition event uses a separately named durable queue. The existing reservation inspection queue and message identities are preserved. The current consumer commits Booking first, then Payments records the Inbox receipt, disposition and resolution Outbox together. A repeat reuses the bound payment identity. Recovery after extended delivery failure uses the broker error queue and operator replay with the original ID.
- No public webhook endpoint is exposed. The trusted lab interface verifies the simulator ledger and attempt, deduplicates notification identity, and wakes only an eligible job. Reconciliation owns the final transition.

## Ownership and review

The root owned Booking confirmation, Payments admission/store, the migrations, host creation and routing, broker verification, and integration. Luna High independently implemented simulator/worker/webhook and PostgreSQL regression coverage with exclusive ownership. Luna Medium wrote the [Persian education guide](../education/PHASE-04-PAYMENTS.fa.md), including 31 interview questions. Sol High independently reviewed the transaction boundaries, fences, and routing. Review led to explicit gateway deadline sealing, half-open probe limits, tracker reset after failed writes, and consumer-side duplicate evidence.

## Verification

- Audited restore, Release build, transitive NuGet vulnerability audit across 27 projects, and EF model consistency for Catalog, Scheduling, Booking, and Payments passed. Release build reported zero warnings and errors.
- The complete Release suite passed 238 tests with zero failures or skips. The totals were 73 unit, 29 architecture, and 136 integration tests. The gate used disposable PostgreSQL 18.7 and RabbitMQ 4.3.6 on loopback ports. TRX evidence is under `%TEMP%/cinematicket-p47-3e96d8edc7/phase4-gate`.
- PostgreSQL covers actor-scoped admission, fixed price, 12 concurrent admissions, transactional rollback and same-scope retry, gateway deadline sealing, failover through all three strategies, definitive decline, timeout after effect with takeover, webhook replays/conflicts, and Booking binding. New fixtures isolate expired holds and pending jobs from previous phases.
- Real RabbitMQ cases cover late delivery, worker restart, successful second consumption of the same capture ID, and an injected receipt failure after Booking commits. An injected Outbox insert failure leaves the simulator effect durable and both local capture and Outbox uncommitted. Lease recovery reuses the same operation ID and produces one capture record.
- Docker Compose validation, `actionlint`, `git diff --check`, and whitespace checks for new files passed. Hosted CI for these uncommitted changes has no run.

Dedicated half-open circuit stress and actual network-level PostgreSQL commit acknowledgement loss remain for resilience verification. Phase 5 owns business compensation and Ticketing.
