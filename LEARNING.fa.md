<div dir="rtl" lang="fa">

# راهنمای مطالعهٔ عملی <span dir="ltr">CinemaTicket</span>

این دوره از یک سؤال عملی شروع می‌شود. وقتی دو نفر هم‌زمان یک صندلی را می‌خواهند، از کجا می‌فهمیم کدام رزرو معتبر است؟ به‌تدریج همان خرید را از مدل سالن و سانس، به پایگاه داده، پیام‌رسان، پرداخت و صدور بلیت دنبال می‌کنیم. هر مفهوم با یک مسیر واقعی در کد و یک مشاهدهٔ قابل بررسی همراه است.

دوره ۳۳ جلسه دارد. جلسهٔ صفر تصویری از کل سامانه به دست می‌دهد و ۳۲ درس بعدی در هشت هفته جزئیات آن را بررسی می‌کنند. اگر در <span dir="ltr">GitHub</span> از میان پوشه‌ها وارد پروژه می‌شوی، راهنمای همان پوشه درس‌های مرتبط را نشان می‌دهد. برای مطالعهٔ پیوسته، مسیر زیر را از جلسهٔ صفر شروع کن.

## چطور مطالعه کنی؟

1. ابتدا مسئلهٔ ابتدای درس را بخوان و پیش‌بینی کن اگر دو عملیات هم‌زمان شوند یا بخشی از سیستم از کار بیفتد، چه اتفاقی می‌افتد.
2. مسیر پیشنهادی کد را باز کن و مشخص کن قاعده کجا اعمال می‌شود. گزیدهٔ داخل درس برای پیدا کردن نقطهٔ مهم است و فایل جاری، مسیر کامل را نشان می‌دهد.
3. تمرین را در شاخهٔ <span dir="ltr">`learning-lab`</span> و در محیط آزمایشی جدا انجام بده. پیش از تماس با <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span>، [راهنمای دیتابیس](docs/Development-Database.md) و [راهنمای اجرای آزمایش بار](docs/performance/LOAD-TEST-RUNBOOK.md) را بخوان.
4. نتیجهٔ مشاهده‌شده را با پیش‌بینی‌ات مقایسه کن. قبل از باز کردن پاسخ پیشنهادی، یک پاسخ کوتاه با اشاره به کد یا تست بنویس. بعد در [دفتر پیشرفت دوره](docs/education/LEARNING-STATE.fa.md) شاهد و پرسش باقی‌مانده را ثبت کن.

برای مرور عمیق‌تر، [مستند معماری](docs/ARCHITECTURE.md)، [نقشهٔ مطالعهٔ تکمیلی](docs/education/STUDY-ROADMAP.fa.md)، [راهنمای مصاحبه](docs/education/INTERVIEW-GUIDE.fa.md) و [محدودیت‌های پروژه](docs/KNOWN-LIMITATIONS.md) را کنار درس مربوط بخوان.

## مبنای مثال‌ها و گزارش‌ها

گزیده‌های کد از نسخهٔ پایهٔ <span dir="ltr">`8d668da`</span> آمده‌اند و شمارهٔ خطوط به همان نسخه مربوط است. لینک سورس در هر درس به فایل جاری مخزن می‌رود. توضیح‌ها اصلاحات پس از نسخهٔ پایه را نیز در نظر می‌گیرند. عددهای تست و کارایی به اجراهای مشخصی که در منابع درس آمده‌اند مربوط‌اند؛ برای نتیجه‌گیری دربارهٔ محیط خودت، شرایط و خروجی اجرای خودت را ثبت کن.

## برنامهٔ جلسات

### جلسه صفر

- [<span dir="ltr">S00</span> — نقشهٔ معماری و مسیر خرید بلیت](src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md)

### هفتهٔ ۱ — معماری و مدل دامنه

- [<span dir="ltr">S01</span> — زمینهٔ محدود و مرز ماژول‌ها](tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)
- [<span dir="ltr">S02</span> — قواعد چیدمان سالن و مرز <span dir="ltr">Aggregate</span>](src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)
- [<span dir="ltr">S03</span> — موجودیت، شیء مقداری و شناسهٔ نوع‌دار](src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)
- [<span dir="ltr">S04</span> — رویداد دامنه و ثبت چیدمان یک سانس](src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md)

### هفتهٔ ۲ — لایهٔ کاربرد و ذخیره‌سازی

- [<span dir="ltr">S05</span> — جداسازی مسیر خواندن و نوشتن با <span dir="ltr">CQRS</span>](src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)
- [<span dir="ltr">S06</span> — زنجیرهٔ اعتبارسنجی و نتیجهٔ کاربردی](src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md)
- [<span dir="ltr">S07</span> — محدودهٔ تزریق وابستگی و مرز <span dir="ltr">HTTP</span>](src/BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md)
- [<span dir="ltr">S08</span> — نگاشت مدل دامنه و تکامل پایگاه داده با <span dir="ltr">EF Core</span>](src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)

### هفتهٔ ۳ — پایگاه داده و هم‌زمانی

- [<span dir="ltr">S09</span> — نسخه‌های ردیف و سطح جداسازی در <span dir="ltr">PostgreSQL</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)
- [<span dir="ltr">S10</span> — قفل ردیفی و بن‌بست](src/Modules/Booking/Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md)
- [<span dir="ltr">S11</span> — رزرو اتمیک، تأیید و پایان مهلت](src/Modules/Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md)
- [<span dir="ltr">S12</span> — هم‌زمانی خوش‌بینانه و قیود پایگاه داده](src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)

### هفتهٔ ۴ — تکرار امن عملیات و هماهنگی

- [<span dir="ltr">S13</span> — کلید تکرار درخواست و اثرانگشت محتوا](src/Modules/Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)
- [<span dir="ltr">S14</span> — ثبت پایدار درخواست و نتیجهٔ نامعلوم تراکنش](src/Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md)
- [<span dir="ltr">S15</span> — مالکیت موقت کار و شمارهٔ نسل آن](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)
- [<span dir="ltr">S16</span> — ساعت پایگاه داده و زمان نگهداری سوابق](src/Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)

### هفتهٔ ۵ — پیام‌رسانی قابل بازیابی

- [<span dir="ltr">S17</span> — ثبت اتمیک تغییر و پیام با <span dir="ltr">Outbox</span>](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)
- [<span dir="ltr">S18</span> — مسیر پیام در <span dir="ltr">RabbitMQ</span> و تأیید انتشار](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md)
- [<span dir="ltr">S19</span> — تشخیص پیام تکراری یا ناسازگار با <span dir="ltr">Inbox</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)
- [<span dir="ltr">S20</span> — بازیابی انتشار پس از قطعی <span dir="ltr">RabbitMQ</span>](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)

### هفتهٔ ۶ — پرداخت و هماهنگی خرید

- [<span dir="ltr">S21</span> — ثبت قصد پرداخت، نتیجهٔ نامعلوم و تغییر درگاه](src/Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)
- [<span dir="ltr">S22</span> — پیگیری نتیجهٔ پرداخت و محدودکردن تماس با درگاه](src/Modules/Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)
- [<span dir="ltr">S23</span> — هماهنگی صدور بلیت و بازپرداخت با <span dir="ltr">Saga</span>](src/Modules/Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)
- [<span dir="ltr">S24</span> — صدور بلیت، جبران پرداخت و بازیابی پس از ثبت اثر](src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)

### هفتهٔ ۷ — کارایی و مشاهده‌پذیری

- [<span dir="ltr">S25</span> — خواندن درست نتایج آزمایش بار با <span dir="ltr">k6</span>](perf/k6/LEARN-S25-k6-methodology.fa.md)
- [<span dir="ltr">S26</span> — بهینه‌سازی با اندازه‌گیری و خواندن طرح اجرای پرس‌وجو](src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)
- [<span dir="ltr">S27</span> — ردیابی، شاخص‌ها و شمار برچسب‌های <span dir="ltr">OpenTelemetry</span>](src/Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)
- [<span dir="ltr">S28</span> — جداسازی خطای تله‌متری از عملیات اصلی](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)

### هفتهٔ ۸ — طراحی سیستم و مصاحبه

- [<span dir="ltr">S29</span> — ثبت تصمیم معماری و مقایسهٔ گزینه‌ها](docs/education/LEARN-S29-architecture-adr.fa.md)
- [<span dir="ltr">S30</span> — بازبینی تغییر و انتخاب شواهد مناسب](docs/education/LEARN-S30-code-review-quality-gate.fa.md)
- [<span dir="ltr">S31</span> — برنامه‌ریزی ظرفیت و ریسک‌های بهره‌برداری](docs/education/LEARN-S31-capacity-risk.fa.md)
- [<span dir="ltr">S32</span> — جمع‌بندی و دفاع از تصمیم‌های معماری](docs/education/LEARN-S32-final-interview.fa.md)

## ارزیابی نهایی

در پایان باید بتوانی مسیر سیستم را رسم کنی، تست‌های کلیدی را توضیح دهی، یک <span dir="ltr">failure</span> را در محیط <span dir="ltr">disposable</span> بازتولید کنی، یک تغییر کوچک مستقل انجام دهی و از تصمیمات طراحی دفاع کنی. برای هر جلسه نمره ۰ (نخوانده)، ۱ (توضیح نظری)، ۲ (تحلیل سورس)، ۳ (تمرین و دفاع مستقل) ثبت کن.

</div>
