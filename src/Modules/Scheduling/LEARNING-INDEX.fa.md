# راهنمای آموزشی این بخش

[فهرست کامل دوره CinemaTicket](../../../LEARNING.fa.md)

درس‌های مرتبط با سورس این مسیر. هر درس یک فایل اصلی دارد؛ این فهرست مسیر رسیدن به راهنمای آن را نشان می‌دهد.

- [S00 — نقشه کلی سیستم و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — [Screenings.cs](Scheduling.Application/Screenings.cs)
- [S04 — Domain Event، LayoutVersion و Snapshot](../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) — [Screenings.cs](Scheduling.Application/Screenings.cs), [ScreeningCreatedV1.cs](Scheduling.Contracts/ScreeningCreatedV1.cs), [Screening.cs](Scheduling.Domain/Screening.cs), [Registration.cs](Scheduling.Infrastructure/Registration.cs)
- [S05 — CQRS و Dispatcher](../../BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md) — [Screenings.cs](Scheduling.Application/Screenings.cs)
- [S17 — Transactional Outbox و Dual-write Problem](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — [Registration.cs](Scheduling.Infrastructure/Registration.cs)
- [S18 — RabbitMQ، MassTransit و Publisher Confirm](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) — [ScreeningCreatedV1.cs](Scheduling.Contracts/ScreeningCreatedV1.cs)
