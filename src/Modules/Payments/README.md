<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">Payments</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S00</span> — نقشهٔ معماری و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — <span dir="ltr">[ResolveCapturedPayment.cs](Payments.Application/ResolveCapturedPayment.cs)</span>
- [<span dir="ltr">S08</span> — نگاشت مدل دامنه و تکامل پایگاه داده با <span dir="ltr">EF Core</span>](../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — <span dir="ltr">[PaymentsDbContext.cs](Payments.Infrastructure/PaymentsDbContext.cs)</span>
- [<span dir="ltr">S15</span> — مالکیت موقت کار و شمارهٔ نسل آن](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) — <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>
- [<span dir="ltr">S17</span> — ثبت اتمیک تغییر و پیام با <span dir="ltr">Outbox</span>](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>
- [<span dir="ltr">S19</span> — تشخیص پیام تکراری یا ناسازگار با <span dir="ltr">Inbox</span>](../Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — <span dir="ltr">[PaymentBookingResolution.cs](Payments.Infrastructure/PaymentBookingResolution.cs)</span>
- [<span dir="ltr">S21</span> — ثبت قصد پرداخت، نتیجهٔ نامعلوم و تغییر درگاه](Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — <span dir="ltr">[PaymentRequests.cs](Payments.Application/PaymentRequests.cs)</span>, <span dir="ltr">[PaymentIntent.cs](Payments.Domain/PaymentIntent.cs)</span>, <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>, <span dir="ltr">[SimulatedGateways.cs](Payments.Infrastructure/SimulatedGateways.cs)</span>
- [<span dir="ltr">S22</span> — پیگیری نتیجهٔ پرداخت و محدودکردن تماس با درگاه](Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) — <span dir="ltr">[PaymentIntent.cs](Payments.Domain/PaymentIntent.cs)</span>, <span dir="ltr">[GatewayWebhook.cs](Payments.Infrastructure/GatewayWebhook.cs)</span>, <span dir="ltr">[PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>, <span dir="ltr">[PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)</span>, <span dir="ltr">[SimulatedGateways.cs](Payments.Infrastructure/SimulatedGateways.cs)</span>
- [<span dir="ltr">S23</span> — هماهنگی صدور بلیت و بازپرداخت با <span dir="ltr">Saga</span>](../Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) — <span dir="ltr">[ResolveCapturedPayment.cs](Payments.Application/ResolveCapturedPayment.cs)</span>, <span dir="ltr">[PaymentBookingResolution.cs](Payments.Infrastructure/PaymentBookingResolution.cs)</span>
- [<span dir="ltr">S24</span> — صدور بلیت، جبران پرداخت و بازیابی پس از ثبت اثر](../Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) — <span dir="ltr">[PaymentRefunds.cs](Payments.Infrastructure/PaymentRefunds.cs)</span>
- [<span dir="ltr">S27</span> — ردیابی، شاخص‌ها و شمار برچسب‌های <span dir="ltr">OpenTelemetry</span>](../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — <span dir="ltr">[PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>
- [<span dir="ltr">S28</span> — جداسازی خطای تله‌متری از عملیات اصلی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[PaymentCapturedConsumer.cs](Payments.Infrastructure/PaymentCapturedConsumer.cs)</span>, <span dir="ltr">[PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Payments.Application](Payments.Application)</span>
- <span dir="ltr">[Payments.Contracts](Payments.Contracts)</span>
- <span dir="ltr">[Payments.Domain](Payments.Domain)</span>
- <span dir="ltr">[Payments.Infrastructure](Payments.Infrastructure)</span>
- <span dir="ltr">[Payments.Presentation](Payments.Presentation)</span>

</div>
