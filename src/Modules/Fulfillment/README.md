<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">Fulfillment</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S00</span> — نقشه کلی سیستم و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — <span dir="ltr">[FulfillmentCommands.cs](Fulfillment.Application/FulfillmentCommands.cs)</span>
- [<span dir="ltr">S07</span> — <span dir="ltr">DI Lifetime</span>، <span dir="ltr">Scope</span> و مرز <span dir="ltr">HTTP</span>](../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — <span dir="ltr">[FulfillmentWorker.cs](Fulfillment.Infrastructure/FulfillmentWorker.cs)</span>
- [<span dir="ltr">S15</span> — <span dir="ltr">Lease</span>، <span dir="ltr">Fencing Token</span> و صف کار <span dir="ltr">PostgreSQL</span>](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) — <span dir="ltr">[FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
- [<span dir="ltr">S19</span> — <span dir="ltr">Inbox</span>، <span dir="ltr">Duplicate</span> و پیام ناسازگار](../Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
- [<span dir="ltr">S23</span> — <span dir="ltr">Payment Capture</span>، تأیید <span dir="ltr">Booking</span> و <span dir="ltr">Saga State Machine</span>](Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) — <span dir="ltr">[FulfillmentProcess.cs](Fulfillment.Domain/FulfillmentProcess.cs)</span>, <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>, <span dir="ltr">[FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
- [<span dir="ltr">S24</span> — <span dir="ltr">Ticketing</span>، <span dir="ltr">Refund</span> و بازیابی بعد از اثر خارجی](Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) — <span dir="ltr">[FulfillmentCommands.cs](Fulfillment.Application/FulfillmentCommands.cs)</span>, <span dir="ltr">[FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
- [<span dir="ltr">S27</span> — <span dir="ltr">OpenTelemetry</span>، <span dir="ltr">Correlation</span> و <span dir="ltr">Cardinality</span>](../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
- [<span dir="ltr">S28</span> — <span dir="ltr">Fault Isolation</span>، <span dir="ltr">Telemetry Guard</span> و تحلیل بازیابی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Fulfillment.Application](Fulfillment.Application)</span>
- <span dir="ltr">[Fulfillment.Domain](Fulfillment.Domain)</span>
- <span dir="ltr">[Fulfillment.Infrastructure](Fulfillment.Infrastructure)</span>

</div>
