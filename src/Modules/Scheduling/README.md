# راهنمای آموزشی · Scheduling

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S00 — نقشه کلی سیستم و مسیر خرید بلیت](../../Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) — [Screenings.cs](Scheduling.Application/Screenings.cs)
- [S04 — Domain Event، LayoutVersion و Snapshot](../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) — [Screenings.cs](Scheduling.Application/Screenings.cs), [ScreeningCreatedV1.cs](Scheduling.Contracts/ScreeningCreatedV1.cs), [Screening.cs](Scheduling.Domain/Screening.cs), [Registration.cs](Scheduling.Infrastructure/Registration.cs)
- [S05 — CQRS و Dispatcher](../../BuildingBlocks/CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md) — [Screenings.cs](Scheduling.Application/Screenings.cs)
- [S17 — Transactional Outbox و Dual-write Problem](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md) — [Registration.cs](Scheduling.Infrastructure/Registration.cs)
- [S18 — RabbitMQ، MassTransit و Publisher Confirm](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) — [ScreeningCreatedV1.cs](Scheduling.Contracts/ScreeningCreatedV1.cs)

## راهنمای پوشه‌های زیر

- [Scheduling.Application](Scheduling.Application)
- [Scheduling.Contracts](Scheduling.Contracts)
- [Scheduling.Domain](Scheduling.Domain)
- [Scheduling.Infrastructure](Scheduling.Infrastructure)
- [Scheduling.Presentation](Scheduling.Presentation)
