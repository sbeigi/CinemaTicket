<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">Booking.Infrastructure</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S00</span> — نقشه کلی سیستم و مسیر خرید بلیت](../../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S07</span> — <span dir="ltr">DI Lifetime</span>، <span dir="ltr">Scope</span> و مرز <span dir="ltr">HTTP</span>](../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — <span dir="ltr">[BookingRegistration.cs](BookingRegistration.cs)</span>
- [<span dir="ltr">S08</span> — <span dir="ltr">EF Core Mapping</span> و <span dir="ltr">Migration</span> مستقل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
- [<span dir="ltr">S09</span> — <span dir="ltr">MVCC</span> و <span dir="ltr">Isolation Level</span> در <span dir="ltr">PostgreSQL</span>](LEARN-S09-mvcc-isolation.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S10</span> — <span dir="ltr">Row Lock</span>، ترتیب قفل و <span dir="ltr">Deadlock</span>](LEARN-S10-row-locks-deadlocks.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S11</span> — رزرو اتمیک، <span dir="ltr">Confirm</span> و <span dir="ltr">Expiration</span>](LEARN-S11-booking-atomicity-expiry.fa.md) — <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>, <span dir="ltr">[ConfirmedReservationForTicketingReader.cs](ConfirmedReservationForTicketingReader.cs)</span>, <span dir="ltr">[ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)</span>
- [<span dir="ltr">S12</span> — <span dir="ltr">Optimistic Concurrency</span>، <span dir="ltr">Constraint</span> و <span dir="ltr">Query Shape</span>](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
- [<span dir="ltr">S13</span> — <span dir="ltr">Idempotency Key</span>، <span dir="ltr">Scope</span> و <span dir="ltr">Fingerprint</span>](LEARN-S13-idempotency-fingerprint.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S14</span> — <span dir="ltr">Durable Claim</span>، <span dir="ltr">Retry</span> و <span dir="ltr">Commit Uncertainty</span>](LEARN-S14-durable-claim-replay.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S16</span> — زمان معتبر، <span dir="ltr">Cleanup</span> و <span dir="ltr">Replay Horizon</span>](LEARN-S16-cleanup-time-horizon.fa.md) — <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S17</span> — <span dir="ltr">Transactional Outbox</span> و <span dir="ltr">Dual-write Problem</span>](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S19</span> — <span dir="ltr">Inbox</span>، <span dir="ltr">Duplicate</span> و پیام ناسازگار](LEARN-S19-inbox-duplicates.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>, <span dir="ltr">[ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)</span>
- [<span dir="ltr">S21</span> — <span dir="ltr">Payment Intent</span>، <span dir="ltr">Unknown Outcome</span> و <span dir="ltr">Failover</span>](../../Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — <span dir="ltr">[ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)</span>
- [<span dir="ltr">S26</span> — <span dir="ltr">Benchmark</span>، <span dir="ltr">Query Plan</span> و بهینه‌سازی مبتنی بر شواهد](LEARN-S26-benchmark-query-plan.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S28</span> — <span dir="ltr">Fault Isolation</span>، <span dir="ltr">Telemetry Guard</span> و تحلیل بازیابی](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Messaging](Messaging)</span>
- <span dir="ltr">[Persistence](Persistence)</span>

</div>
