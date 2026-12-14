# راهنمای آموزشی · Payments.Infrastructure

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S08 — EF Core Mapping و Migration مستقل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — [PaymentsDbContext.cs](PaymentsDbContext.cs)
- [S15 — Lease، Fencing Token و صف کار PostgreSQL](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) — [PaymentStore.cs](PaymentStore.cs)
- [S17 — Transactional Outbox و Dual-write Problem](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — [PaymentStore.cs](PaymentStore.cs)
- [S19 — Inbox، Duplicate و پیام ناسازگار](../../Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — [PaymentBookingResolution.cs](PaymentBookingResolution.cs)
- [S21 — Payment Intent، Unknown Outcome و Failover](../Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) — [PaymentStore.cs](PaymentStore.cs), [SimulatedGateways.cs](SimulatedGateways.cs)
- [S22 — Reconciliation، Gateway Simulator و Circuit Breaker](LEARN-S22-reconciliation-circuit-breaker.fa.md) — [GatewayWebhook.cs](GatewayWebhook.cs), [PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs), [PaymentStore.cs](PaymentStore.cs), [SimulatedGateways.cs](SimulatedGateways.cs)
- [S23 — Payment Capture، تأیید Booking و Saga State Machine](../../Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) — [PaymentBookingResolution.cs](PaymentBookingResolution.cs)
- [S24 — Ticketing، Refund و بازیابی بعد از اثر خارجی](../../Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) — [PaymentRefunds.cs](PaymentRefunds.cs)
- [S27 — OpenTelemetry، Correlation و Cardinality](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — [PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs)
- [S28 — Fault Isolation، Telemetry Guard و تحلیل بازیابی](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — [PaymentCapturedConsumer.cs](PaymentCapturedConsumer.cs), [PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs)

## راهنمای پوشه‌های زیر

- [Persistence](Persistence)
