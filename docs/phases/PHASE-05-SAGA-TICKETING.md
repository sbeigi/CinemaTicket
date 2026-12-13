# Phase 5 · Saga, compensation, and Ticketing

Status: **APPROVED locally**, 2026-12-14. The complete local quality gate passed. Hosted GitHub Actions was not run because this work remains uncommitted and unpushed.

## Delivered workflow

The end-to-end lab workflow is Reservation → simulated Payment → payment-bound Booking confirmation → Ticketing, with compensation to a simulated refund when Booking rejects or confirms too late. Fulfillment is the durable process manager; it coordinates module-owned commits and does not create a cross-module database transaction.

- `Booking` owns reservation confirmation and exposes the confirmed reservation/payment/seat read contract used by Ticketing.
- `Payments` owns captured intents, Booking disposition, refund claim and completion, and its provider simulator receipt. The `DurablePaymentRefunds` migration adds payment-owned refund persistence.
- `Ticketing` owns its issuance and ticket rows. The initial Ticketing migration creates `ticket_issuances` and `tickets` in the `ticketing` schema.
- `Fulfillment` owns `processes`, `jobs`, and `inbox` in the `fulfillment` schema. `InitialFulfillment` adds payment and operation uniqueness, state/job checks, and a due-work index. No cross-module foreign keys are introduced.

`FulfillmentProcess` validates the state transitions. `FulfillmentStore.ObserveAsync` commits Inbox receipt, process transition, and newly scheduled job in one PostgreSQL transaction. A fingerprint mismatch or conflicting fact is rejected without leaving a receipt. The process binds a payment identity and a single effect/operation identity. Capture and Booking disposition may arrive in either order; duplicate MessageIds are checked against their fingerprint.

The worker claims due work using `FOR UPDATE SKIP LOCKED`, PostgreSQL `clock_timestamp()`, a lease owner, and an incrementing fence. It commits the claim before invoking another module. Completion re-locks the job and requires matching owner, fence, and an unexpired lease. Retry keeps the process pending and applies bounded exponential backoff with jitter; permanent rejection moves it to `ReviewRequired`.

Ticketing independently reads Booking confirmation for the same payment and the current reserved seat IDs. It commits the issuance and all tickets together. A replay returns `AlreadyIssued` only when operation, reservation, payment, and the exact seat set match. Refund similarly persists a Payments-owned claim before its simulator call; a separate durable simulator receipt makes timeout-after-effect recovery repeatable with the same refund identity.

The API host declares independent queues for reservation events, payment capture confirmation, and payment disposition. Fulfillment consumes the existing reservation and disposition routes while preserving other subscribers. Delivery is at least once; Inbox handles message replay and destination-owned operation identities handle repeated business effects. There is no global ordering or exactly-once broker guarantee.

## Focused correctness evidence

The focused Fulfillment coverage is in `FulfillmentPostgresTests.cs` and `FulfillmentBrokerTests.cs`.

| Scenario | Observed durable result |
| --- | --- |
| Duplicate and out-of-order facts | One process/job; duplicate MessageId/fingerprint is idempotent; incompatible payment fact leaves no Inbox receipt. |
| Concurrent first-time signals | Eight callers race before process creation; one process and one job, eight Inbox receipts, expected pending state. |
| Expired lease takeover | Second owner receives the next fence; stale owner's completion leaves state pending; current owner can finish. |
| Payment through Booking to tickets | One issuance and two tickets for two reserved seats; persisted seat IDs exactly equal the reserved IDs; operation IDs agree. |
| Late capture to refund | One durable refund and one simulator refund effect; refund and Fulfillment operation IDs agree. |
| Downstream commit before Saga completion failure | A test trigger fails terminal Fulfillment persistence after Ticketing commits. Restart and lease takeover finish the process using the same operation ID, leaving one issuance and two tickets. |

## Final local quality gate

- `dotnet restore CinemaTicket.slnx -p:NuGetAuditMode=all` and Release build passed; build reported 0 warnings and 0 errors.
- Full Release solution tests passed **251/251 with zero skips**: 73 unit, 32 architecture, and 146 integration tests. The integration suite used the isolated PostgreSQL 18.7 and RabbitMQ 4.3.6 services. The existing focused real-broker scenarios also passed, including the Saga recovery case.
- `dotnet package list --project CinemaTicket.slnx --no-restore --vulnerable --include-transitive` reported no vulnerable packages across 34 projects.
- `dotnet ef migrations has-pending-model-changes` passed for Catalog, Scheduling, Booking, Payments, Ticketing, and Fulfillment; every context reported no pending model changes.
- `docker compose config --quiet` passed with disposable placeholder configuration. `actionlint` 1.7.7 passed against `.github/workflows/ci.yml` in an ephemeral container.
- `git diff --check` passed after documentation updates.

The full test command used a shared TRX filename across solution test projects; VSTest overwrote the file per project. The per-project pass totals above are from that single command's output; the retained integration TRX records the 146 integration cases. No hosted CI result is claimed.

## Limitations and readiness

This is an educational simulator, not a real payment integration. Authentication, operational tooling for manual review, bounded Inbox/Outbox retention, dedicated circuit-breaker stress, and network-level PostgreSQL commit-acknowledgement loss are outside this phase and remain recorded laboratory limitations. Local Compose and migration checks establish reproducibility/model consistency, not production deployment approval or capacity.

Phase 5 is ready for Phase 6. Phase 6 is not started by this report.
