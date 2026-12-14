# راهنمای آموزشی · Messaging

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S15 — Lease، Fencing Token و صف کار PostgreSQL](LEARN-S15-lease-fencing.fa.md) — [PostgresOutbox.cs](PostgresOutbox.cs)
- [S16 — زمان معتبر، Cleanup و Replay Horizon](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) — [OutboxRetentionWorker.cs](OutboxRetentionWorker.cs), [PostgresOutbox.cs](PostgresOutbox.cs)
- [S17 — Transactional Outbox و Dual-write Problem](LEARN-S17-transactional-outbox.fa.md) — [OutboxMessage.cs](OutboxMessage.cs), [PostgresOutbox.cs](PostgresOutbox.cs)
- [S18 — RabbitMQ، MassTransit و Publisher Confirm](LEARN-S18-rabbitmq-publisher-confirm.fa.md) — [OutboxPublisher.cs](OutboxPublisher.cs), [PostgresOutbox.cs](PostgresOutbox.cs), [RabbitMqOutboxTransport.cs](RabbitMqOutboxTransport.cs)
- [S20 — Outbox Worker، Retry و بازیابی Broker](LEARN-S20-worker-retry-recovery.fa.md) — [OutboxPublisher.cs](OutboxPublisher.cs), [OutboxRetentionWorker.cs](OutboxRetentionWorker.cs), [PostgresOutbox.cs](PostgresOutbox.cs)
- [S26 — Benchmark، Query Plan و بهینه‌سازی مبتنی بر شواهد](../../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) — [PostgresOutbox.cs](PostgresOutbox.cs)
- [S27 — OpenTelemetry، Correlation و Cardinality](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — [OutboxPublisher.cs](OutboxPublisher.cs), [TelemetryGuard.cs](TelemetryGuard.cs)
- [S28 — Fault Isolation، Telemetry Guard و تحلیل بازیابی](LEARN-S28-fault-isolation.fa.md) — [OutboxPublisher.cs](OutboxPublisher.cs), [TelemetryGuard.cs](TelemetryGuard.cs)
