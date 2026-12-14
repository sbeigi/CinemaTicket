# راهنمای آموزشی · Booking.Infrastructure

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S00 — نقشه کلی سیستم و مسیر خرید بلیت](../../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — [BookingStore.cs](BookingStore.cs)
- [S07 — DI Lifetime، Scope و مرز HTTP](../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — [BookingRegistration.cs](BookingRegistration.cs)
- [S08 — EF Core Mapping و Migration مستقل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — [BookingDbContext.cs](BookingDbContext.cs)
- [S09 — MVCC و Isolation Level در PostgreSQL](LEARN-S09-mvcc-isolation.fa.md) — [BookingDbContext.cs](BookingDbContext.cs), [BookingStore.cs](BookingStore.cs)
- [S10 — Row Lock، ترتیب قفل و Deadlock](LEARN-S10-row-locks-deadlocks.fa.md) — [BookingDbContext.cs](BookingDbContext.cs), [BookingStore.cs](BookingStore.cs)
- [S11 — رزرو اتمیک، Confirm و Expiration](LEARN-S11-booking-atomicity-expiry.fa.md) — [BookingExpirationWorker.cs](BookingExpirationWorker.cs), [BookingStore.cs](BookingStore.cs), [ConfirmedReservationForTicketingReader.cs](ConfirmedReservationForTicketingReader.cs), [ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)
- [S12 — Optimistic Concurrency، Constraint و Query Shape](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) — [BookingDbContext.cs](BookingDbContext.cs)
- [S13 — Idempotency Key، Scope و Fingerprint](LEARN-S13-idempotency-fingerprint.fa.md) — [BookingDbContext.cs](BookingDbContext.cs), [BookingStore.cs](BookingStore.cs)
- [S14 — Durable Claim، Retry و Commit Uncertainty](LEARN-S14-durable-claim-replay.fa.md) — [BookingDbContext.cs](BookingDbContext.cs), [BookingExpirationWorker.cs](BookingExpirationWorker.cs), [BookingStore.cs](BookingStore.cs)
- [S16 — زمان معتبر، Cleanup و Replay Horizon](LEARN-S16-cleanup-time-horizon.fa.md) — [BookingExpirationWorker.cs](BookingExpirationWorker.cs), [BookingStore.cs](BookingStore.cs)
- [S17 — Transactional Outbox و Dual-write Problem](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — [BookingStore.cs](BookingStore.cs)
- [S19 — Inbox، Duplicate و پیام ناسازگار](LEARN-S19-inbox-duplicates.fa.md) — [BookingStore.cs](BookingStore.cs), [ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)
- [S21 — Payment Intent، Unknown Outcome و Failover](../../Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — [ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)
- [S26 — Benchmark، Query Plan و بهینه‌سازی مبتنی بر شواهد](LEARN-S26-benchmark-query-plan.fa.md) — [BookingStore.cs](BookingStore.cs)
- [S28 — Fault Isolation، Telemetry Guard و تحلیل بازیابی](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — [ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)

## راهنمای پوشه‌های زیر

- [Messaging](Messaging)
- [Persistence](Persistence)
