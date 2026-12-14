# راهنمای آموزشی · Catalog

درس‌های این پوشه، بخش‌های مربوط در سورس و تست را نشان می‌دهند.

[برنامهٔ کامل دوره](../../../LEARNING.fa.md) · [فهرست آموزشی این پوشه](LEARNING-INDEX.fa.md)

## درس‌های مرتبط

- [S01 — Bounded Context و مرز ماژول‌ها](../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) — [SchedulingCatalog.cs](Catalog.Contracts/SchedulingCatalog.cs)
- [S02 — Aggregate و Invariantهای سالن](Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md) — [Auditorium.cs](Catalog.Domain/Auditoriums/Auditorium.cs), [Cinema.cs](Catalog.Domain/Cinemas/Cinema.cs), [Movie.cs](Catalog.Domain/Movies/Movie.cs)
- [S03 — Entity، Value Object و Typed ID](../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md) — [CinemaId.cs](Catalog.Domain/Identifiers/CinemaId.cs), [SeatId.cs](Catalog.Domain/Identifiers/SeatId.cs), [Address.cs](Catalog.Domain/ValueObjects/Address.cs), [SeatNumber.cs](Catalog.Domain/ValueObjects/SeatNumber.cs)
- [S04 — Domain Event، LayoutVersion و Snapshot](../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) — [Auditorium.cs](Catalog.Domain/Auditoriums/Auditorium.cs)
- [S08 — EF Core Mapping و Migration مستقل](Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) — [CatalogDbContext.cs](Catalog.Infrastructure/CatalogDbContext.cs), [AuditoriumConfiguration.cs](Catalog.Infrastructure/Persistence/Configurations/AuditoriumConfiguration.cs), [SeatConfiguration.cs](Catalog.Infrastructure/Persistence/Configurations/SeatConfiguration.cs)
- [S12 — Optimistic Concurrency، Constraint و Query Shape](Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) — [Auditorium.cs](Catalog.Domain/Auditoriums/Auditorium.cs), [CatalogDbContext.cs](Catalog.Infrastructure/CatalogDbContext.cs), [AuditoriumConfiguration.cs](Catalog.Infrastructure/Persistence/Configurations/AuditoriumConfiguration.cs), [SeatConfiguration.cs](Catalog.Infrastructure/Persistence/Configurations/SeatConfiguration.cs)
- [S31 — Capacity Planning، ریسک و تکامل عملیاتی](../../../docs/education/LEARN-S31-capacity-risk.fa.md) — [CatalogDatabaseHealthCheck.cs](Catalog.Infrastructure/CatalogDatabaseHealthCheck.cs)

## راهنمای پوشه‌های زیر

- [Catalog.Application](Catalog.Application)
- [Catalog.Contracts](Catalog.Contracts)
- [Catalog.Domain](Catalog.Domain)
- [Catalog.Infrastructure](Catalog.Infrastructure)
- [Catalog.Presentation](Catalog.Presentation)
