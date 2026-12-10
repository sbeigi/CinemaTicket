# Architecture

CinemaTicket is a Modular Monolith: one deployable API host composes modules with explicit boundaries. Each module owns its domain behavior, application use cases, presentation routes, contracts, and persistence concerns.

DDD keeps business concepts and invariants within their owning module's domain. CQRS separates queries from commands at the use-case level. Vertical Slice Architecture groups future features by use case rather than technical layer.

Application use cases use the lightweight CQRS dispatcher in `CinemaTicket.Application`. Commands and queries have separate contracts and handlers, share a typed pipeline, and are resolved from the current DI scope. This CQRS split does not require separate databases, Event Sourcing, messaging, or microservices. See ADR-0004 for the custom dispatcher trade-offs.

Dependencies point inward: Domain has no framework dependencies; Application depends on Domain, Contracts, and application building blocks; Infrastructure depends on Application and Domain; Presentation depends on Application and Contracts. The API host is the composition root. Modules do not reference another module's internal implementation.

PostgreSQL schema ownership belongs to each module's infrastructure. Cross-module data access must use public contracts, not another module's tables or persistence models. Catalog.Infrastructure owns `CatalogDbContext` and its `catalog` schema. Other modules must own separate contexts and schemas. The API host does not create schemas or apply migrations at startup.


Architecture tests check declared project edges and compiled assembly references. Contracts permit only base library references, so external domain or persistence types cannot appear in their compiled public signatures. The checks cover static references and known project boundaries. Runtime reflection, external plug-ins, and unused references introduced by imported build files may require additional review.

Catalog owns cinemas, auditoriums, physical seat layouts and movies. Scheduling owns immutable snapshots of the enabled seats for each screening. Booking copies a snapshot through `Scheduling.Contracts` and owns independent inventory rows, active seat assignments, and reservation history in its own schema. See ADR-0005, `docs/Catalog-Domain.md`, and the [Phase 1 plan](phases/PHASE-01-BOOKING.md).

Booking stores the reservation creation claim, seat changes, and successful replay result in a single Booking transaction. The Host maps the resulting DTO to HTTP, and the CQRS pipeline validates the request. The status query reads current reservation state. [Phase 2 transaction design](phases/PHASE-02-IDEMPOTENCY.md#transaction-ownership-and-recovery)

## Revised project objective

CinemaTicket is an advanced .NET engineering laboratory rather than a commercial cinema platform. Engineering effort should prioritize Booking, Payments, Outbox, Inbox, Saga, Ticketing, concurrency, distributed consistency, and failure recovery. Minimize further Catalog work and do not turn Catalog into a complete CRUD system. The next increments are one representative vertical slice, minimal screening inventory, and advanced Booking. Local Catalog migrations are explicit; the API does not apply them automatically. Never reset or modify the development database without explicit authorization.
