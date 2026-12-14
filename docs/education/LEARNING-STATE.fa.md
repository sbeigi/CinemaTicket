<div dir="rtl" lang="fa">

# وضعیت یادگیری <span dir="ltr">CinemaTicket</span>

بعد از هر درس دو چیز را ثبت کن، برداشتی که از رفتار سیستم داری و شاهدی که آن را بررسی کرده‌ای. برای مرور بعدی یادداشت کن از کدام فایل، تست یا اجرای آزمایشی شروع کنی.

- **۰** هنوز شروع نکرده‌ام.
- **۱** مسئله و مفهوم را می‌توانم توضیح بدهم.
- **۲** مسیر را در کد پیدا کرده‌ام و رفتار مورد انتظار را می‌توانم پیش‌بینی کنم.
- **۳** سناریو را مستقل آزموده‌ام و از نتیجه با شواهد دفاع می‌کنم.
- تاریخ اجرا، فرمان یا مسیر تست و یک نتیجهٔ قابل بازبینی را بنویس.
- [بازگشت به فهرست دوره](../../LEARNING.fa.md)

| جلسه | موضوع | سطح | تاریخ | نتیجه/شاهد | سؤال باز |
|---|---|---|---|---|---|
| <span dir="ltr">[S00](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md)</span> | نقشهٔ معماری و مسیر خرید بلیت | ۰ | — | — | — |
| <span dir="ltr">[S01](../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)</span> | زمینهٔ محدود و مرز ماژول‌ها | ۰ | — | — | — |
| <span dir="ltr">[S02](../../src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)</span> | قواعد چیدمان سالن و مرز <span dir="ltr">Aggregate</span> | ۰ | — | — | — |
| <span dir="ltr">[S03](../../src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)</span> | موجودیت، شیء مقداری و شناسهٔ نوع‌دار | ۰ | — | — | — |
| <span dir="ltr">[S04](../../src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md)</span> | رویداد دامنه و ثبت چیدمان یک سانس | ۰ | — | — | — |
| <span dir="ltr">[S05](../../src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)</span> | جداسازی مسیر خواندن و نوشتن با <span dir="ltr">CQRS</span> | ۰ | — | — | — |
| <span dir="ltr">[S06](../../src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md)</span> | زنجیرهٔ اعتبارسنجی و نتیجهٔ کاربردی | ۰ | — | — | — |
| <span dir="ltr">[S07](../../src/BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md)</span> | محدودهٔ تزریق وابستگی و مرز <span dir="ltr">HTTP</span> | ۰ | — | — | — |
| <span dir="ltr">[S08](../../src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)</span> | نگاشت مدل دامنه و تکامل پایگاه داده با <span dir="ltr">EF Core</span> | ۰ | — | — | — |
| <span dir="ltr">[S09](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)</span> | نسخه‌های ردیف و سطح جداسازی در <span dir="ltr">PostgreSQL</span> | ۰ | — | — | — |
| <span dir="ltr">[S10](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md)</span> | قفل ردیفی و بن‌بست | ۰ | — | — | — |
| <span dir="ltr">[S11](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md)</span> | رزرو اتمیک، تأیید و پایان مهلت | ۰ | — | — | — |
| <span dir="ltr">[S12](../../src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)</span> | هم‌زمانی خوش‌بینانه و قیود پایگاه داده | ۰ | — | — | — |
| <span dir="ltr">[S13](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)</span> | کلید تکرار درخواست و اثرانگشت محتوا | ۰ | — | — | — |
| <span dir="ltr">[S14](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md)</span> | ثبت پایدار درخواست و نتیجهٔ نامعلوم تراکنش | ۰ | — | — | — |
| <span dir="ltr">[S15](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)</span> | مالکیت موقت کار و شمارهٔ نسل آن | ۰ | — | — | — |
| <span dir="ltr">[S16](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)</span> | ساعت پایگاه داده و زمان نگهداری سوابق | ۰ | — | — | — |
| <span dir="ltr">[S17](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)</span> | ثبت اتمیک تغییر و پیام با <span dir="ltr">Outbox</span> | ۰ | — | — | — |
| <span dir="ltr">[S18](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md)</span> | مسیر پیام در <span dir="ltr">RabbitMQ</span> و تأیید انتشار | ۰ | — | — | — |
| <span dir="ltr">[S19](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)</span> | تشخیص پیام تکراری یا ناسازگار با <span dir="ltr">Inbox</span> | ۰ | — | — | — |
| <span dir="ltr">[S20](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)</span> | بازیابی انتشار پس از قطعی <span dir="ltr">RabbitMQ</span> | ۰ | — | — | — |
| <span dir="ltr">[S21](../../src/Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)</span> | ثبت قصد پرداخت، نتیجهٔ نامعلوم و تغییر درگاه | ۰ | — | — | — |
| <span dir="ltr">[S22](../../src/Modules/Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)</span> | پیگیری نتیجهٔ پرداخت و محدودکردن تماس با درگاه | ۰ | — | — | — |
| <span dir="ltr">[S23](../../src/Modules/Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)</span> | هماهنگی صدور بلیت و بازپرداخت با <span dir="ltr">Saga</span> | ۰ | — | — | — |
| <span dir="ltr">[S24](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)</span> | صدور بلیت، جبران پرداخت و بازیابی پس از ثبت اثر | ۰ | — | — | — |
| <span dir="ltr">[S25](../../perf/k6/LEARN-S25-k6-methodology.fa.md)</span> | خواندن درست نتایج آزمایش بار با <span dir="ltr">k6</span> | ۰ | — | — | — |
| <span dir="ltr">[S26](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)</span> | بهینه‌سازی با اندازه‌گیری و خواندن طرح اجرای پرس‌وجو | ۰ | — | — | — |
| <span dir="ltr">[S27](../../src/Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)</span> | ردیابی، شاخص‌ها و شمار برچسب‌های <span dir="ltr">OpenTelemetry</span> | ۰ | — | — | — |
| <span dir="ltr">[S28](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)</span> | جداسازی خطای تله‌متری از عملیات اصلی | ۰ | — | — | — |
| <span dir="ltr">[S29](LEARN-S29-architecture-adr.fa.md)</span> | ثبت تصمیم معماری و مقایسهٔ گزینه‌ها | ۰ | — | — | — |
| <span dir="ltr">[S30](LEARN-S30-code-review-quality-gate.fa.md)</span> | بازبینی تغییر و انتخاب شواهد مناسب | ۰ | — | — | — |
| <span dir="ltr">[S31](LEARN-S31-capacity-risk.fa.md)</span> | برنامه‌ریزی ظرفیت و ریسک‌های بهره‌برداری | ۰ | — | — | — |
| <span dir="ltr">[S32](LEARN-S32-final-interview.fa.md)</span> | جمع‌بندی و دفاع از تصمیم‌های معماری | ۰ | — | — | — |

## یادداشت آخرین جلسه

- تمرین انجام‌شده:
- مشاهده واقعی:
- خطای تحلیل اولیه:
- مفهوم نیازمند مرور:
- جلسه بعد:

</div>
