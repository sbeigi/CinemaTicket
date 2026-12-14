<div dir="rtl" lang="fa">

# راهنمای آموزشی · <span dir="ltr">Fulfillment</span>

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [<span dir="ltr">S00</span> — نقشهٔ معماری و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — <span dir="ltr">[FulfillmentCommands.cs](Fulfillment.Application/FulfillmentCommands.cs)</span>
- [<span dir="ltr">S07</span> — محدودهٔ تزریق وابستگی و مرز <span dir="ltr">HTTP</span>](../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) — <span dir="ltr">[FulfillmentWorker.cs](Fulfillment.Infrastructure/FulfillmentWorker.cs)</span>
- [<span dir="ltr">S15</span> — مالکیت موقت کار و شمارهٔ نسل آن](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) — <span dir="ltr">[FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
- [<span dir="ltr">S19</span> — تشخیص پیام تکراری یا ناسازگار با <span dir="ltr">Inbox</span>](../Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) — <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
- [<span dir="ltr">S23</span> — هماهنگی صدور بلیت و بازپرداخت با <span dir="ltr">Saga</span>](Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) — <span dir="ltr">[FulfillmentProcess.cs](Fulfillment.Domain/FulfillmentProcess.cs)</span>, <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>, <span dir="ltr">[FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
- [<span dir="ltr">S24</span> — صدور بلیت، جبران پرداخت و بازیابی پس از ثبت اثر](Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) — <span dir="ltr">[FulfillmentCommands.cs](Fulfillment.Application/FulfillmentCommands.cs)</span>, <span dir="ltr">[FulfillmentStore.cs](Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
- [<span dir="ltr">S27</span> — ردیابی، شاخص‌ها و شمار برچسب‌های <span dir="ltr">OpenTelemetry</span>](../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) — <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
- [<span dir="ltr">S28</span> — جداسازی خطای تله‌متری از عملیات اصلی](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) — <span dir="ltr">[FulfillmentConsumer.cs](Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>

## راهنمای پوشه‌های زیر

- <span dir="ltr">[Fulfillment.Application](Fulfillment.Application)</span>
- <span dir="ltr">[Fulfillment.Domain](Fulfillment.Domain)</span>
- <span dir="ltr">[Fulfillment.Infrastructure](Fulfillment.Infrastructure)</span>

</div>
