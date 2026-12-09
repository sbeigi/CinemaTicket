# Architecture

CinemaTicket is a Modular Monolith: one deployable API host composes modules with explicit boundaries. Each module owns its domain behavior, application use cases, presentation routes, contracts, and persistence concerns.

DDD keeps business concepts and invariants within their owning module's domain. CQRS separates queries from commands at the use-case level when behavior is introduced; no dispatcher is required by this foundation. Vertical Slice Architecture groups future features by use case rather than technical layer.

Dependencies point inward: Domain has no framework dependencies; Application depends on Domain, Contracts, and application building blocks; Infrastructure depends on Application and Domain; Presentation depends on Application and Contracts. The API host is the composition root. Modules do not reference another module's internal implementation.

PostgreSQL schema ownership belongs to each module's infrastructure. Cross-module data access must use public contracts, not another module's tables or persistence models. No database connectivity or migrations are implemented yet.
