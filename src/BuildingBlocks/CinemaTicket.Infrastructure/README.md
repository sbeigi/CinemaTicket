<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">CinemaTicket.Infrastructure</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S15</span> — مالکیت موقت کار و شمارهٔ نسل آن](Messaging/LEARN-S15-lease-fencing.fa.md) — <span dir="ltr">[PostgresOutbox.cs](Messaging/PostgresOutbox.cs)</span>
- [<span dir="ltr">S16</span> — ساعت پایگاه داده و زمان نگهداری سوابق](../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) — <span dir="ltr">[OutboxRetentionWorker.cs](Messaging/OutboxRetentionWorker.cs)</span>, <span dir="ltr">[PostgresOutbox.cs](Messaging/PostgresOutbox.cs)</span>
- [<span dir="ltr">S17</span> — ثبت اتمیک تغییر و پیام با <span dir="ltr">Outbox</span>](Messaging/LEARN-S17-transactional-outbox.fa.md) — <span dir="ltr">[OutboxMessage.cs](Messaging/OutboxMessage.cs)</span>, <span dir="ltr">[PostgresOutbox.cs](Messaging/PostgresOutbox.cs)</span>
- [<span dir="ltr">S18</span> — مسیر پیام در <span dir="ltr">RabbitMQ</span> و تأیید انتشار](Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) — <span dir="ltr">[OutboxPublisher.cs](Messaging/OutboxPublisher.cs)</span>, <span dir="ltr">[PostgresOutbox.cs](Messaging/PostgresOutbox.cs)</span>, <span dir="ltr">[RabbitMqOutboxTransport.cs](Messaging/RabbitMqOutboxTransport.cs)</span>
- [<span dir="ltr">S20</span> — بازیابی انتشار پس از قطعی <span dir="ltr">RabbitMQ</span>](Messaging/LEARN-S20-worker-retry-recovery.fa.md) — <span dir="ltr">[OutboxPublisher.cs](Messaging/OutboxPublisher.cs)</span>, <span dir="ltr">[OutboxRetentionWorker.cs](Messaging/OutboxRetentionWorker.cs)</span>, <span dir="ltr">[PostgresOutbox.cs](Messaging/PostgresOutbox.cs)</span>
- [<span dir="ltr">S26</span> — بهینه‌سازی با اندازه‌گیری و خواندن طرح اجرای پرس‌وجو](../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) — <span dir="ltr">[PostgresOutbox.cs](Messaging/PostgresOutbox.cs)</span>
- [<span dir="ltr">S27</span> — ردیابی، شاخص‌ها و شمار برچسب‌های <span dir="ltr">OpenTelemetry</span>](../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — <span dir="ltr">[OutboxPublisher.cs](Messaging/OutboxPublisher.cs)</span>, <span dir="ltr">[TelemetryGuard.cs](Messaging/TelemetryGuard.cs)</span>
- [<span dir="ltr">S28</span> — جداسازی خطای تله‌متری از عملیات اصلی](Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[OutboxPublisher.cs](Messaging/OutboxPublisher.cs)</span>, <span dir="ltr">[TelemetryGuard.cs](Messaging/TelemetryGuard.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Messaging](Messaging)</span>

</div>
