# Phase 6.1 load baseline runbook

These are bounded k6 workload definitions, not measured results. They target the existing Booking routes:

- `GET /api/v1/booking/screenings/{screeningId}/availability`
- `POST /api/v1/booking/screenings/{screeningId}/reservations` with `X-Actor-Id`, `Idempotency-Key`, and `{ "seatIds": ["<guid>"] }`

The `payment-ticket.js` workload drives the async slice through the supported APIs: it reserves a unique seeded seat, admits a payment with `POST /api/v1/payments/reservations/{reservationId}`, then polls `GET /api/v1/payments/{paymentId}` until `Status=Captured` and `BookingDisposition=Confirmed`. Admission is sufficient to start the enabled reconciliation worker and simulator; clients do not trigger capture directly. The script reports `payment_booking_completion_latency` from reservation creation through confirmed payment disposition. There is no ticket read API, so verify Ticketing issuance and exact seat set using post-run SQL/read-only inspection.

## Preconditions

Use the isolated `perf/compose.yaml` stack, not the developer Compose database. Publish the API into a local directory and set `PUBLISH_DIR` to that absolute path; start with a fresh performance Compose project name and disposable credentials. Apply module migrations to its dedicated database before seeding. For example, with UUID values for the screening and Scheduling identity fields (no Catalog rows or cross-module database references are required by this lab fixture):

```powershell
$publishPath = Join-Path (Get-Location).Path 'artifacts/api-publish'
dotnet publish src/Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj --configuration Release --output $publishPath
$env:PUBLISH_DIR = $publishPath
docker compose -p cinematicket-perf -f perf/compose.yaml up -d postgres rabbitmq
# Point every module at this disposable database before applying its owned migrations.
$connection = 'Host=localhost;Port=15433;Database=cinematicket_perf;Username=cinematicket_perf;Password=local-perf-only'
foreach ($module in 'Catalog','Scheduling','Booking','Payments','Ticketing','Fulfillment') { Set-Item -Path "Env:ConnectionStrings__$module" -Value $connection }
$env:CINEMATICKET_TICKETING_MIGRATIONS_CONNECTION_STRING = $connection
dotnet ef database update --project src/Modules/Catalog/Catalog.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context CatalogDbContext
dotnet ef database update --project src/Modules/Scheduling/Scheduling.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context SchedulingDbContext
dotnet ef database update --project src/Modules/Booking/Booking.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context BookingDbContext
dotnet ef database update --project src/Modules/Payments/Payments.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context PaymentsDbContext
dotnet ef database update --project src/Modules/Ticketing/Ticketing.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context TicketingDbContext
dotnet ef database update --project src/Modules/Fulfillment/Fulfillment.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context FulfillmentDbContext
# Then start the API with workers enabled by perf/compose.yaml.
docker compose -p cinematicket-perf -f perf/compose.yaml up -d api
$screening = '<new screening guid>'
$cinema = [guid]::NewGuid().ToString()
$auditorium = [guid]::NewGuid().ToString()
$movie = [guid]::NewGuid().ToString()
Get-Content perf/seed.sql | docker compose -p cinematicket-perf -f perf/compose.yaml exec -T postgres psql -U cinematicket_perf -d cinematicket_perf -v screening_id=$screening -v cinema_id=$cinema -v auditorium_id=$auditorium -v movie_id=$movie -v seat_count=100
Invoke-RestMethod -Method Post -Uri "http://localhost:18080/api/v1/booking/screenings/$screening/inventory"
```

The SQL seed inserts a screening and deterministic seat IDs into Scheduling, then prints those seat IDs. Save that output as the seed manifest. The Booking inventory endpoint imports the screening snapshot and seats. Select distinct IDs from that output for each write slot, and reserve a separate initialized screening/seat for replay preparation. Keep credentials local and performance data isolated; never point this stack at the developer database. Start the API only after migrations have been applied.

Supply screening and seat IDs already present in initialized inventory. Do not invent GUIDs or initialize inventory in a load script. Disjoint booking uses `per-vu-iterations` with 10 iterations per VU by default (`DISJOINT_ITERATIONS` must be 1–20): provide at least `VUS * DISJOINT_ITERATIONS` distinct unreserved seats. It assigns a new seat to each VU/iteration, so the bounded workload cannot consume a seat twice. Mixed uses 10 iterations per VU by default (`MIXED_ITERATIONS` must be 1–20); provide at least `VUS * MIXED_ITERATIONS` distinct unreserved seat IDs. Every write gets a unique seat slot; (VU + iteration) modulo 4 assigns one write per four iterations per VU. `payment-ticket.js` similarly uses `E2E_ITERATIONS` (1–20, default 1) per VU and requires `VUS * E2E_ITERATIONS` distinct unreserved seats. It is capped at 10 minutes, with 60-second async polling timeout per iteration. Give every write workload a unique `ACTOR_PREFIX` so durable idempotency keys cannot collide across runs. Give the payment workload a safe unique actor prefix and set `AMOUNT_MINOR`/`CURRENCY` to values supported by the fixture. Hot-seat uses one seeded seat and deliberately produces 409 conflicts. Idempotency replay requires a pre-existing completed request claim and reservation, with the same fixed `REPLAY_ACTOR`, `IDEMPOTENCY_KEY`, seat list, and `EXPECTED_RESERVATION_ID` on every iteration.

## Workloads and limits

To collect local OpenTelemetry, set `OTEL_ENDPOINT=http://otel-collector:4317`, start the optional `observability` profile, and recreate the API. The API exports sampled traces/logs and metrics only when this endpoint is configured; the default trace ratio is 5% and may be changed with `OTEL_TRACE_SAMPLE_RATIO`. Scrape `http://localhost:19464/metrics`; inspect the collector log for traces. Npgsql metrics include operation duration and pooled connection counts by `used`/`idle` state plus pool maximum. Without this setup, no telemetry exporter attempts a network connection.

```powershell
$env:OTEL_ENDPOINT = 'http://otel-collector:4317'
docker compose -p cinematicket-perf -f perf/compose.yaml --profile observability up -d otel-collector
docker compose -p cinematicket-perf -f perf/compose.yaml up -d --force-recreate api
Invoke-WebRequest http://localhost:19464/metrics
```

Scripts: `availability.js`, `disjoint-booking.js`, `hot-seat.js`, `idempotency-replay.js`, `mixed.js` (75% availability reads, 25% reservation writes), and `payment-ticket.js`. Set `BASE_URL`, `SCREENING_ID`, and workload-specific IDs using k6 `-e` options. Defaults are 5 VUs for 1 minute; disjoint defaults to 10 finite iterations per VU with a 5 minute maximum. Set `VUS` no higher than 20 and `DISJOINT_ITERATIONS` no higher than 20; the disjoint seat pool must contain at least their product in unique unreserved IDs. `DURATION` does not apply to that finite scenario. Set `DURATION` no longer than `5m` for duration-based scenarios; one baseline process at a time. `payment-ticket.js` uses finite per-VU iterations and a 10 minute maximum duration. Defaults abort the run as failed when unexpected errors occur, HTTP failure rate reaches 2%, or p95 latency reaches 1 second; the async completion p95 threshold is 90 seconds. The k6 HTTP callback treats 200, 201, 202, and 409 as expected HTTP statuses, so intended hot-seat 409s do not inflate `http_req_failed`; custom status classification still records them as `expected_conflict`. Disjoint and mixed classify 409 as unexpected. `request_success`, `read_success`, `reservation_success`, `replay_success`, `expected_conflict`, `payment_booking_completed`, `payment_booking_completion_latency`, and `unexpected_error` keep transport/read outcomes and business outcomes separate. Stop manually if the service or database becomes unhealthy.

Example (PowerShell; fill in actual fixture values):

```powershell
$env:BASE_URL = 'http://api:8080'
$env:SCREENING_ID = '<pre-seeded screening guid>'
$env:SEAT_IDS = '<comma-separated pre-seeded seat guids>'
$env:VUS = '5'
$env:DURATION = '1m'
$run = Get-Date -Format 'yyyyMMdd-HHmmss'
New-Item -ItemType Directory -Force "perf/k6/results/$run" | Out-Null
$results = (Resolve-Path "perf/k6/results/$run").Path
@{ startedUtc = (Get-Date).ToUniversalTime().ToString('o'); baseUrl = 'http://api:8080'; screeningId = $env:SCREENING_ID; seatIds = $env:SEAT_IDS; vus = $env:VUS; duration = $env:DURATION; script = 'availability.js'; k6Image = 'grafana/k6:2.4.0' } |
  ConvertTo-Json | Set-Content "perf/k6/results/$run/config.json"
docker compose -p cinematicket-perf -f perf/compose.yaml run --rm --volume "${results}:/results" k6 run --summary-export /results/summary.json -e BASE_URL=http://api:8080 -e SCREENING_ID=$env:SCREENING_ID -e VUS=$env:VUS -e DURATION=$env:DURATION /scripts/availability.js
```

The Compose k6 service pins `grafana/k6:2.4.0` and mounts `perf/k6` at `/scripts` read-only. The example adds a separate writable result mount for the current run; do not make the script mount writable. Use `http://api:8080` from k6 so traffic stays on the isolated Compose network. `perf/seed.sql` inserts a screening and deterministic screening seats into Scheduling; the Booking inventory endpoint imports that snapshot, so Catalog parent rows are not required for these workloads.

Capture the exact script name, supplied environment values (redact credentials; none are expected here), git revision, k6 version, database/broker versions, seed manifest, and before/after invariant queries with each run. Keep result files out of source control if they contain environment details.

## Durable invariant checks

Run read-only checks against the isolated PostgreSQL database after workload quiescence. Table names/columns can be confirmed from migrations before adapting queries to the deployed schema.

```sql
-- Flag inconsistent availability, current reservation owner, and reservation state.
SELECT i.screening_id, i.seat_id, i.availability, i.current_reservation_id,
       r.status
FROM booking.inventory_seats i
LEFT JOIN booking.reservations r
  ON r.screening_id = i.screening_id AND r.id = i.current_reservation_id
WHERE (i.availability = 0 AND i.current_reservation_id IS NOT NULL)
   OR (i.availability = 1 AND (r.id IS NULL OR r.status <> 0))
   OR (i.availability = 2 AND (r.id IS NULL OR r.status <> 1));

-- Duplicate identity is prevented by the composite primary key; inspect claims and verify
-- completed claims retain their immutable original result (including expired reservations).
SELECT operation, actor_id, idempotency_key, count(*)
FROM booking.reservation_idempotency
GROUP BY operation, actor_id, idempotency_key HAVING count(*) > 1;
SELECT actor_id, operation, idempotency_key, reservation_id, screening_id, seat_ids,
       created_at_utc, completed_at_utc
FROM booking.reservation_idempotency
WHERE completed_at_utc IS NULL OR reservation_id IS NULL OR screening_id IS NULL OR seat_ids IS NULL;

-- Outbox backlog and oldest pending age, by owning module.
SELECT 'booking' AS module, state, count(*) AS messages,
       max(clock_timestamp() - occurred_at_utc) FILTER (WHERE state = 'pending') AS oldest_pending
FROM booking.outbox_messages GROUP BY state
UNION ALL
SELECT 'payments', state, count(*),
       max(clock_timestamp() - occurred_at_utc) FILTER (WHERE state = 'pending')
FROM payments.outbox_messages GROUP BY state;
SELECT 'scheduling', state, count(*),
       max(clock_timestamp() - occurred_at_utc) FILTER (WHERE state = 'pending')
FROM scheduling.outbox_messages GROUP BY state;

-- Booking Inbox: event receipts not yet marked processed.
SELECT 'booking' AS module, consumer, count(*) AS receipts, count(*) FILTER (WHERE processed_at_utc IS NULL) AS unfinished
FROM booking.inbox_messages GROUP BY consumer;
SELECT 'fulfillment.inbox' AS inbox, count(*) AS receipts,
       count(*) FILTER (WHERE processed_at IS NULL) AS unfinished
FROM fulfillment.inbox;
-- Payments Inbox tables use their module-specific message/notification IDs and processed timestamps.
SELECT 'payments.booking_confirmation_inbox' AS inbox, count(*) AS receipts,
       count(*) FILTER (WHERE processed_at IS NULL) AS unfinished
FROM payments.booking_confirmation_inbox;
SELECT 'payments.simulator_webhook_inbox' AS inbox, count(*) AS receipts,
       NULL::bigint AS unfinished
FROM payments.simulator_webhook_inbox;

-- Every issued ticket set must equal the reservation's persisted seat set exactly.
WITH expected AS (
  SELECT reservation_id, array_agg(seat_id ORDER BY seat_id) AS seat_ids
  FROM booking.reservation_seats GROUP BY reservation_id
), actual AS (
  SELECT i.reservation_id, array_agg(t.seat_id ORDER BY t.seat_id) AS seat_ids
  FROM ticketing.ticket_issuances i
  LEFT JOIN ticketing.tickets t ON t.operation_id = i.operation_id
  GROUP BY i.reservation_id
)
SELECT coalesce(e.reservation_id, a.reservation_id) AS reservation_id,
       e.seat_ids AS reserved_seats, a.seat_ids AS ticketed_seats
FROM expected e FULL JOIN actual a USING (reservation_id)
WHERE e.reservation_id IS NULL OR a.reservation_id IS NULL OR e.seat_ids IS DISTINCT FROM a.seat_ids;
```

The inventory query follows `Booking.Domain.Reservation.cs`: Available/Held/Booked availability values are 0/1/2 and Held/Confirmed reservation statuses are 0/1. It joins the reservation using `inventory_seats.current_reservation_id`; valid availability ownership pairs are Available with no owner, Held with Held reservation, and Booked with Confirmed reservation. Reservation idempotency uniqueness comes from its `(actor_id, operation, idempotency_key)` primary key; the first query should return no rows, and the second exposes incomplete claims. Booking Inbox has `(consumer, message_id, event_type, contract_version, payload_fingerprint, received_at_utc, processed_at_utc)`. Payments `booking_confirmation_inbox` has `message_id`, `payment_id`, and non-null `processed_at`; `simulator_webhook_inbox` has only `gateway_index`, `notification_id`, and `attempt_id`, so it has no unfinished state. Compare inventory availability with the seed manifest, verify exactly one expected reservation for each successful seat claim, verify repeated replay returns the expected reservation identity, and verify Ticketing `ticket_issuances` and `tickets` contain the exact reserved seat set for each completed async iteration. Check pending/processing/failed outbox rows and oldest age before and after; investigate persistent growth or unprocessed Inbox rows. Never reset the local development database for this exercise.

No capacity or performance claim is made until a run has recorded its exact environment, seed set, results, and invariant checks.
