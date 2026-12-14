# راهنمای آموزشی · Booking

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S00 — نقشه کلی سیستم و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S01 — Bounded Context و مرز ماژول‌ها](../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) — [ReservationConfirmation.cs](Booking.Contracts/ReservationConfirmation.cs)
- [S06 — Pipeline، FluentValidation و Result Pattern](../../BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md) — [BookingContracts.cs](Booking.Application/BookingContracts.cs)
- [S07 — DI Lifetime، Scope و مرز HTTP](../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — [BookingRegistration.cs](Booking.Infrastructure/BookingRegistration.cs), [BookingEndpoints.cs](Booking.Presentation/BookingEndpoints.cs)
- [S08 — EF Core Mapping و Migration مستقل](../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — [BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)
- [S09 — MVCC و Isolation Level در PostgreSQL](Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md) — [Reservation.cs](Booking.Domain/Reservation.cs), [BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs), [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S10 — Row Lock، ترتیب قفل و Deadlock](Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md) — [Reservation.cs](Booking.Domain/Reservation.cs), [BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs), [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S11 — رزرو اتمیک، Confirm و Expiration](Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md) — [Reservation.cs](Booking.Domain/Reservation.cs), [BookingExpirationWorker.cs](Booking.Infrastructure/BookingExpirationWorker.cs), [BookingStore.cs](Booking.Infrastructure/BookingStore.cs), [ConfirmedReservationForTicketingReader.cs](Booking.Infrastructure/ConfirmedReservationForTicketingReader.cs), [ReservationPaymentWindowReader.cs](Booking.Infrastructure/ReservationPaymentWindowReader.cs)
- [S12 — Optimistic Concurrency، Constraint و Query Shape](../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) — [BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)
- [S13 — Idempotency Key، Scope و Fingerprint](Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md) — [BookingContracts.cs](Booking.Application/BookingContracts.cs), [BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs), [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S14 — Durable Claim، Retry و Commit Uncertainty](Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md) — [BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs), [BookingExpirationWorker.cs](Booking.Infrastructure/BookingExpirationWorker.cs), [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S16 — زمان معتبر، Cleanup و Replay Horizon](Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) — [BookingExpirationWorker.cs](Booking.Infrastructure/BookingExpirationWorker.cs), [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S17 — Transactional Outbox و Dual-write Problem](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S19 — Inbox، Duplicate و پیام ناسازگار](Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — [BookingStore.cs](Booking.Infrastructure/BookingStore.cs), [ScreeningCreatedConsumer.cs](Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs)
- [S21 — Payment Intent، Unknown Outcome و Failover](../Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — [ReservationPaymentWindowReader.cs](Booking.Infrastructure/ReservationPaymentWindowReader.cs)
- [S26 — Benchmark، Query Plan و بهینه‌سازی مبتنی بر شواهد](Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) — [BookingStore.cs](Booking.Infrastructure/BookingStore.cs)
- [S28 — Fault Isolation، Telemetry Guard و تحلیل بازیابی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — [ScreeningCreatedConsumer.cs](Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs)

## راهنمای پوشه‌های زیر

- [Booking.Application](Booking.Application)
- [Booking.Contracts](Booking.Contracts)
- [Booking.Domain](Booking.Domain)
- [Booking.Infrastructure](Booking.Infrastructure)
- [Booking.Presentation](Booking.Presentation)
