# وضعیت یادگیری CinemaTicket

این فایل فقط برای ثبت پیشرفت دانشجو است و وضعیت اجرای Agent (`EXECUTION-STATE.md`) را تغییر نمی‌دهد.

- مقیاس: ۰ = شروع نشده، ۱ = تئوری، ۲ = تحلیل سورس، ۳ = اجرای مستقل و دفاع.
- ثبت شواهد واقعی: تاریخ، command، خروجی، سؤال باز، اقدام بعدی.
- [فهرست دوره](../../LEARNING.fa.md)

| جلسه | موضوع | سطح | تاریخ | نتیجه/شاهد | سؤال باز |
|---|---|---|---|---|---|
| [S00](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) | نقشه کلی سیستم و مسیر خرید بلیت | ۰ | — | — | — |
| [S01](../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) | Bounded Context و مرز ماژول‌ها | ۰ | — | — | — |
| [S02](../../src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md) | Aggregate و Invariantهای سالن | ۰ | — | — | — |
| [S03](../../src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md) | Entity، Value Object و Typed ID | ۰ | — | — | — |
| [S04](../../src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) | Domain Event، LayoutVersion و Snapshot | ۰ | — | — | — |
| [S05](../../src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md) | CQRS و Dispatcher | ۰ | — | — | — |
| [S06](../../src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md) | Pipeline، FluentValidation و Result Pattern | ۰ | — | — | — |
| [S07](../../src/BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) | DI Lifetime، Scope و مرز HTTP | ۰ | — | — | — |
| [S08](../../src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) | EF Core Mapping و Migration مستقل | ۰ | — | — | — |
| [S09](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md) | MVCC و Isolation Level در PostgreSQL | ۰ | — | — | — |
| [S10](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md) | Row Lock، ترتیب قفل و Deadlock | ۰ | — | — | — |
| [S11](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md) | رزرو اتمیک، Confirm و Expiration | ۰ | — | — | — |
| [S12](../../src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) | Optimistic Concurrency، Constraint و Query Shape | ۰ | — | — | — |
| [S13](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md) | Idempotency Key، Scope و Fingerprint | ۰ | — | — | — |
| [S14](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md) | Durable Claim، Retry و Commit Uncertainty | ۰ | — | — | — |
| [S15](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) | Lease، Fencing Token و صف کار PostgreSQL | ۰ | — | — | — |
| [S16](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) | زمان معتبر، Cleanup و Replay Horizon | ۰ | — | — | — |
| [S17](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) | Transactional Outbox و Dual-write Problem | ۰ | — | — | — |
| [S18](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) | RabbitMQ، MassTransit و Publisher Confirm | ۰ | — | — | — |
| [S19](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) | Inbox، Duplicate و پیام ناسازگار | ۰ | — | — | — |
| [S20](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md) | Outbox Worker، Retry و بازیابی Broker | ۰ | — | — | — |
| [S21](../../src/Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) | Payment Intent، Unknown Outcome و Failover | ۰ | — | — | — |
| [S22](../../src/Modules/Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) | Reconciliation، Gateway Simulator و Circuit Breaker | ۰ | — | — | — |
| [S23](../../src/Modules/Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) | Payment Capture، تأیید Booking و Saga State Machine | ۰ | — | — | — |
| [S24](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) | Ticketing، Refund و بازیابی بعد از اثر خارجی | ۰ | — | — | — |
| [S25](../../perf/k6/LEARN-S25-k6-methodology.fa.md) | روش‌شناسی k6، Throughput و Latency | ۰ | — | — | — |
| [S26](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) | Benchmark، Query Plan و بهینه‌سازی مبتنی بر شواهد | ۰ | — | — | — |
| [S27](../../src/Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) | OpenTelemetry، Correlation و Cardinality | ۰ | — | — | — |
| [S28](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) | Fault Isolation، Telemetry Guard و تحلیل بازیابی | ۰ | — | — | — |
| [S29](LEARN-S29-architecture-adr.fa.md) | System Design، ADR و Trade-offهای معماری | ۰ | — | — | — |
| [S30](LEARN-S30-code-review-quality-gate.fa.md) | Code Review، تست معماری و Quality Gate | ۰ | — | — | — |
| [S31](LEARN-S31-capacity-risk.fa.md) | Capacity Planning، ریسک و تکامل عملیاتی | ۰ | — | — | — |
| [S32](LEARN-S32-final-interview.fa.md) | مصاحبه نهایی و دفاع از کل معماری | ۰ | — | — | — |

## یادداشت آخرین جلسه

- تمرین انجام‌شده:
- مشاهده واقعی:
- خطای تحلیل اولیه:
- مفهوم نیازمند مرور:
- جلسه بعد:
