# ADR-0004: Typed CQRS dispatcher and application pipeline

**Status:** Accepted

## Context

Application requests need typed command/query handlers, predictable validation and logging, cancellation, and scoped handler resolution without coupling handlers to HTTP or adding a mediator framework.

## Decision

Implement separate `ICommandDispatcher` and `IQueryDispatcher` interfaces over a common typed request pipeline. Use DI generic handler resolution and scoped registrations. Compose pipeline behaviors in registration order: operation logging, performance measurement, validation, then handler. Use FluentValidation for async request validation.

## Consequences

The dispatcher remains small and has no runtime reflection or dynamic invocation per dispatch. DI reports missing or duplicate handler registrations as explicit errors. The custom implementation is owned by this repository: maintainers must preserve generic correctness, lifetimes, ordering, cancellation, and compatibility with new .NET DI behavior. It lacks the ecosystem integrations and mature edge-case coverage of a mediator package. Reconsider only when actual requirements justify that maintenance cost.

CQRS here is a code-level separation; it does not imply separate databases, Event Sourcing, asynchronous commands, brokers, or microservices.
