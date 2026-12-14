# Phase 7 — Final engineering audit

Status: **COMPLETE FOR EDUCATIONAL SCOPE**. This does not claim production readiness. Phase 6 hosted CI passed on the resume commit before Phase 7 began: [GitHub Actions run 49216844134](https://github.com/sbeigi/CinemaTicket/actions/runs/49216844134). Phase 6's recorded local gate was 253/253 tests with zero skips, six clean EF model checks and a clean transitive package audit. Phase 7's full local gate is recorded below and in `docs/EXECUTION-STATE.md`.

## Audit coverage

| Area | Reviewed implementation | Result and boundary |
| --- | --- | --- |
| Modular Monolith, DDD, CQRS, DI | Project/assembly dependency tests, typed dispatcher and module registrations | No Critical or High boundary defect demonstrated in this review. Architecture tests cover static project and compiled assembly edges, not arbitrary runtime extension loading. |
| PostgreSQL concurrency and transactions | Booking reservation/expiration store, Catalog aggregate Revision, Outbox and reconciliation claims, module migrations/snapshots | Phase 6 verified all six EF snapshots and real PostgreSQL scenarios. The network-level post-commit/pre-ack failure is not tested. |
| Durable idempotency | Booking claim lookup, unique first-claim path, transaction and replay snapshot | Phase 6 PostgreSQL tests covered replay insert suppression and concurrent first claims. Existing 24-hour retry behavior is documented in Phase 2. |
| Outbox, Inbox, contracts, routing | Shared Outbox SQL, Host routes, Booking/Fulfillment/Payment consumers and migrations | At-least-once delivery with transactional local effects is implemented. Indefinite Inbox retention is a known storage limitation because contract replay age is unbounded. |
| Payment reconciliation and failover | Simulated gateway ledger, stable operation IDs, worker and process-local circuit registry | Unknown outcomes reconcile against the original operation. A shutdown during half-open probe could strand its gate; fixed in Phase 7 and covered by deterministic tests. No real provider or cross-host breaker is included. |
| Saga, compensation, Ticketing/refunds | Fulfillment process manager, durable effects, refund and Ticketing stores | Module-local commits and retryable compensation are implemented; no cross-module atomic commit is claimed. Load benchmark latency had been mislabeled as including Ticketing; documentation now separates verification from timing. |
| Lease, fencing, restart | Shared Outbox, Booking expiration and Fulfillment worker state | Lease expiry enables recovery; owner/fence predicates reject stale writes. Phase 6 observed RabbitMQ outage and API restart recovery. |
| Security and operations | Error boundary, configuration, CI, Compose, k6, telemetry registration | No production identity or payment integration is present. k6 workload controls and TRX handling had review findings; addressed in this phase. Explicit migrations remain operator managed. |

## Findings and disposition

| ID | Severity | Finding | Disposition |
| --- | --- | --- | --- |
| PERF-01 | Medium | A metric write or observable collection failure could escape into worker code or fail a collection callback. | Fixed with `TelemetryGuard` around Outbox counters and Outbox/Payment observable callbacks; focused unit tests cover thrown measurement and enumeration failures. Durable work does not depend on telemetry. |
| PERF-02 | Low | Backlog aggregation query cost and poll frequency needed evidence before optimization. | Evaluated: Outbox aggregates refresh each polling pass (1 s default); Payment backlog refreshes once per batch and idles at 2 s by default. Existing 400-seat availability plan was 0.479 ms sequential scan. No backlog scaling measurement justifies a speculative index or poll change; required follow-up measurements are documented. |
| PERF-03 | Medium | Circuit breaker lacked deterministic concurrent/open/half-open coverage; shutdown could strand half-open admission. | Fixed by releasing an abandoned probe on worker cancellation. Added deterministic tests for open cooldown, single concurrent half-open probe, successful reset, failed probe reopen, and shutdown release. Focused tests passed 7/7. |
| PERF-04 | Medium | k6 thresholds did not abort early and scenario load inputs were not uniformly bounded. | Fixed with abort-on-failure thresholds, bounded VUs (1–20), duration-based workload limit (1 s–5 min), bounded finite E2E iterations, and bounded E2E polling values and max duration. |
| PERF-05 | Medium | Tracked TRX files expose workstation username, host and absolute source paths. | Removed the five generated TRX artifacts from the working tree and added `**/TestResults/**` to `.gitignore`. No Git history was rewritten. Reproducible counts, commands and hosted CI artifact upload remain. |
| PERF-06 | Low | Phase 6 prose described Payment-to-Booking completion time as Payment-to-Booking-to-Ticketing latency. | Corrected phase and performance reports: timing ends at captured Payment plus confirmed Booking; Ticketing is verified separately after the workload and latency is not measured. |

## Known limitations accepted

Inbox identity receipts remain indefinitely; no unsafe expiry was introduced. PostgreSQL post-commit/pre-ack loss remains untested because the disposable database image has no `tc` and does not have `NET_ADMIN`; no privileged infrastructure was added to force this experiment. See [KNOWN-LIMITATIONS.md](../KNOWN-LIMITATIONS.md).

## Final quality gate

- Audited restore and fresh-copy Release build passed. Local C# Dev Kit integration reported read-only ProjectData cache warnings (18 in the workspace build and 34 in the fresh-copy build); there were zero source compile errors.
- **260/260 tests passed with zero skips:** 80 Unit, 32 Architecture, 26 infrastructure-independent Integration, 100 PostgreSQL, 22 RabbitMQ. Phase 7 TRX outputs are outside tracked files under `/tmp/cinematicket-phase7-results/`.
- All six `dotnet ef migrations has-pending-model-changes` checks passed. Transitive NuGet Audit found no vulnerable packages across 34 projects.
- Root and performance Compose configurations passed. actionlint 1.7.7 and the pinned k6 2.4.0 script inspections passed. `git diff --check` passed.
- Reproduction was checked from a fresh source copy under `/tmp/cinematicket-phase7-clean`. The full Phase 7 gate was run once after integration; no Phase 6 benchmark suite was repeated.

## Bounded audit correction for `8d668da`

- Backlog reads in Outbox and Payment reconciliation now use `TelemetryGuard.ReadBacklogAsync`. Query/metric failures are isolated from the subsequent durable claim/process path; shutdown cancellation still propagates. The focused regression proves a failing read permits the worker continuation and that cancellation is preserved.
- `ScreeningCreatedConsumer`, `PaymentCapturedConsumer`, and `FulfillmentConsumer` now guard histogram recording in `finally`, so telemetry exceptions cannot replace processing outcomes or mask handler exceptions.
- Corrected Saga sequence to show `PaymentCapturedConsumer` → `ResolveCapturedPaymentHandler` → Booking confirmation → `PaymentBookingResolvedV1` → Fulfillment. Clarified that idempotency keys are scoped by actor/operation/key and fingerprints; different actors may reuse a key.
- Documented that readiness checks Catalog connectivity only and that screening overlap is not prevented. Removed tracked `CinemaTicket-review.tar.gz`.
- Verification on this correction: focused `TelemetryGuardTests` passed **4/4**, and `dotnet build CinemaTicket.slnx -c Release --no-restore` passed with **0 warnings and 0 errors**.
