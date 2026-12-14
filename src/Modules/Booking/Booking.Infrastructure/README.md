<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">Booking.Infrastructure</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S00</span> — نقشهٔ معماری و مسیر خرید بلیت](../../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S07</span> — محدودهٔ تزریق وابستگی و مرز <span dir="ltr">HTTP</span>](../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — <span dir="ltr">[BookingRegistration.cs](BookingRegistration.cs)</span>
- [<span dir="ltr">S08</span> — نگاشت مدل دامنه و تکامل پایگاه داده با <span dir="ltr">EF Core</span>](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
- [<span dir="ltr">S09</span> — نسخه‌های ردیف و سطح جداسازی در <span dir="ltr">PostgreSQL</span>](LEARN-S09-mvcc-isolation.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S10</span> — قفل ردیفی و بن‌بست](LEARN-S10-row-locks-deadlocks.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S11</span> — رزرو اتمیک، تأیید و پایان مهلت](LEARN-S11-booking-atomicity-expiry.fa.md) — <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>, <span dir="ltr">[ConfirmedReservationForTicketingReader.cs](ConfirmedReservationForTicketingReader.cs)</span>, <span dir="ltr">[ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)</span>
- [<span dir="ltr">S12</span> — هم‌زمانی خوش‌بینانه و قیود پایگاه داده](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
- [<span dir="ltr">S13</span> — کلید تکرار درخواست و اثرانگشت محتوا](LEARN-S13-idempotency-fingerprint.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S14</span> — ثبت پایدار درخواست و نتیجهٔ نامعلوم تراکنش](LEARN-S14-durable-claim-replay.fa.md) — <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>, <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S16</span> — ساعت پایگاه داده و زمان نگهداری سوابق](LEARN-S16-cleanup-time-horizon.fa.md) — <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>, <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S17</span> — ثبت اتمیک تغییر و پیام با <span dir="ltr">Outbox</span>](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S19</span> — تشخیص پیام تکراری یا ناسازگار با <span dir="ltr">Inbox</span>](LEARN-S19-inbox-duplicates.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>, <span dir="ltr">[ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)</span>
- [<span dir="ltr">S21</span> — ثبت قصد پرداخت، نتیجهٔ نامعلوم و تغییر درگاه](../../Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — <span dir="ltr">[ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)</span>
- [<span dir="ltr">S26</span> — بهینه‌سازی با اندازه‌گیری و خواندن طرح اجرای پرس‌وجو](LEARN-S26-benchmark-query-plan.fa.md) — <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span>
- [<span dir="ltr">S28</span> — جداسازی خطای تله‌متری از عملیات اصلی](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Messaging](Messaging)</span>
- <span dir="ltr">[Persistence](Persistence)</span>

</div>
