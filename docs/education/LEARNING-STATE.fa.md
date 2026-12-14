<div dir="rtl" lang="fa">

# وضعیت یادگیری <span dir="ltr">CinemaTicket</span>

این فایل فقط برای ثبت پیشرفت دانشجو است و وضعیت اجرای <span dir="ltr">Agent</span> (<span dir="ltr">`EXECUTION-STATE.md`</span>) را تغییر نمی‌دهد.

- مقیاس: ۰ = شروع نشده، ۱ = تئوری، ۲ = تحلیل سورس، ۳ = اجرای مستقل و دفاع.
- ثبت شواهد واقعی: تاریخ، <span dir="ltr">command</span>، خروجی، سؤال باز، اقدام بعدی.
- [فهرست دوره](../../LEARNING.fa.md)

| جلسه | موضوع | سطح | تاریخ | نتیجه/شاهد | سؤال باز |
|---|---|---|---|---|---|
| <span dir="ltr">[S00](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md)</span> | نقشه کلی سیستم و مسیر خرید بلیت | ۰ | — | — | — |
| <span dir="ltr">[S01](../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)</span> | <span dir="ltr">Bounded Context</span> و مرز ماژول‌ها | ۰ | — | — | — |
| <span dir="ltr">[S02](../../src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)</span> | <span dir="ltr">Aggregate</span> و <span dir="ltr">Invariant</span>های سالن | ۰ | — | — | — |
| <span dir="ltr">[S03](../../src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)</span> | <span dir="ltr">Entity</span>، <span dir="ltr">Value Object</span> و <span dir="ltr">Typed ID</span> | ۰ | — | — | — |
| <span dir="ltr">[S04](../../src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md)</span> | <span dir="ltr">Domain Event</span>، <span dir="ltr">LayoutVersion</span> و <span dir="ltr">Snapshot</span> | ۰ | — | — | — |
| <span dir="ltr">[S05](../../src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)</span> | <span dir="ltr">CQRS</span> و <span dir="ltr">Dispatcher</span> | ۰ | — | — | — |
| <span dir="ltr">[S06](../../src/BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S06-validation-result-pipeline.fa.md)</span> | <span dir="ltr">Pipeline</span>، <span dir="ltr">FluentValidation</span> و <span dir="ltr">Result Pattern</span> | ۰ | — | — | — |
| <span dir="ltr">[S07](../../src/BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md)</span> | <span dir="ltr">DI Lifetime</span>، <span dir="ltr">Scope</span> و مرز <span dir="ltr">HTTP</span> | ۰ | — | — | — |
| <span dir="ltr">[S08](../../src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)</span> | <span dir="ltr">EF Core Mapping</span> و <span dir="ltr">Migration</span> مستقل | ۰ | — | — | — |
| <span dir="ltr">[S09](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)</span> | <span dir="ltr">MVCC</span> و <span dir="ltr">Isolation Level</span> در <span dir="ltr">PostgreSQL</span> | ۰ | — | — | — |
| <span dir="ltr">[S10](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S10-row-locks-deadlocks.fa.md)</span> | <span dir="ltr">Row Lock</span>، ترتیب قفل و <span dir="ltr">Deadlock</span> | ۰ | — | — | — |
| <span dir="ltr">[S11](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md)</span> | رزرو اتمیک، <span dir="ltr">Confirm</span> و <span dir="ltr">Expiration</span> | ۰ | — | — | — |
| <span dir="ltr">[S12](../../src/Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)</span> | <span dir="ltr">Optimistic Concurrency</span>، <span dir="ltr">Constraint</span> و <span dir="ltr">Query Shape</span> | ۰ | — | — | — |
| <span dir="ltr">[S13](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)</span> | <span dir="ltr">Idempotency Key</span>، <span dir="ltr">Scope</span> و <span dir="ltr">Fingerprint</span> | ۰ | — | — | — |
| <span dir="ltr">[S14](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md)</span> | <span dir="ltr">Durable Claim</span>، <span dir="ltr">Retry</span> و <span dir="ltr">Commit Uncertainty</span> | ۰ | — | — | — |
| <span dir="ltr">[S15](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)</span> | <span dir="ltr">Lease</span>، <span dir="ltr">Fencing Token</span> و صف کار <span dir="ltr">PostgreSQL</span> | ۰ | — | — | — |
| <span dir="ltr">[S16](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)</span> | زمان معتبر، <span dir="ltr">Cleanup</span> و <span dir="ltr">Replay Horizon</span> | ۰ | — | — | — |
| <span dir="ltr">[S17](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)</span> | <span dir="ltr">Transactional Outbox</span> و <span dir="ltr">Dual-write Problem</span> | ۰ | — | — | — |
| <span dir="ltr">[S18](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md)</span> | <span dir="ltr">RabbitMQ</span>، <span dir="ltr">MassTransit</span> و <span dir="ltr">Publisher Confirm</span> | ۰ | — | — | — |
| <span dir="ltr">[S19](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)</span> | <span dir="ltr">Inbox</span>، <span dir="ltr">Duplicate</span> و پیام ناسازگار | ۰ | — | — | — |
| <span dir="ltr">[S20](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)</span> | <span dir="ltr">Outbox Worker</span>، <span dir="ltr">Retry</span> و بازیابی <span dir="ltr">Broker</span> | ۰ | — | — | — |
| <span dir="ltr">[S21](../../src/Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)</span> | <span dir="ltr">Payment Intent</span>، <span dir="ltr">Unknown Outcome</span> و <span dir="ltr">Failover</span> | ۰ | — | — | — |
| <span dir="ltr">[S22](../../src/Modules/Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)</span> | <span dir="ltr">Reconciliation</span>، <span dir="ltr">Gateway Simulator</span> و <span dir="ltr">Circuit Breaker</span> | ۰ | — | — | — |
| <span dir="ltr">[S23](../../src/Modules/Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)</span> | <span dir="ltr">Payment Capture</span>، تأیید <span dir="ltr">Booking</span> و <span dir="ltr">Saga State Machine</span> | ۰ | — | — | — |
| <span dir="ltr">[S24](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)</span> | <span dir="ltr">Ticketing</span>، <span dir="ltr">Refund</span> و بازیابی بعد از اثر خارجی | ۰ | — | — | — |
| <span dir="ltr">[S25](../../perf/k6/LEARN-S25-k6-methodology.fa.md)</span> | روش‌شناسی <span dir="ltr">k6</span>، <span dir="ltr">Throughput</span> و <span dir="ltr">Latency</span> | ۰ | — | — | — |
| <span dir="ltr">[S26](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)</span> | <span dir="ltr">Benchmark</span>، <span dir="ltr">Query Plan</span> و بهینه‌سازی مبتنی بر شواهد | ۰ | — | — | — |
| <span dir="ltr">[S27](../../src/Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)</span> | <span dir="ltr">OpenTelemetry</span>، <span dir="ltr">Correlation</span> و <span dir="ltr">Cardinality</span> | ۰ | — | — | — |
| <span dir="ltr">[S28](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)</span> | <span dir="ltr">Fault Isolation</span>، <span dir="ltr">Telemetry Guard</span> و تحلیل بازیابی | ۰ | — | — | — |
| <span dir="ltr">[S29](LEARN-S29-architecture-adr.fa.md)</span> | <span dir="ltr">System Design</span>، <span dir="ltr">ADR</span> و <span dir="ltr">Trade-off</span>های معماری | ۰ | — | — | — |
| <span dir="ltr">[S30](LEARN-S30-code-review-quality-gate.fa.md)</span> | <span dir="ltr">Code Review</span>، تست معماری و <span dir="ltr">Quality Gate</span> | ۰ | — | — | — |
| <span dir="ltr">[S31](LEARN-S31-capacity-risk.fa.md)</span> | <span dir="ltr">Capacity Planning</span>، ریسک و تکامل عملیاتی | ۰ | — | — | — |
| <span dir="ltr">[S32](LEARN-S32-final-interview.fa.md)</span> | مصاحبه نهایی و دفاع از کل معماری | ۰ | — | — | — |

## یادداشت آخرین جلسه

- تمرین انجام‌شده:
- مشاهده واقعی:
- خطای تحلیل اولیه:
- مفهوم نیازمند مرور:
- جلسه بعد:

</div>
