# Phase 6 performance report

## Baseline environment

- Revision: `597f2ca9cad8ba5dc390f70e5d66cf991fb3e827` (before Phase 6 instrumentation).
- Host: Windows 10.0.26300 with WSL2 Linux 6.18.58.1; Intel i5-12400, 6 cores/12 threads. Docker Engine 29.7.2, 12 CPUs and about 7.63 GiB available.
- Resource limits: API 2 CPU/2 GiB, PostgreSQL 2 CPU/2 GiB, RabbitMQ 1 CPU/1 GiB, k6 1 CPU/1 GiB.
- Images: `mcr.microsoft.com/dotnet/aspnet:10.0@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7`; PostgreSQL `18.7-alpine3.25@sha256:28d7b78a525431923d3d0131e6c35b0daea76c6f05d764fecfadc72f6203e607`; RabbitMQ `4.3.6-management@sha256:54cb013d76cd1fd6c0a0708f34062ad61c452bb6f016b434c6c33f1a765d2b58`; k6 `2.4.0@sha256:d41bb79cd8de5a7ad619b53570e3712633e8bff0937010a5c6c57a4747e7a276`. API runtime container used .NET 10.0; SDK `10.0.405`.
- Fixture: isolated Compose project `cinematicket-phase6-baseline`; a single Scheduling screening with 400 deterministic seats, imported into Booking. No development database or broker was used. k6 accessed the API over the Compose network (`http://api:8080`).

## Baseline results

| Workload | Load | Completed operations | Throughput | P95 | Outcome |
| --- | --- | ---: | ---: | ---: | --- |
| Availability | 5 VUs, 60 s | 81,209 reads | 1,353.3 req/s | 7.55 ms | 0 failed HTTP requests |
| Availability stress | 20 VUs, 60 s | 89,896 reads | 1,498.1 req/s | 50.89 ms | 0 failed HTTP requests |
| Availability soak | 2 VUs, 5 min | 277,962 reads | 926.5 req/s | 3.04 ms | 0 failed requests; 0 database deadlocks |
| Disjoint booking | 5 VUs × 10 unique seats | 50 reservations | 149.2 req/s during the finite run | 226.36 ms | 50/50 reservations succeeded |
| Hot-seat contention | 5 VUs, 60 s | 45,053 writes | 750.9 req/s | 27 ms | 1 reservation; 45,052 expected conflicts |
| Mixed read/write | 5 VUs × 10 iterations | 50 operations | 832.8 req/s during the finite run | 13.83 ms | 38 reads and 12 unique reservations succeeded |
| Idempotency replay | 5 VUs, 60 s | 75,595 replays | 1,259.9 req/s | 9.42 ms | Every replay returned the same reservation ID |
| Payment-to-Booking completion | 5 concurrent iterations | 5 payments | 5 completed | 2.65 s completion latency | All captured and Booking-confirmed; post-run SQL separately verified exactly 5 ticket rows and exact reserved-seat sets. Latency excludes Ticketing issuance. |
| Post-change hot-seat | 20 VUs, 30 s | 27,757 attempts | 924.9 req/s | 65.98 ms | p50 14.58 ms, p99 82.75 ms; 1 expected success and 27,756 expected conflicts |

The k6 thresholds were HTTP failure rate under 2%, request p95 under 1 second, zero unexpected application errors, and async Payment/Booking completion p95 under 90 seconds. All retained runs passed. The 5-minute soak transferred 14 GiB of response data (48 MiB/s average). Snapshot samples showed API CPU near its 2-CPU cap and PostgreSQL at up to about 1.75 CPU; memory stayed below 200 MiB for both. These are sampled container figures, not full-run peaks.

## Durable effects and database observations

After the baseline workloads quiesced, PostgreSQL showed 71 published Booking outbox rows, 10 published Payments outbox rows, 81/81 processed Fulfillment Inbox signals, zero pending Payments jobs, and zero incomplete reservation-idempotency claims. Five Payment-to-Booking processes produced five ticket issuances and five tickets; the reserved and ticketed seat sets were equal. The latency ends at Booking confirmation; Ticketing issuance was verified separately after the workload and is excluded from timing. There were no blocked database locks or deadlocks in the final snapshot.

For the availability query over 400 rows in this one-screening fixture, PostgreSQL used a sequential scan plus a 49 KiB in-memory quicksort (8 shared-buffer hits, 0.479 ms execution). This dataset is too small to establish a multi-screening index choice. The CPU-limited API and PostgreSQL snapshots, not the sub-millisecond query plan, are the leading bottleneck signals for the next controlled comparison. The k6 harness and SQL checks are in [the runbook](LOAD-TEST-RUNBOOK.md); raw k6 logs and summary JSON remain under `%TEMP%\cinematicket-p6\results` because they are local experiment artifacts.

The replay run exposed a storage-write amplifier: 75,595 exact replays left 71 live idempotency claims but PostgreSQL counted 101,900 tuple insert attempts. The table occupied 19 MiB, including a 12 MiB primary-key index, even though autovacuum had removed the dead tuples. `BookingStore.AcquireIdempotencyClaimAsync` now reads existing claims before attempting an insert for an absent key. A trigger-based PostgreSQL test rejects any insert for an existing replay key and passed; the concurrent first-claim test also passed.

After publishing the change, the same 5-VU/60-second replay case returned the expected reservation ID 74,982/74,982 times, with zero HTTP failures and zero unexpected errors. Throughput was 1,249.6 req/s and p95 9.1 ms versus 1,259.9 req/s and p95 9.42 ms before the change. This run's `n_tup_ins` remained 101,900, live rows remained 71, and relation size remained 19,988,480 bytes, so the replay workload added no measured tuple inserts or relation growth. The small throughput/p95 difference is not evidence of a latency improvement; the measured result is elimination of replay insert amplification without an observed replay latency regression.

The optional OTLP collector was started with the rebuilt API. A scrape after the replay workload contained the ASP.NET route-template counter for 74,982 reservation requests, Npgsql connection count (6 idle, 0 used at scrape, pool maximum 100), database operation histograms, Outbox backlog count/age for Booking, Payments, and Scheduling (all zero after quiescence), and Payment reconciliation pending/running/age metrics. Collector logs recorded exported trace and structured-log batches. The route metric contained the route template rather than the request's concrete screening/reservation path.

For restart recovery, the isolated RabbitMQ container was stopped and one reservation was admitted. PostgreSQL showed one pending `Booking.ReservationCreated` Outbox row (`message_id=01a271a4-c154-73d4-806c-1ebdff9093fd`). The API was restarted while RabbitMQ remained unavailable; the same row remained pending with the same message ID. After RabbitMQ returned, that row reached `published` on attempt 3 and the Fulfillment Inbox recorded the same message ID as processed. A direct database check found exactly one matching reservation. This demonstrates durable Outbox recovery across API restart and broker unavailability for the exercised Booking-to-Fulfillment event; it does not prove every broker failure mode.

A separate bounded hot-seat sample used 20 VUs for 30 seconds against one initially available seat, then repeated with a fresh available seat to collect P99. In the first run, 21,216 attempts produced one reservation and 21,215 expected conflicts, with p95 83.09 ms. PostgreSQL samples taken during the contention showed 0–9 lock-waiting sessions / ungranted locks; after the run, `pg_stat_database.deadlocks` remained 0. The P99 profile from the second equivalent run was 27,757 attempts at 924.9 req/s, p50 14.58 ms, p95 65.98 ms, p99 82.75 ms, one success and 27,756 expected conflicts. This contention is expected for one seat and does not imply similar disjoint-seat latency.

## Retention and experiment limits

Published Outbox rows are eligible for cleanup after 30 days, only after successful publication, in bounded repeatable batches. The worker is disabled by default and enabled only in the disposable performance Compose stack. Pending, processing, and failed rows are never removed. The focused real-PostgreSQL retention test verified old published deletion, batch limits, repeat safety, and preservation of recent published, non-published, and Inbox rows.

Inbox receipts are intentionally retained indefinitely for now. Booking, Fulfillment, and Payments use their Inbox keys/fingerprints to reject reuse of a message identity with changed content; RabbitMQ delivery contracts currently impose no maximum delayed-redelivery age. A 30-day Inbox TTL would silently remove that conflict check for late messages, and there is no tested finite replay horizon. The four receipt identities include Booking `(consumer,message_id,event_type,version,fingerprint)`, Fulfillment `(message_id,fingerprint)`, Payments booking confirmation `(message_id,payment_id)`, and simulator webhook `(gateway,notification_id,attempt_id)`. The webhook receipt has no timestamp. This leaves Inbox row growth unbounded; safe bounding requires an explicit maximum replay contract plus delayed-replay tests or a permanent identity-tombstone design. No rows were deleted.

PostgreSQL commit-acknowledgement loss was not fault-injected. The isolated PostgreSQL container has no `tc` binary and `HostConfig.CapAdd` is null (no `NET_ADMIN`); disconnecting the container/network would not reliably target the window after server commit but before client acknowledgement. The measured RabbitMQ outage/API-restart experiment exercises broker recovery, not PostgreSQL commit uncertainty. Do not interpret it as commit-ack-loss evidence.

Three early attempts are excluded: one used `host.docker.internal`, which was not resolvable inside this WSL Compose network; one mixed-write run reused actor/idempotency identities from the prior disjoint run; and the first hot-seat run reused those same identities. Booking correctly rejected changed requests in the latter two cases, so both were repeated with unique actor prefixes. The harness now uses the Compose API service name and each write run has its own actor prefix. Neither excluded attempt is counted as a product failure.

## Final comparison

The final workload set ran sequentially on the instrumented Release API using the same isolated Compose resource caps and 400-seat fixture. k6 export included median (P50), P95, and P99. Low sample counts for finite write workloads make their tail percentiles indicative only.

| Workload | Baseline | Final | Final P50 / P95 / P99 | Final business outcome |
| --- | --- | --- | --- | --- |
| Availability, 5 VUs/60 s | 1,353.3 req/s; P95 7.55 ms | 1,221.1 req/s | 2.78 / 8.80 / 35.69 ms | 73,273 reads, 0 unexpected errors |
| Availability stress, 20 VUs/60 s | 1,498.1 req/s; P95 50.89 ms | 1,482.4 req/s | 10.09 / 34.73 / 66.11 ms | 88,950 reads, 0 unexpected errors |
| Availability soak, 2 VUs/5 min | 926.5 req/s; P95 3.04 ms | 979.9 req/s | 1.84 / 2.80 / 3.29 ms | 293,981 reads, 0 unexpected errors |
| Disjoint booking, 50 unique seats | 50/50; P95 226.36 ms | 50/50; 293 req/s finite-run rate | 10.26 / 51.37 / 55.00 ms | All 50 reservations succeeded |
| Hot-seat, 5 VUs/60 s | 750.9 req/s; P95 27 ms | 786.1 req/s | 3.98 / 18.30 / 45.32 ms | 1 success, 47,169 expected conflicts |
| Mixed, 50 operations | 832.8 req/s; P95 13.83 ms | 663.3 req/s finite-run rate | 3.35 / 13.40 / 21.76 ms | 38 reads and 12 reservations succeeded |
| Exact replay, 5 VUs/60 s | 1,259.9 req/s; P95 9.42 ms | 1,102.8 req/s | 2.29 / 10.17 / 49.52 ms | 66,204 exact replays, no extra idempotency inserts |
| Payment-to-Booking completion, 5 concurrent | 5 completed; P95 2.65 s | 5 completed; P95 1.65 s | HTTP 8.38 / 87.12 / 87.54 ms; completion P50/P95/P99 1.65 s | All five captured and Booking-confirmed; post-run SQL verified five exact ticket sets. Ticketing latency is not measured. |

The replay comparison confirms the targeted database-write reduction, not a measured latency gain: the direct after run preserved `n_tup_ins=101,900`, 71 live claims, and 19,988,480-byte relation size while replaying 74,982 requests; the final mixed-traffic-era repeat preserved the same business result and had somewhat lower throughput than the pre-instrumentation run. The final API included optional tracing (5% sampling), metrics, and structured-log export, so the before/after timing differences also include instrumentation and shared-host variance. No speculative index/query changes were made: the only measured 400-seat availability plan was a 0.479 ms sequential scan with 8 shared-buffer hits.

Six snapshots during a bounded final 20-VU availability load showed API CPU briefly at 199–201% of its 2-CPU cap and PostgreSQL at 137–143% of its 2-CPU cap; memory was about 176–190 MiB for API and 105 MiB for PostgreSQL. The request profile was 1,031.3 req/s, P50 7.36 ms, P95 72.69 ms, P99 83.01 ms, with zero HTTP failures/unexpected errors. The five-minute soak remained stable, and the test database recorded zero deadlocks. These are local measurements only; do not derive production capacity or maximum-user claims from them.

The final sequential workloads preserved the measured invariants: all 50 disjoint reservations succeeded; hot-seat had one winner; every replay returned the same reservation; five new Payment-to-Booking processes completed and, in a separate post-run database check, produced five issuances and exactly one ticket for each reserved seat; all 142 Booking and 20 Payments Outbox rows were published; 162 Fulfillment Inbox signals were processed; and the isolated database ended with zero deadlocks. The benchmark latency excludes Ticketing issuance.
