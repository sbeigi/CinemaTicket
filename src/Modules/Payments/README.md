# راهنمای آموزشی · Payments

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S00 — نقشه کلی سیستم و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — [ResolveCapturedPayment.cs](Payments.Application/ResolveCapturedPayment.cs)
- [S08 — EF Core Mapping و Migration مستقل](../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — [PaymentsDbContext.cs](Payments.Infrastructure/PaymentsDbContext.cs)
- [S15 — Lease، Fencing Token و صف کار PostgreSQL](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) — [PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)
- [S17 — Transactional Outbox و Dual-write Problem](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — [PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs)
- [S19 — Inbox، Duplicate و پیام ناسازگار](../Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — [PaymentBookingResolution.cs](Payments.Infrastructure/PaymentBookingResolution.cs)
- [S21 — Payment Intent، Unknown Outcome و Failover](Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — [PaymentRequests.cs](Payments.Application/PaymentRequests.cs), [PaymentIntent.cs](Payments.Domain/PaymentIntent.cs), [PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs), [SimulatedGateways.cs](Payments.Infrastructure/SimulatedGateways.cs)
- [S22 — Reconciliation، Gateway Simulator و Circuit Breaker](Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) — [PaymentIntent.cs](Payments.Domain/PaymentIntent.cs), [GatewayWebhook.cs](Payments.Infrastructure/GatewayWebhook.cs), [PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs), [PaymentStore.cs](Payments.Infrastructure/PaymentStore.cs), [SimulatedGateways.cs](Payments.Infrastructure/SimulatedGateways.cs)
- [S23 — Payment Capture، تأیید Booking و Saga State Machine](../Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) — [ResolveCapturedPayment.cs](Payments.Application/ResolveCapturedPayment.cs), [PaymentBookingResolution.cs](Payments.Infrastructure/PaymentBookingResolution.cs)
- [S24 — Ticketing، Refund و بازیابی بعد از اثر خارجی](../Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) — [PaymentRefunds.cs](Payments.Infrastructure/PaymentRefunds.cs)
- [S27 — OpenTelemetry، Correlation و Cardinality](../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — [PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)
- [S28 — Fault Isolation، Telemetry Guard و تحلیل بازیابی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — [PaymentCapturedConsumer.cs](Payments.Infrastructure/PaymentCapturedConsumer.cs), [PaymentReconciliationWorker.cs](Payments.Infrastructure/PaymentReconciliationWorker.cs)

## راهنمای پوشه‌های زیر

- [Payments.Application](Payments.Application)
- [Payments.Contracts](Payments.Contracts)
- [Payments.Domain](Payments.Domain)
- [Payments.Infrastructure](Payments.Infrastructure)
- [Payments.Presentation](Payments.Presentation)
