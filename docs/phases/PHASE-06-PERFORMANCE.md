# Phase 6 · Performance, observability, and resilience

Status: **CONDITIONAL, local final quality gate passed**. Unit, architecture, real PostgreSQL, RabbitMQ, migration, package-audit, Compose, CI workflow, build, restore, and whitespace checks passed. Inbox receipts remain intentionally unbounded because message contracts have no replay-age limit and those rows enforce message-identity conflict detection. PostgreSQL commit-acknowledgement loss was not injected because the isolated DB container has no traffic-shaping utility or `NET_ADMIN` capability.

## Delivered

- Added reproducible k6 workloads and a resource-capped, digest-pinned disposable PostgreSQL 18.7 / RabbitMQ 4.3.6 / API 10 / k6 2.4.0 Compose environment in `perf/`. It seeds 400 deterministic seats and never uses the development services.
- Added conditional OpenTelemetry export in `ObservabilityRegistration.cs`: ASP.NET Core, HttpClient, runtime, MassTransit, Npgsql traces, Npgsql/custom meters, and structured log records. OTLP is opt-in, trace sampling defaults to 5%, and HTTP metrics use route templates. Custom instruments cover module Outbox backlog/age and publication, Payment reconciliation backlog, and Payment/Fulfillment consumer latency.
- Added opt-in published Outbox cleanup. The worker deletes only rows in `published` state older than 30 days, in bounded transactions using PostgreSQL time and `FOR UPDATE SKIP LOCKED`. A filtered index supports the scan. Pending, processing, and failed messages are preserved; cleanup is disabled by default.
- Changed Booking idempotency acquisition to read an existing claim first. An absent claim still uses the unique key / `ON CONFLICT` path to serialize concurrent first-time requests. A trigger-based PostgreSQL test prevents a redundant replay insert; the concurrent first-claim regression passed.

```mermaid
sequenceDiagram
    participant API as ASP.NET API
    participant DB as Module PostgreSQL schema
    participant OB as Outbox worker
    participant MQ as RabbitMQ
    participant IN as Subscriber Inbox
    API->>DB: Business state + Outbox in one transaction
    OB->>DB: Claim due row with lease/fence
    OB->>MQ: Publish stable message ID (outside DB transaction)
    MQ-->>IN: At-least-once delivery
    IN->>DB: Deduplicate identity + apply module effect atomically
    API-->>API: Metrics, traces and logs when OTLP endpoint is configured
```

## Measurements

The baseline and final runbook reports record the host, image digests, limits, fixture, workloads, percentiles, and durable checks. With the final instrumented API, the 5-minute read soak completed 293,981 requests at 979.9 req/s (P50 1.84 ms / P95 2.80 ms / P99 3.29 ms). The 20-VU, 60-second read stress completed 88,950 requests at 1,482.4 req/s (P50 10.09 / P95 34.73 / P99 66.11 ms). Fifty disjoint reservations all succeeded. A 5-VU hot-seat run had one winner and 47,169 expected conflicts, with zero unexpected errors. Exact replay returned the same reservation 66,204 times. Five Payment-to-Booking completion runs all finished; P95 latency to captured payment plus confirmed Booking was 1.65 seconds. Ticketing issuance and exact seat sets were verified separately after the run; their latency was not measured.

The direct replay after-measurement left `pg_stat_user_tables.n_tup_ins` unchanged at 101,900, with 71 live claims and 19,988,480 bytes in the idempotency relation. This supports removal of the measured replay insert amplifier; it does not establish a general latency improvement. The availability plan on this single 400-seat fixture was a sequential scan with 0.479 ms execution, so no index was added. Outbox backlog aggregates are refreshed once per polling pass (1 second by default); Payment backlog is refreshed once per batch, with a 2-second idle poll by default. These aggregate query costs were not measured at representative growing-table sizes. No index or polling change is justified without controlled `EXPLAIN (ANALYZE, BUFFERS)` and worker-query timing over increasing row counts. The final bounded 20-VU read sample briefly reached about 201% API CPU and 143% PostgreSQL CPU (each capped at 2 CPUs); memory stayed below 200 MiB. These are local lab measurements, not capacity claims.

The optional collector received actual trace and structured-log batches. `/metrics` showed route-template request counters, Npgsql operation histograms and pool counts, Outbox backlog/age, and Payment reconciliation gauges. After load quiesced, all three instrumented Outboxes had zero backlog; the Npgsql pool showed 6 idle and 0 used connections at one scrape, with maximum 100.

## Recovery and limits

In the disposable stack, RabbitMQ was stopped before admitting one reservation. Its durable Booking Outbox row (`01a271a4-c154-73d4-806c-1ebdff9093fd`) stayed pending across an API restart. After RabbitMQ returned, that same ID was published on attempt 3 and processed once by Fulfillment; the database contained one reservation. The final workload check also found five new Payment-to-Booking processes, five issuances, exactly one ticket for each reserved seat, all 142 Booking and 20 Payments Outbox rows published, 162 processed Fulfillment signals, and zero database deadlocks.

Inbox records are retained indefinitely. Booking `(consumer,message_id,event_type,version,fingerprint)`, Fulfillment `(message_id,fingerprint)`, Payment confirmation `(message_id,payment_id)`, and simulator webhook `(gateway,notification_id,attempt_id)` preserve both duplicate recognition and conflicting identity rejection. There is no maximum delayed-redelivery age. Expiring these identities after an arbitrary 30 days would remove a correctness check. A bounded replay contract and delayed-replay tests, or an explicitly approved tombstone policy, are required before Inbox cleanup. This remains a storage-growth limitation.

PostgreSQL network-level loss of the commit acknowledgement was not simulated: `tc` is absent and the disposable container has no `NET_ADMIN`; a network disconnect would not deterministically target the post-commit/pre-ack window. The RabbitMQ outage experiment does not cover this failure mode. The stack uses simulated gateways, local resource limits, and disposable credentials; it establishes neither production capacity nor deployment readiness.

## Verification

- `dotnet restore CinemaTicket.slnx -p:NuGetAuditMode=all` passed. Solution Release build passed with 0 warnings and 0 errors. After test-only migration assertion/recovery determinism corrections, `CinemaTicket.IntegrationTests` Release build also passed with 0 warnings and 0 errors.
- Full Release tests passed **253/253 with zero skips**: 73 Unit, 32 Architecture, 26 infrastructure-independent Integration, 100 PostgreSQL Integration, and 22 RabbitMQ Integration. PostgreSQL and RabbitMQ ran against the disposable Phase 6 services; tests create isolated PostgreSQL databases. Separate TRX files are under `TestResults/phase6-final/`.
- All six EF contexts (Catalog, Scheduling, Booking, Payments, Ticketing, Fulfillment) reported no pending model changes. The transitive NuGet audit reported no vulnerable packages in 34 projects.
- Repository and Phase 6 performance Compose files passed `docker compose config --quiet` with disposable placeholder values. `actionlint` 1.7.7 passed `.github/workflows/ci.yml`. `git diff --check` passed after the documentation updates.
- No hosted GitHub Actions result is claimed: the work is local and remains uncommitted/unpushed.

Conditional readiness is limited to the documented indefinite Inbox identity retention and the untested PostgreSQL commit-ack-loss experiment. Local validation is complete; Phase 7 has not started.
