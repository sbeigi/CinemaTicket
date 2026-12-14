# راهنمای مطالعه عملی CinemaTicket

این بسته ۳۳ جلسه دارد: جلسه صفر برای نقشه کلی و ۳۲ درس در هشت هفته. برای مطالعه در GitHub یا VS Code، فایل‌های `LEARN-Sxx-*.fa.md` کنار سورس اصلی یا در `docs/education` قرار گرفته‌اند. از هر درس می‌توان به درس بعد، سورس، تست و راهنمای مرکزی برگشت. هیچ کد اجرایی در این بسته تغییر نمی‌کند.

## شیوه استفاده

- ابتدا این فهرست را بخوان؛ سپس هر درس را در مسیر خودش باز کن. تمرین‌ها را در شاخه `learning-lab` و فقط روی زیرساخت disposable اجرا کن. `main` نسخه مرجع باقی بماند.
- برنامه پیشنهادی هر جلسه: ۵ دقیقه مسئله، ۱۰ دقیقه مفهوم، ۱۵ دقیقه سورس، ۵ دقیقه جایگزین، ۱۵ دقیقه تمرین، ۱۰ دقیقه ارزیابی. در صورت نیاز جلسات را تقسیم کن.
- قبل از دیدن پاسخ مصاحبه، خودت پاسخ بده. قبل از اجرای تست نتیجه را پیش‌بینی کن؛ بعد مشاهده واقعی را ثبت کن. Codex فقط برای کار تکراری یا زیرساخت، نه حل کامل تمرین.
- قبل از اجرای تست‌های Database/Messaging، [راهنمای دیتابیس](docs/Development-Database.md) و [Runbook بار](docs/performance/LOAD-TEST-RUNBOOK.md) را بخوان. هیچ تمرینی روی DB یا broker توسعه یا production انجام نشود.
- منابع مکمل موجود: [معماری](docs/ARCHITECTURE.md)، [نقشه مطالعه قبلی](docs/education/STUDY-ROADMAP.fa.md)، [راهنمای مصاحبه](docs/education/INTERVIEW-GUIDE.fa.md)، [محدودیت‌ها](docs/KNOWN-LIMITATIONS.md).
- پیشرفت خود را در [LEARNING-STATE.fa.md](docs/education/LEARNING-STATE.fa.md) ثبت کن.

## مبنای سورس و محدودیت

مبنای این بسته `CinemaTicket-main.zip` (نسخه قبل از patch نهایی، Commit `8d668da`) و Diff ارسالی بعد از آن است. قطعه‌کدها مستقیماً از ZIP خوانده شده‌اند؛ توضیح TelemetryGuard، Saga، scope idempotency و محدودیت‌ها تغییرات Diff را هم منعکس می‌کند. فایل‌های جدید Markdown هستند؛ هیچ تست یا benchmark جدیدی در ساخت این بسته اجرا نشده است. لینک‌های نسبی به فایل‌های موجود در ZIP و فایل‌های جدید بررسی شده‌اند؛ پس از انتقال به HEAD نهایی، در صورت تغییر نام فایل‌ها لینک‌ها را دوباره بررسی کن.

## برنامه جلسات

### جلسه صفر

- [S00 — نقشه کلی سیستم و مسیر خرید بلیت](src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md)

### هفته 1 — معماری و DDD

- [S01 — Bounded Context و مرز ماژول‌ها](tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)
- [S02 — Aggregate و Invariantهای سالن](src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)
- [S03 — Entity، Value Object و Typed ID](src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)
- [S04 — Domain Event، LayoutVersion و Snapshot](src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md)

### هفته 2 — Application و Persistence

- [S05 — CQRS و Dispatcher](src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)
- [S06 — Pipeline، FluentValidation و Result Pattern](src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md)
- [S07 — DI Lifetime، Scope و مرز HTTP](src/BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md)
- [S08 — EF Core Mapping و Migration مستقل](src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)

### هفته 3 — PostgreSQL و Concurrency

- [S09 — MVCC و Isolation Level در PostgreSQL](src/Modules/Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)
- [S10 — Row Lock، ترتیب قفل و Deadlock](src/Modules/Booking/Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md)
- [S11 — رزرو اتمیک، Confirm و Expiration](src/Modules/Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md)
- [S12 — Optimistic Concurrency، Constraint و Query Shape](src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)

### هفته 4 — Idempotency و Coordination

- [S13 — Idempotency Key، Scope و Fingerprint](src/Modules/Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)
- [S14 — Durable Claim، Retry و Commit Uncertainty](src/Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md)
- [S15 — Lease، Fencing Token و صف کار PostgreSQL](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)
- [S16 — زمان معتبر، Cleanup و Replay Horizon](src/Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)

### هفته 5 — Reliable Messaging

- [S17 — Transactional Outbox و Dual-write Problem](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)
- [S18 — RabbitMQ، MassTransit و Publisher Confirm](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md)
- [S19 — Inbox، Duplicate و پیام ناسازگار](src/Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)
- [S20 — Outbox Worker، Retry و بازیابی Broker](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)

### هفته 6 — Payments و Saga

- [S21 — Payment Intent، Unknown Outcome و Failover](src/Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)
- [S22 — Reconciliation، Gateway Simulator و Circuit Breaker](src/Modules/Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)
- [S23 — Payment Capture، تأیید Booking و Saga State Machine](src/Modules/Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)
- [S24 — Ticketing، Refund و بازیابی بعد از اثر خارجی](src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)

### هفته 7 — Performance و Observability

- [S25 — روش‌شناسی k6، Throughput و Latency](perf/k6/LEARN-S25-k6-methodology.fa.md)
- [S26 — Benchmark، Query Plan و بهینه‌سازی مبتنی بر شواهد](src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)
- [S27 — OpenTelemetry، Correlation و Cardinality](src/Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)
- [S28 — Fault Isolation، Telemetry Guard و تحلیل بازیابی](src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)

### هفته 8 — System Design و مصاحبه

- [S29 — System Design، ADR و Trade-offهای معماری](docs/education/LEARN-S29-architecture-adr.fa.md)
- [S30 — Code Review، تست معماری و Quality Gate](docs/education/LEARN-S30-code-review-quality-gate.fa.md)
- [S31 — Capacity Planning، ریسک و تکامل عملیاتی](docs/education/LEARN-S31-capacity-risk.fa.md)
- [S32 — مصاحبه نهایی و دفاع از کل معماری](docs/education/LEARN-S32-final-interview.fa.md)

## ارزیابی نهایی

در پایان باید بتوانی مسیر سیستم را رسم کنی، تست‌های کلیدی را توضیح دهی، یک failure را در محیط disposable بازتولید کنی، یک تغییر کوچک مستقل انجام دهی و از تصمیمات طراحی دفاع کنی. برای هر جلسه نمره ۰ (نخوانده)، ۱ (توضیح نظری)، ۲ (تحلیل سورس)، ۳ (تمرین و دفاع مستقل) ثبت کن.
