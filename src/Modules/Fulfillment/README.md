# راهنمای آموزشی · Fulfillment

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S00 — نقشه کلی سیستم و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — [FulfillmentCommands.cs](Fulfillment.Application/FulfillmentCommands.cs)
- [S07 — DI Lifetime، Scope و مرز HTTP](../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — [FulfillmentWorker.cs](Fulfillment.Infrastructure/FulfillmentWorker.cs)
- [S15 — Lease، Fencing Token و صف کار PostgreSQL](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) — [FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)
- [S19 — Inbox، Duplicate و پیام ناسازگار](../Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — [FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)
- [S23 — Payment Capture، تأیید Booking و Saga State Machine](Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) — [FulfillmentProcess.cs](Fulfillment.Domain/FulfillmentProcess.cs), [FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs), [FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)
- [S24 — Ticketing، Refund و بازیابی بعد از اثر خارجی](Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) — [FulfillmentCommands.cs](Fulfillment.Application/FulfillmentCommands.cs), [FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)
- [S27 — OpenTelemetry، Correlation و Cardinality](../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — [FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)
- [S28 — Fault Isolation، Telemetry Guard و تحلیل بازیابی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — [FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)

## راهنمای پوشه‌های زیر

- [Fulfillment.Application](Fulfillment.Application)
- [Fulfillment.Domain](Fulfillment.Domain)
- [Fulfillment.Infrastructure](Fulfillment.Infrastructure)
