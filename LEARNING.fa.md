<div dir="rtl" lang="fa">

# راهنمای مطالعه عملی <span dir="ltr">CinemaTicket</span>

این بسته ۳۳ جلسه دارد: جلسه صفر برای نقشه کلی و ۳۲ درس در هشت هفته. برای مطالعه در <span dir="ltr">GitHub</span> یا <span dir="ltr">VS Code</span>، فایل‌های <span dir="ltr">`LEARN-Sxx-*.fa.md`</span> کنار سورس اصلی یا در <span dir="ltr">`docs/education`</span> قرار گرفته‌اند. از هر درس می‌توان به درس بعد، سورس، تست و راهنمای مرکزی برگشت. هیچ کد اجرایی در این بسته تغییر نمی‌کند.

## شیوه استفاده

- ابتدا این فهرست را بخوان؛ سپس هر درس را در مسیر خودش باز کن. تمرین‌ها را در شاخه <span dir="ltr">`learning-lab`</span> و فقط روی زیرساخت <span dir="ltr">disposable</span> اجرا کن. <span dir="ltr">`main`</span> نسخه مرجع باقی بماند.
- برنامه پیشنهادی هر جلسه: ۵ دقیقه مسئله، ۱۰ دقیقه مفهوم، ۱۵ دقیقه سورس، ۵ دقیقه جایگزین، ۱۵ دقیقه تمرین، ۱۰ دقیقه ارزیابی. در صورت نیاز جلسات را تقسیم کن.
- قبل از دیدن پاسخ مصاحبه، خودت پاسخ بده. قبل از اجرای تست نتیجه را پیش‌بینی کن؛ بعد مشاهده واقعی را ثبت کن. <span dir="ltr">Codex</span> فقط برای کار تکراری یا زیرساخت، نه حل کامل تمرین.
- قبل از اجرای تست‌های <span dir="ltr">Database/Messaging</span>، [راهنمای دیتابیس](docs/Development-Database.md) و [<span dir="ltr">Runbook</span> بار](docs/performance/LOAD-TEST-RUNBOOK.md) را بخوان. هیچ تمرینی روی <span dir="ltr">DB</span> یا <span dir="ltr">broker</span> توسعه یا <span dir="ltr">production</span> انجام نشود.
- منابع مکمل موجود: [معماری](docs/ARCHITECTURE.md)، [نقشه مطالعه قبلی](docs/education/STUDY-ROADMAP.fa.md)، [راهنمای مصاحبه](docs/education/INTERVIEW-GUIDE.fa.md)، [محدودیت‌ها](docs/KNOWN-LIMITATIONS.md).
- پیشرفت خود را در <span dir="ltr">[LEARNING-STATE.fa.md](docs/education/LEARNING-STATE.fa.md)</span> ثبت کن.

## مبنای سورس و محدودیت

مبنای این بسته <span dir="ltr">`CinemaTicket-main.zip`</span> (نسخه قبل از <span dir="ltr">patch</span> نهایی، <span dir="ltr">Commit</span> <span dir="ltr">`8d668da`</span>) و <span dir="ltr">Diff</span> ارسالی بعد از آن است. قطعه‌کدها مستقیماً از <span dir="ltr">ZIP</span> خوانده شده‌اند؛ توضیح <span dir="ltr">TelemetryGuard</span>، <span dir="ltr">Saga</span>، <span dir="ltr">scope idempotency</span> و محدودیت‌ها تغییرات <span dir="ltr">Diff</span> را هم منعکس می‌کند. فایل‌های جدید <span dir="ltr">Markdown</span> هستند؛ هیچ تست یا <span dir="ltr">benchmark</span> جدیدی در ساخت این بسته اجرا نشده است. لینک‌های نسبی به فایل‌های موجود در <span dir="ltr">ZIP</span> و فایل‌های جدید بررسی شده‌اند؛ پس از انتقال به <span dir="ltr">HEAD</span> نهایی، در صورت تغییر نام فایل‌ها لینک‌ها را دوباره بررسی کن.

## برنامه جلسات

### جلسه صفر

- [<span dir="ltr">S00</span> — نقشه کلی سیستم و مسیر خرید بلیت](src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md)

### هفته 1 — معماری و <span dir="ltr">DDD</span>

- [<span dir="ltr">S01</span> — <span dir="ltr">Bounded Context</span> و مرز ماژول‌ها](tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)
- [<span dir="ltr">S02</span> — <span dir="ltr">Aggregate</span> و <span dir="ltr">Invariant</span>های سالن](src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)
- [<span dir="ltr">S03</span> — <span dir="ltr">Entity</span>، <span dir="ltr">Value Object</span> و <span dir="ltr">Typed ID</span>](src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)
- [<span dir="ltr">S04</span> — <span dir="ltr">Domain Event</span>، <span dir="ltr">LayoutVersion</span> و <span dir="ltr">Snapshot</span>](src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md)

### هفته 2 — <span dir="ltr">Application</span> و <span dir="ltr">Persistence</span>

- [<span dir="ltr">S05</span> — <span dir="ltr">CQRS</span> و <span dir="ltr">Dispatcher</span>](src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)
- [<span dir="ltr">S06</span> — <span dir="ltr">Pipeline</span>، <span dir="ltr">FluentValidation</span> و <span dir="ltr">Result Pattern</span>](src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md)
- [<span dir="ltr">S07</span> — <span dir="ltr">DI Lifetime</span>، <span dir="ltr">Scope</span> و مرز <span dir="ltr">HTTP</span>](src/BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md)
- [<span dir="ltr">S08</span> — <span dir="ltr">EF Core Mapping</span> و <span dir="ltr">Migration</span> مستقل](src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)

### هفته 3 — <span dir="ltr">PostgreSQL</span> و <span dir="ltr">Concurrency</span>

- [<span dir="ltr">S09</span> — <span dir="ltr">MVCC</span> و <span dir="ltr">Isolation Level</span> در <span dir="ltr">PostgreSQL</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)
- [<span dir="ltr">S10</span> — <span dir="ltr">Row Lock</span>، ترتیب قفل و <span dir="ltr">Deadlock</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md)
- [<span dir="ltr">S11</span> — رزرو اتمیک، <span dir="ltr">Confirm</span> و <span dir="ltr">Expiration</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md)
- [<span dir="ltr">S12</span> — <span dir="ltr">Optimistic Concurrency</span>، <span dir="ltr">Constraint</span> و <span dir="ltr">Query Shape</span>](src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)

### هفته 4 — <span dir="ltr">Idempotency</span> و <span dir="ltr">Coordination</span>

- [<span dir="ltr">S13</span> — <span dir="ltr">Idempotency Key</span>، <span dir="ltr">Scope</span> و <span dir="ltr">Fingerprint</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)
- [<span dir="ltr">S14</span> — <span dir="ltr">Durable Claim</span>، <span dir="ltr">Retry</span> و <span dir="ltr">Commit Uncertainty</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md)
- [<span dir="ltr">S15</span> — <span dir="ltr">Lease</span>، <span dir="ltr">Fencing Token</span> و صف کار <span dir="ltr">PostgreSQL</span>](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)
- [<span dir="ltr">S16</span> — زمان معتبر، <span dir="ltr">Cleanup</span> و <span dir="ltr">Replay Horizon</span>](src/Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)

### هفته 5 — <span dir="ltr">Reliable Messaging</span>

- [<span dir="ltr">S17</span> — <span dir="ltr">Transactional Outbox</span> و <span dir="ltr">Dual-write Problem</span>](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)
- [<span dir="ltr">S18</span> — <span dir="ltr">RabbitMQ</span>، <span dir="ltr">MassTransit</span> و <span dir="ltr">Publisher Confirm</span>](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md)
- [<span dir="ltr">S19</span> — <span dir="ltr">Inbox</span>، <span dir="ltr">Duplicate</span> و پیام ناسازگار](src/Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)
- [<span dir="ltr">S20</span> — <span dir="ltr">Outbox Worker</span>، <span dir="ltr">Retry</span> و بازیابی <span dir="ltr">Broker</span>](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)

### هفته 6 — <span dir="ltr">Payments</span> و <span dir="ltr">Saga</span>

- [<span dir="ltr">S21</span> — <span dir="ltr">Payment Intent</span>، <span dir="ltr">Unknown Outcome</span> و <span dir="ltr">Failover</span>](src/Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)
- [<span dir="ltr">S22</span> — <span dir="ltr">Reconciliation</span>، <span dir="ltr">Gateway Simulator</span> و <span dir="ltr">Circuit Breaker</span>](src/Modules/Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)
- [<span dir="ltr">S23</span> — <span dir="ltr">Payment Capture</span>، تأیید <span dir="ltr">Booking</span> و <span dir="ltr">Saga State Machine</span>](src/Modules/Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)
- [<span dir="ltr">S24</span> — <span dir="ltr">Ticketing</span>، <span dir="ltr">Refund</span> و بازیابی بعد از اثر خارجی](src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)

### هفته 7 — <span dir="ltr">Performance</span> و <span dir="ltr">Observability</span>

- [<span dir="ltr">S25</span> — روش‌شناسی <span dir="ltr">k6</span>، <span dir="ltr">Throughput</span> و <span dir="ltr">Latency</span>](perf/k6/LEARN-S25-k6-methodology.fa.md)
- [<span dir="ltr">S26</span> — <span dir="ltr">Benchmark</span>، <span dir="ltr">Query Plan</span> و بهینه‌سازی مبتنی بر شواهد](src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)
- [<span dir="ltr">S27</span> — <span dir="ltr">OpenTelemetry</span>، <span dir="ltr">Correlation</span> و <span dir="ltr">Cardinality</span>](src/Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)
- [<span dir="ltr">S28</span> — <span dir="ltr">Fault Isolation</span>، <span dir="ltr">Telemetry Guard</span> و تحلیل بازیابی](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)

### هفته 8 — <span dir="ltr">System Design</span> و مصاحبه

- [<span dir="ltr">S29</span> — <span dir="ltr">System Design</span>، <span dir="ltr">ADR</span> و <span dir="ltr">Trade-off</span>های معماری](docs/education/LEARN-S29-architecture-adr.fa.md)
- [<span dir="ltr">S30</span> — <span dir="ltr">Code Review</span>، تست معماری و <span dir="ltr">Quality Gate</span>](docs/education/LEARN-S30-code-review-quality-gate.fa.md)
- [<span dir="ltr">S31</span> — <span dir="ltr">Capacity Planning</span>، ریسک و تکامل عملیاتی](docs/education/LEARN-S31-capacity-risk.fa.md)
- [<span dir="ltr">S32</span> — مصاحبه نهایی و دفاع از کل معماری](docs/education/LEARN-S32-final-interview.fa.md)

## ارزیابی نهایی

در پایان باید بتوانی مسیر سیستم را رسم کنی، تست‌های کلیدی را توضیح دهی، یک <span dir="ltr">failure</span> را در محیط <span dir="ltr">disposable</span> بازتولید کنی، یک تغییر کوچک مستقل انجام دهی و از تصمیمات طراحی دفاع کنی. برای هر جلسه نمره ۰ (نخوانده)، ۱ (توضیح نظری)، ۲ (تحلیل سورس)، ۳ (تمرین و دفاع مستقل) ثبت کن.

</div>
