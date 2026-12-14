<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">Payments</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S00</span> — نقشه کلی سیستم و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — <span dir="ltr">[ResolveCapturedPayment.cs](Payments.Application/ResolveCapturedPayment.cs)</span>
- [<span dir="ltr">S08</span> — <span dir="ltr">EF Core Mapping</span> و <span dir="ltr">Migration</span> مستقل](../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — <span dir="ltr">[PaymentsDbContext.cs](Payments.Infrastructure/PaymentsDbContext.cs)</span>
- [<span dir="ltr">S15</span> — <span dir="ltr">Lease</span>، <span dir="ltr">Fencing Token</span> و صف کار <span dir="ltr">PostgreSQL</span>](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) — <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>
- [<span dir="ltr">S17</span> — <span dir="ltr">Transactional Outbox</span> و <span dir="ltr">Dual-write Problem</span>](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>
- [<span dir="ltr">S19</span> — <span dir="ltr">Inbox</span>، <span dir="ltr">Duplicate</span> و پیام ناسازگار](../Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — <span dir="ltr">[PaymentBookingResolution.cs](Payments.Infrastructure/PaymentBookingResolution.cs)</span>
- [<span dir="ltr">S21</span> — <span dir="ltr">Payment Intent</span>، <span dir="ltr">Unknown Outcome</span> و <span dir="ltr">Failover</span>](Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — <span dir="ltr">[PaymentRequests.cs](Payments.Application/PaymentRequests.cs)</span>, <span dir="ltr">[PaymentIntent.cs](Payments.Domain/PaymentIntent.cs)</span>, <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>, <span dir="ltr">[SimulatedGateways.cs](Payments.Infrastructure/SimulatedGateways.cs)</span>
- [<span dir="ltr">S22</span> — <span dir="ltr">Reconciliation</span>، <span dir="ltr">Gateway Simulator</span> و <span dir="ltr">Circuit Breaker</span>](Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) — <span dir="ltr">[PaymentIntent.cs](Payments.Domain/PaymentIntent.cs)</span>, <span dir="ltr">[GatewayWebhook.cs](Payments.Infrastructure/GatewayWebhook.cs)</span>, <span dir="ltr">[PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>, <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>, <span dir="ltr">[SimulatedGateways.cs](Payments.Infrastructure/SimulatedGateways.cs)</span>
- [<span dir="ltr">S23</span> — <span dir="ltr">Payment Capture</span>، تأیید <span dir="ltr">Booking</span> و <span dir="ltr">Saga State Machine</span>](../Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) — <span dir="ltr">[ResolveCapturedPayment.cs](Payments.Application/ResolveCapturedPayment.cs)</span>, <span dir="ltr">[PaymentBookingResolution.cs](Payments.Infrastructure/PaymentBookingResolution.cs)</span>
- [<span dir="ltr">S24</span> — <span dir="ltr">Ticketing</span>، <span dir="ltr">Refund</span> و بازیابی بعد از اثر خارجی](../Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) — <span dir="ltr">[PaymentRefunds.cs](Payments.Infrastructure/PaymentRefunds.cs)</span>
- [<span dir="ltr">S27</span> — <span dir="ltr">OpenTelemetry</span>، <span dir="ltr">Correlation</span> و <span dir="ltr">Cardinality</span>](../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — <span dir="ltr">[PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>
- [<span dir="ltr">S28</span> — <span dir="ltr">Fault Isolation</span>، <span dir="ltr">Telemetry Guard</span> و تحلیل بازیابی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[PaymentCapturedConsumer.cs](Payments.Infrastructure/PaymentCapturedConsumer.cs)</span>, <span dir="ltr">[PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Payments.Application](Payments.Application)</span>
- <span dir="ltr">[Payments.Contracts](Payments.Contracts)</span>
- <span dir="ltr">[Payments.Domain](Payments.Domain)</span>
- <span dir="ltr">[Payments.Infrastructure](Payments.Infrastructure)</span>
- <span dir="ltr">[Payments.Presentation](Payments.Presentation)</span>

</div>
