<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">Booking</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S00</span> — نقشهٔ معماری و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S01</span> — زمینهٔ محدود و مرز ماژول‌ها](../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) — <span dir="ltr">[ReservationConfirmation.cs](Booking.Contracts/ReservationConfirmation.cs)</span>
- [<span dir="ltr">S06</span> — زنجیرهٔ اعتبارسنجی و نتیجهٔ کاربردی](../../BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md) — <span dir="ltr">[BookingContracts.cs](Booking.Application/BookingContracts.cs)</span>
- [<span dir="ltr">S07</span> — محدودهٔ تزریق وابستگی و مرز <span dir="ltr">HTTP</span>](../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — <span dir="ltr">[BookingRegistration.cs](Booking.Infrastructure/BookingRegistration.cs)</span>, <span dir="ltr">[BookingEndpoints.cs](Booking.Presentation/BookingEndpoints.cs)</span>
- [<span dir="ltr">S08</span> — نگاشت مدل دامنه و تکامل پایگاه داده با <span dir="ltr">EF Core</span>](../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — <span dir="ltr">[BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)</span>
- [<span dir="ltr">S09</span> — نسخه‌های ردیف و سطح جداسازی در <span dir="ltr">PostgreSQL</span>](Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md) — <span dir="ltr">[Reservation.cs](Booking.Domain/Reservation.cs)</span>, <span dir="ltr">[BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S10</span> — قفل ردیفی و بن‌بست](Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md) — <span dir="ltr">[Reservation.cs](Booking.Domain/Reservation.cs)</span>, <span dir="ltr">[BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S11</span> — رزرو اتمیک، تأیید و پایان مهلت](Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md) — <span dir="ltr">[Reservation.cs](Booking.Domain/Reservation.cs)</span>, <span dir="ltr">[BookingExpirationWorker.cs](Booking.Infrastructure/BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>, <span dir="ltr">[ConfirmedReservationForTicketingReader.cs](Booking.Infrastructure/ConfirmedReservationForTicketingReader.cs)</span>, <span dir="ltr">[ReservationPaymentWindowReader.cs](Booking.Infrastructure/ReservationPaymentWindowReader.cs)</span>
- [<span dir="ltr">S12</span> — هم‌زمانی خوش‌بینانه و قیود پایگاه داده](../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) — <span dir="ltr">[BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)</span>
- [<span dir="ltr">S13</span> — کلید تکرار درخواست و اثرانگشت محتوا](Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md) — <span dir="ltr">[BookingContracts.cs](Booking.Application/BookingContracts.cs)</span>, <span dir="ltr">[BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S14</span> — ثبت پایدار درخواست و نتیجهٔ نامعلوم تراکنش](Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md) — <span dir="ltr">[BookingDbContext.cs](Booking.Infrastructure/BookingDbContext.cs)</span>, <span dir="ltr">[BookingExpirationWorker.cs](Booking.Infrastructure/BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S16</span> — ساعت پایگاه داده و زمان نگهداری سوابق](Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) — <span dir="ltr">[BookingExpirationWorker.cs](Booking.Infrastructure/BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S17</span> — ثبت اتمیک تغییر و پیام با <span dir="ltr">Outbox</span>](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S19</span> — تشخیص پیام تکراری یا ناسازگار با <span dir="ltr">Inbox</span>](Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>, <span dir="ltr">[ScreeningCreatedConsumer.cs](Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs)</span>
- [<span dir="ltr">S21</span> — ثبت قصد پرداخت، نتیجهٔ نامعلوم و تغییر درگاه](../Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — <span dir="ltr">[ReservationPaymentWindowReader.cs](Booking.Infrastructure/ReservationPaymentWindowReader.cs)</span>
- [<span dir="ltr">S26</span> — بهینه‌سازی با اندازه‌گیری و خواندن طرح اجرای پرس‌وجو](Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) — <span dir="ltr">[BookingStore.cs](Booking.Infrastructure/BookingStore.cs)</span>
- [<span dir="ltr">S28</span> — جداسازی خطای تله‌متری از عملیات اصلی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[ScreeningCreatedConsumer.cs](Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Booking.Application](Booking.Application)</span>
- <span dir="ltr">[Booking.Contracts](Booking.Contracts)</span>
- <span dir="ltr">[Booking.Domain](Booking.Domain)</span>
- <span dir="ltr">[Booking.Infrastructure](Booking.Infrastructure)</span>
- <span dir="ltr">[Booking.Presentation](Booking.Presentation)</span>

</div>
