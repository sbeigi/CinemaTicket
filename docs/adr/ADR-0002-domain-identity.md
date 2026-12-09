# ADR-0002: Domain identity and value representation

**Status:** Accepted

## Decision

Entities compare by concrete runtime type and initialized strongly typed ID. New Catalog identifiers use UUIDv7 generated in the application. Catalog value objects are immutable sealed record classes with validated factories. The SharedKernel aggregate base owns a defensive read-only view of pending domain events.

## Rationale and consequences

UUIDv7 improves time locality in common database indexes compared with random UUIDv4, while preserving decentralized generation. It is not strictly monotonic under concurrency or across machines. Struct IDs avoid ordinary heap allocations and boxing, but their default value remains invalid and must be checked. Future EF Core converters and JSON integration belong in infrastructure/API layers.

Changing an entity ID after insertion into a hash collection invalidates hash-based lookup assumptions. Entity IDs are protected from public mutation and must be treated as immutable after creation/materialization.

Uninitialized entities exist only for materialization and must not enter hash collections before ID assignment. Generic default checks do not validate arbitrary custom IDs. EF Core field access may bypass setters; exact runtime-type equality affects proxies. Task 006 must verify actual EF materialization and identity behavior.
