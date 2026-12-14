# Known limitations

This is an advanced engineering laboratory. These limits are part of the current evidence and must not be interpreted as production acceptance.

## Explicitly accepted laboratory limits

- **Inbox retention is indefinite.** Booking, Payments, and Fulfillment message identities and fingerprints are retained so duplicates and conflicting reuse remain detectable. Current contracts do not bound delayed redelivery age. Arbitrary expiry would weaken correctness. Cleanup requires a bounded replay contract with delayed-replay tests or an explicitly designed permanent tombstone policy.
- **PostgreSQL commit acknowledgement loss is untested.** The disposable database environment does not provide `tc` and `NET_ADMIN`; a generic network disconnect cannot reliably target the post-commit/pre-ack interval. RabbitMQ outage/restart tests do not establish this PostgreSQL behavior.
- **Payment providers are simulations.** There are no real payment credentials, external provider contracts, settlement operations, or provider-specific operational guarantees.
- **Identity is educational.** `X-Actor-Id` is caller-controlled and is not authentication or authorization.
- **Readiness covers Catalog connectivity only.** `/health/ready` verifies the Catalog database connection; it does not assert readiness of Scheduling, Booking, Payments, Ticketing, Fulfillment, or RabbitMQ.
- **Screening overlap is not prevented.** Scheduling does not reject overlapping screenings for the same auditorium. This is intentionally outside the minimal inventory slice and must not be inferred from seat snapshot behavior.
- **Circuit breaker state is process-local.** Multiple API instances can independently admit gateway calls. Database operation identity and reconciliation remain the durable safety boundary; this lab does not claim distributed breaker coordination.
- **Ticketing latency is not measured by the k6 payment workload.** The workload records reservation start until Payment is captured and Booking confirms. Ticket creation and exact seat sets were checked separately with post-run database queries.
- **Backlog aggregate query scaling is not characterized.** Outbox backlog and Payment reconciliation gauges query aggregate state on polling cycles. The measured 400-seat fixture did not establish cost on large tables; indexes and polling settings were not changed speculatively.
- **Capacity results are local only.** Phase 6 uses a resource-capped local Compose environment, simulated providers, one bounded fixture, and a particular host. No production capacity or SLO claim follows.
- **Schema migration is explicit.** The API does not automatically migrate production or development databases. Migration application and rollback require an operator command. Never reset a local development database without explicit authorization.
- **Catalog is intentionally incomplete.** It supplies persistence foundations and screening inventory inputs, not a commercial catalog management product.
- **No production deployment controls.** No production authentication, secrets platform, Kubernetes, high availability, backup/restore proof, or multi-region architecture is included.

## Evidence boundary

Phase 6's full local gate passed 253 tests with zero skips, all six EF models matched snapshots, transitive NuGet Audit reported no vulnerable packages across 34 projects, Compose and actionlint passed, and hosted CI run 49216844134 succeeded for the Phase 6 commit. Phase 7's local work and verification status are maintained in `docs/EXECUTION-STATE.md`. A passing test set covers only its encoded scenarios; it does not remove the limitations above.
