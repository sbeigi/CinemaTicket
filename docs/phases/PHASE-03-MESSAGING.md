# Phase 3 · Reliable messaging

**Phase readiness · APPROVED for the local laboratory**

Scheduling and Booking commit module-owned Outbox events with their business writes. Booking commits its Inbox identity and inventory effect together. The Release solution passed 226 tests with zero failures and zero skips, including 17 exercises using real RabbitMQ and PostgreSQL. Hosted GitHub Actions execution remains pending.

## Execution checkpoint

Baseline `96a5f10813830f11912185ae0eb8c6797f5a89bf` matched HEAD and the starting working tree was clean. The Phase 2 approval reported 198 passing tests, including 72 PostgreSQL tests.

| Work | Owner | Files |
| --- | --- | --- |
| Integration contracts and Booking use case | Luna Medium | Scheduling and Booking Contracts, Booking Application event workflow |
| Local transaction and migration ownership | Luna Medium | Scheduling and Booking Infrastructure |
| Acceptance tests and CI | Luna High | Tests and GitHub Actions |
| Shared Outbox, RabbitMQ, integration and reporting | Technical Lead | Building Blocks Infrastructure, Host, central packages, Compose and docs |

Contract definitions feed business transaction changes, the transport adapter and acceptance tests. The shared PostgreSQL Outbox model feeds the two module migrations and the polling worker. The combined code and executable tests feed independent review and the final verification gate.

Scheduling and Booking retain separate transactional data ownership. Scheduling publishes the complete immutable seat snapshot. Booking reuses its inventory initialization rules inside the same transaction that inserts the Inbox record. RabbitMQ delivery is at least once.

The first session implemented the contracts, module-specific writes, custom Outbox relay and Inbox, MassTransit adapter, both migrations, recovery test scaffolding, CI and a Persian guide draft. Booking migration is `20261210195739_MessagingOutboxInbox` and Scheduling migration is `20261210195746_TransactionalOutbox`. The API build reported zero warnings and errors. The transitive package audit reported zero advisories.

The first Sol review identified PostgreSQL timestamp precision, failed EF saves leaving tracked Outbox inserts, handling of MassTransit mandatory returns, duplicate-consumption test synchronization, shared test database interference, and CI configuration gaps. The first RabbitMQ recovery run failed all four tests with waits timing out after transport failures. This is a superseded verification baseline.

The resumed session recreated dedicated PostgreSQL and RabbitMQ instances on loopback ports 55436 and 55673. Docker Hub returned HTTP 502 during initial provisioning, so the broker image came from the Docker Official Images mirror on ECR Public. The three active Luna assignments own QA and CI, module persistence and migrations, and Persian education. The technical lead owns transport, relay tests, integration and this report.

The resumed Sol review verified the mandatory-return and acknowledgement paths against the pinned source. The sender now gives `MessageUrnAttribute` a suffix so MassTransit adds its own prefix, and the consumer checks the reserved type, version and source fields in the payload. All seven focused recovery tests passed against PostgreSQL 18.7 and RabbitMQ 4.3.6. They covered HTTP during network isolation, mandatory return, lease recovery after cancellation, actual completion-update failure followed by duplicate processing, two concurrent hosted publishers, and out-of-order delivery. An independent broker restart experiment recovered the same persistent message and ID from a durable queue on a retained test volume.

Local implementation, scoped acceptance checks and review are complete. The work remains in the working tree on the Phase 2 baseline. Resume any later verification from the recorded TRX results. The outstanding hosted check starts when an authorized push or pull request triggers GitHub Actions.

## Transaction ownership and wire contract

| Producer or consumer | Local commit |
| --- | --- |
| Scheduling create | One EF save persists the screening, seat snapshot and Outbox row. The mapper constructs `ScreeningCreatedV1` from the aggregate and normalizes the event time to PostgreSQL microsecond precision. |
| Booking reserve | One explicit transaction commits the seat hold, reservation, replay result and `ReservationCreatedV1` Outbox record. Successful key replay returns the stored result before reaching event insertion. |
| Booking expire | One explicit transaction commits reservation expiration, seat release and `ReservationExpiredV1`. |
| Booking consume | One Read Committed transaction claims the Inbox identity, shares the HTTP inventory write path, marks the Inbox complete and commits. A verified duplicate completes without repeating the inventory effect. |

The contracts carry stable message ID, logical type and version, source, UTC occurrence time, correlation, optional causation and business identity. Correlation follows the screening or reservation ID. Current operations have no reliable upstream message ID, so their causation fields are empty. The transport uses the explicit URN `urn:message:cinematicket:integration-envelope-v1`. V1 accepts unknown additive JSON fields, and the Inbox fingerprint projects the known V1 payload fields. Freeze that projection for V1 and version incompatible changes. The type and version are separately checked against the stored Inbox identity.

Scheduling sends the full enabled-seat snapshot. Message size grows with enabled seats, and a single delivery supplies everything Booking needs without contacting Scheduling. Booking uses the snapshot's existing identity checks for both ingestion paths and retains seat ownership already present in inventory. Domain event collections are outside this flow. These use cases map business writes explicitly and leave pending domain events alone. Pending events would need a defined durable mapping and a post-commit lifecycle before a future implementation could drain them.

## PostgreSQL relay and recovery

Claim statements select ready pending rows or expired processing rows with `FOR UPDATE SKIP LOCKED`, increment attempts and fencing tokens and commit before network I/O. Partial indexes serve both eligible state branches. A separate bounded statement retires exhausted leases. Completion, retry and renewal lock the identified row and check the current owner, fencing token, state and unexpired lease against PostgreSQL's clock. The worker claims up to one concurrency wave at a time per schema and polls with scoped stores and per-publication transport scopes.

```sql
-- Scheduling instance of the claim update. The production command returns publication metadata.
WITH candidates AS (
    SELECT message_id FROM scheduling.outbox_messages
    WHERE attempt_count < @maximum AND (
        (state = 'pending' AND next_attempt_at_utc <= statement_timestamp())
        OR (state = 'processing' AND lease_expires_at_utc <= statement_timestamp())
    )
    ORDER BY CASE WHEN state = 'pending' THEN next_attempt_at_utc ELSE lease_expires_at_utc END, message_id
    LIMIT @batch
    FOR UPDATE SKIP LOCKED
)
UPDATE scheduling.outbox_messages AS message
SET state = 'processing', lease_owner = @owner, lease_expires_at_utc = clock_timestamp() + @lease,
    attempt_count = attempt_count + 1, fencing_token = fencing_token + 1
FROM candidates WHERE message.message_id = candidates.message_id;
```

The test run emitted these Booking commands with redacted parameters.

```sql
INSERT INTO booking.inbox_messages
    (consumer, message_id, event_type, contract_version, payload_fingerprint, received_at_utc, processed_at_utc)
VALUES (@p0, @p1, @p2, @p3, @p4, clock_timestamp(), NULL)
ON CONFLICT (consumer, message_id) DO NOTHING;

UPDATE booking.inbox_messages SET processed_at_utc = clock_timestamp()
WHERE consumer = @p0 AND message_id = @p1 AND processed_at_utc IS NULL;
```

The defaults are a one-second poll, up to 24 claims per module per pass, four parallel publications, a five-second application publish deadline and a 30-second lease. The lease must exceed the deadline by at least four seconds. Publication starts immediately for each claim in a wave, so the worker does not need lease renewal. If completion stalls past expiry, a new owner can republish. A former owner loses authority even when its broker request eventually succeeded.

Ten durable acquisition attempts are allowed per recovery cycle. Transport failure, connection loss, timeout, negative confirmation and mandatory return preserve the message ID and schedule a PostgreSQL retry with exponential backoff and jitter. The nominal delay caps at 120 seconds before jitter. Unknown publish outcome can produce a duplicate. Invalid stored routes or JSON become terminal immediately. The shared registry accepts only declared event/version pairs. Confirmed publication followed by failed completion remains recoverable by lease expiry.

An operator can inspect a terminal row, correct the routing or broker condition and requeue that exact identity using `PostgresOutbox.RequeueAsync` or the equivalent parameterized update. Require one affected row and confirm the operation in the run log. Select the module schema explicitly and bind the observed ID and fencing token.

```sql
-- psql variables are supplied from the inspected terminal row.
UPDATE scheduling.outbox_messages
SET state = 'pending', attempt_count = 0, next_attempt_at_utc = clock_timestamp()
WHERE state = 'failed'
  AND message_id = :'message_id'::uuid
  AND fencing_token = :'fencing_token'::bigint;
```

The database has no automatic Outbox or Inbox cleanup. Review storage pressure and broker replay reach before deleting records. A removed Inbox identity can be accepted again if a delayed message arrives. The inventory marker still prevents overwriting seat ownership, and future consumers may have different effects. A Booking HTTP idempotency retention policy applies only to the corresponding HTTP records.

## RabbitMQ transport

MassTransit.RabbitMQ 8.5.12 targets .NET 10 and is distributed under Apache 2.0. RabbitMQ.Client resolves to 7.2.2 under Apache 2.0 or MPL 2.0. The open-source RabbitMQ server uses MPL 2.0 and is pinned to 4.3.6 in Compose and CI. The v8 and community broker artifacts meet the lab's requirements without a paid dependency. The commercial MassTransit 9 line and direct RabbitMQ.Client were considered. The former would introduce subscription terms. The latter leaves connection recovery, acknowledgement and error middleware to the application. [Pinned transport package](https://www.nuget.org/packages/MassTransit.RabbitMQ/8.5.12) · [RabbitMQ.Client 7.2.2](https://www.nuget.org/packages/RabbitMQ.Client/7.2.2) · [MassTransit versions and licensing](https://massient.com/) · [RabbitMQ server license](https://github.com/rabbitmq/rabbitmq-server/blob/v4.3.6/LICENSE) · [RabbitMQ releases](https://www.rabbitmq.com/release-information)

The default Scheduling exchange is `cinematicket-booking-screening-created-v1-events`. It is explicitly bound to the durable Booking receive endpoint. Booking reservation events route to the durable `cinematicket-booking-screening-created-v1-reservation-events` queue, which is available for inspection and later consumer work. Booking's receive endpoint defaults to four concurrent deliveries and prefetch eight. Connection credentials come from configuration. Compose binds AMQP and management ports to loopback.

The transport awaits the mandatory send of a persistent message with publisher confirmation and tracking enabled. MassTransit enables `AwaitAck` by default, surfaces mandatory returns and wraps broker NACKs. Reconnect attempts inside one send share its cancellation deadline. A successful confirm establishes broker acknowledgement and mandatory routing. The receiver's pipeline completion governs consumer acknowledgement separately. [MassTransit channel creation](https://github.com/MassTransit/MassTransit/blob/v8.5.12/src/Transports/MassTransit.RabbitMqTransport/RabbitMqTransport/RabbitMqConnectionContext.cs#L43-L49) · [MassTransit mandatory returns](https://github.com/MassTransit/MassTransit/blob/v8.5.12/src/Transports/MassTransit.RabbitMqTransport/RabbitMqTransport/RabbitMqChannelContext.cs#L49-L83) · [Dispatch and acknowledgement](https://github.com/MassTransit/MassTransit/blob/v8.5.12/src/MassTransit/Transports/ReceivePipeDispatcher.cs#L47-L72) · [RabbitMQ confirmation semantics](https://www.rabbitmq.com/docs/confirms)

Consumer retries run in the same MassTransit delivery with delays of 250 ms and one second. Permanent contract and business validation failures bypass those retries and route directly to the MassTransit `_error` queue. Unhandled envelopes can route to `_skipped`. Broker redelivery after a channel failure is a fresh delivery. Delayed broker redelivery is absent from this flow. RabbitMQ dead-letter exchanges are broker policies for broker outcomes such as reject, expiry or delivery limit. Manual replay follows triage and must retain message identity. The scope of a durable attempt count is application acquisitions, which can include multiple AMQP sends.

Multiple hosts, claim batches, retries and consumers can reorder events. The out-of-order test published a newer eligible row before an older row deferred for retry and later delivered both. Snapshot initialization is independent across screenings and guarded by immutable snapshot identity per screening. Future process flows can use per-aggregate versions, sequencing, partitioning or durable process state when their business invariants require it.

## Operational signals

Run the following query for each module to inspect lag and terminal failures. The oldest unpublished age includes terminal rows. Inspect the failed count alongside it when assessing active relay health.

```sql
SELECT
    count(*) FILTER (WHERE state = 'pending') AS pending,
    clock_timestamp() - min(occurred_at_utc) FILTER (WHERE state <> 'published') AS oldest_unpublished_age,
    count(*) FILTER (WHERE state = 'pending' AND attempt_count > 0) AS retry_backlog,
    count(*) FILTER (WHERE state = 'processing' AND lease_expires_at_utc <= clock_timestamp()) AS expired_leases,
    count(*) FILTER (WHERE state = 'failed') AS failed
FROM scheduling.outbox_messages;
```

The Outbox meter exposes `outbox.publish.confirmed` and `outbox.publish.failed`. The Booking meter exposes `inbox.duplicates` and `inbox.processing.duration` in milliseconds. RabbitMQ management reports ready and unacknowledged depth for the Booking endpoint, its `_error` queue and the reservation event queue. In the default vhost the queue endpoint is `GET /api/queues/%2F/{queue}`. Scale and throughput require a separate measured workload.

## Acceptance evidence

| Case | Verification boundary |
| --- | --- |
| A — Atomic Scheduling Outbox | Scheduling HTTP integration tests inject Outbox and business insert failures separately and verify rollback. A successful request persists the screening, its enabled seats and the event. |
| B — HTTP to Booking | Actual Screening HTTP creation flows through PostgreSQL Outbox and RabbitMQ to a committed Inbox and inventory. A separate test initializes manually, places a hold and receives the event with the hold intact. |
| C — Broker outage | The HTTP API created the screening while a test-owned TCP relay could not reach RabbitMQ. PostgreSQL recorded a failed publish attempt. Opening the relay let the original event reach inventory. |
| D — Claim failure recovery | A claim remains Processing until the test advances the persisted lease into the past. A new owner acquires it with the next fence. |
| E — Confirmed publication followed by failed completion | A PostgreSQL trigger rejected the completion update. A sequence observed the trigger despite rollback. Restarted delivery kept the original ID, reached the duplicate path and left the original inventory row version intact. |
| F — Fencing | The former owner received false from completion, retry and renewal after transfer. The current owner could finish. |
| G — Concurrent publishers | Two hosted workers with independent scopes and owner IDs confirmed eight distinct rows using batches of one. Each row recorded one attempt and initialized one inventory. The store-level test separately exercised larger bounded claims. |
| H — Concurrent duplicate consumers | PostgreSQL advisory locking held the first Inbox insert while the second waited on the unique key. The real broker test delivered the same ID twice into overlapping consumer calls. One Inbox record and one inventory effect survived. |
| I — Failure before consumer commit | PostgreSQL rejected the inventory insert after Inbox acquisition. The store test checked both effects absent before retry. The broker test used a one-shot trigger and observed successful MassTransit retry. |
| J — Commit before ACK | One test threw after commit and observed an in-delivery retry return duplicate. A separate test paused the consumer after commit, waited for publisher completion and closed the live TCP relay before the consumer could return. A restarted host observed the original broker delivery with `Redelivered=true`, returned duplicate and retained the original inventory row version. |
| K — Poison handling | RabbitMQ delivered an unsupported integration envelope. MassTransit routed it to the `_error` queue while a valid subsequent envelope reached Booking. A separate mandatory publish to an unbound exchange recorded `broker-rejected`. |
| L — Identity conflict | The store and real-broker tests reused a processed ID with modified seat metadata. Booking returned `Booking.Inbox.IdentityConflict` and retained the original inventory. Unsupported type or version is a permanent contract failure before the store. |
| M — Restart durability | Recovery tests restarted the ASP.NET processing host with durable pending or claimed rows. A separate RabbitMQ 4.3.6 container restart with a retained volume recovered a durable queue and the same persistent message ID and payload. |
| N — Booking idempotency and expiration | Matching HTTP replay left one creation event. Outbox insert faults rolled back new reservations and expiration separately. Retrying expiration committed one event and released the seat. Actual RabbitMQ received a persistent reservation-created event with its original ID. |
| O — Migration | Fresh isolated databases applied the Catalog, Scheduling and Booking histories. Phase 2 upgrade retained the Screening snapshot, held reservation and completed idempotency key. The migration test verified indexes and constraints and replayed the historical key without synthesizing a new event. |
| P — Shutdown and cancellation | The worker stopped at the idle poll boundary. Cancellation interrupted the claim operation while a table lock blocked its first statement. Host shutdown canceled a test transport during publish and another host recovered the claim. A real RabbitMQ delivery reached Booking's inventory insert and waited on a PostgreSQL advisory lock. A linked token canceled the active transaction. Both writes rolled back and an in-delivery retry committed exactly one effect. |

## Review and ownership

The initial and resumed independent reviews both used explicit `gpt-6.2-sol` High overrides. The initial contracts and education, persistence, and test agents used `gpt-6-luna` Medium, Medium and High. The resumed agents used Luna Medium for persistence and education and Luna High for tests. No more than three subagents ran concurrently. The root acted as technical lead with the session's assigned model and no override. Root model and reasoning settings could not be independently verified.

| Finding | Remediation |
| --- | --- |
| Submicrosecond timestamps could disagree with the JSON payload after a PostgreSQL round trip | Normalize the persisted and serialized Scheduling occurrence time together. HTTP-to-broker tests read the actual Outbox payload. |
| Failed EF saves could leave a later reused scope holding uncommitted additions | Clear tracked objects after inserts using the established Booking path. Scheduling clears its tracker after save. The same-scope regression verifies one reservation and event after failure and retry. |
| MassTransit rejected a wire URN with the prefix duplicated | Supply the stable suffix to the v8 attribute. Real-broker delivery now exercises serialization and consumption. |
| A successful completion test could precede the intended database failure or second consumer | Observe the fault via a PostgreSQL sequence and await the duplicate outcome explicitly. |
| Mandatory returns use MassTransit exceptions | Recognize `MessageReturnedException` and wrapped broker failures. The broker test observes the persisted rejection code. |
| App and schema changes introduced new architecture edges and historical migration expectations | Add the shared Infrastructure dependencies to the declared and compiled allowlists. Protect transport assembly boundaries and preserve historical migration checks. |
| CI needed credentials for Compose, a pinned EF tool, startup configuration and distinct TRX paths | Set disposable CI-only values, restore the local tool, pass the test connection to EF and run separate discovery filters. |
| A Release run exposed Windows Event Log disposal and immediate-stop races in the restart fixtures | Keep test logging on the console, wait for the bus to start before exercising the intended shutdown boundary, and return normally when an Outbox polling delay is canceled. |

The independent reviewer found no remaining critical or high production-code issues in the reviewed transaction, fencing and transport changes. Architecture tests cover declared project references and compiled references under the allowlists. They do not assert runtime dependency resolution through reflection.

## Scope and remaining verification

- The phase uses an opt-in API-hosted worker, a versioned explicit transport envelope and one durable reservation-event queue for future consumers. The default broker is a single local node.
- The Scheduling upgrade preserves existing screenings. Creating a new screening generates an event, while historical screenings remain available to the existing synchronous inventory route.
- The application has no automatic archival or replay job. Terminal Outbox recovery uses the individual row's fencing token, and MassTransit error replay requires operator review.
- Broker availability, mandatory return, controlled pre-ACK disconnect, durable queue recovery and PostgreSQL fault recovery have executable evidence. Broker NACK mapping, AMQPS and host process termination at an instruction boundary were reviewed without dedicated fault injection.
- The shutdown recovery tests begin with a started bus. The exact overlap between initial MassTransit startup and API host shutdown remains outside those tests.
- The GitHub workflow passed local static validation and its restore, build, test, audit, EF and Compose commands were exercised locally. GitHub-hosted runner execution remains unverified until an authorized push or pull request triggers the workflow.
- A future payment confirmation must bind a stable payment operation identity. Current Booking confirmation retains the Phase 2 behavior for already-confirmed reservations.

## Changed file groups

| Area | Files |
| --- | --- |
| Shared Infrastructure | `OutboxMessage.cs`, `PostgresOutbox.cs`, `OutboxPublisher.cs`, `RabbitMqOutboxTransport.cs` and the project file |
| Scheduling | `ScreeningCreatedV1.cs`, `Registration.cs`, DbContext, project references, `TransactionalOutbox` migration and model snapshot |
| Booking | Two event contracts, `ScreeningCreatedWorkflow.cs`, application and persistence DI, `BookingStore.cs`, Inbox consumer/entity/EF configuration, DbContext, project references, `MessagingOutboxInbox` migration and model snapshot |
| Host and tooling | `Program.cs`, `MessagingRegistration.cs`, `Directory.Packages.props`, `compose.yaml`, `.env.example`, local EF tool manifest and GitHub workflow |
| Verification | Architecture allowlists, historical migration assertions, PostgreSQL fixture wiring, Scheduling atomicity tests, Outbox and Inbox persistence tests, RabbitMQ failure and delivery tests |
| Documentation | This report, local infrastructure guide and the [Persian guide with 30 interview questions](../education/PHASE-03-MESSAGING.fa.md) |

## Local verification

The verification date is 2026-12-12. Restore and build used .NET SDK 10.0.405. The infrastructure gates used PostgreSQL 18.7 and RabbitMQ 4.3.6 in dedicated loopback containers. Local evidence is under `%TEMP%/cinematicket-phase03-final-a5c5c6f61b25415395d807deb38c09fd`.

| Gate | Command and result |
| --- | --- |
| Dependency restore | `dotnet restore CinemaTicket.slnx -p:NuGetAuditMode=all` passed. |
| Release build | `dotnet build CinemaTicket.slnx -c Release --no-restore` passed with zero warnings and errors. |
| Database-independent | `dotnet test CinemaTicket.slnx -c Release --no-build --filter "Category!=Database&Category!=Messaging"` passed 126 tests (73 unit, 27 architecture, 26 integration). |
| PostgreSQL-only | `dotnet test tests/CinemaTicket.IntegrationTests -c Release --no-build --filter "Category=Database&Category!=Messaging"` passed 83 tests. |
| RabbitMQ | `dotnet test tests/CinemaTicket.IntegrationTests -c Release --no-build --filter "Category=Messaging"` passed 17 tests using RabbitMQ and PostgreSQL. |
| Full Release solution | `dotnet test CinemaTicket.slnx -c Release --no-build` passed 226 tests (73 unit, 27 architecture, 126 integration), zero failures and zero skips. |
| Transitive NuGet audit | `dotnet package list --project CinemaTicket.slnx --no-restore --vulnerable --include-transitive` reported no advisories across the 22 projects. |
| EF migration consistency | `dotnet tool restore` and `dotnet ef migrations has-pending-model-changes --configuration Release --no-build` passed for Catalog, Scheduling and Booking with the API startup project. |
| Compose and workflow | `docker compose config --quiet` passed with disposable environment values. `actionlint` 1.7.7 passed. GitHub-hosted CI remains unverified. |
| Diff integrity | `git diff --check` passed. New text files passed trailing-whitespace checks. HEAD remains at the baseline. |
