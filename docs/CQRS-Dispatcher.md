# CQRS application dispatcher

## Contracts and semantics

Commands (`ICommand`, `ICommand<TResponse>`) represent intent to change state and resolve exactly one command handler. Queries (`IQuery<TResponse>`) express reads and should not intentionally change business state. Both support cancellation and return the existing `Result` abstractions. CQRS is a code-level separation here; it does not require separate databases, Event Sourcing, async commands, a broker, or microservices.

The contracts and dispatch infrastructure are in `src/BuildingBlocks/CinemaTicket.Application/Cqrs/`. Handlers receive request plus `CancellationToken`, not `IServiceProvider`, HTTP context, database, or messaging metadata. A request may carry a business-relevant value, but transport metadata such as correlation IDs and user identity should be provided by an execution context or explicit operation needs rather than copied onto every command.

## Dispatcher and pipeline

`ICommandDispatcher` and `IQueryDispatcher` use compile-time generic request/response types. The dispatcher asks the current scoped provider for the exact closed handler contract, rejects zero or multiple registrations, then composes the resolved scoped behaviors around that handler. There is no custom container, reflection scan on every dispatch, dynamic invocation, or static cache of scoped objects.

`AddCinemaTicketApplication` registers the dispatcher, common pipeline, and open generic behaviors as scoped services. Modules register their own handler implementations through `AddCommandHandler` / `AddQueryHandler`, and provide assemblies containing validators to `AddCinemaTicketApplication`. Validators and handlers are scoped, suitable for future scoped EF Core contexts. A `BackgroundService` must create an `IServiceScope` for each unit of work and resolve the dispatcher from that scope; it must not capture the scoped dispatcher in its singleton constructor.

Behavior registration is ordered: operation logging, performance measurement, validation, then handler. The pipeline is composed in reverse so execution enters in that order and unwinds in reverse. Validation short-circuits with `Result.Failure`; exceptions and cancellation are not swallowed. Custom behaviors registered after the built-ins wrap validation nearest the handler. Keep registration order explicit.

Future transaction, authorization, idempotency, caching, retry, and locking policies can be added as behaviors when concrete semantics exist. Transaction placement relative to validation and logging must be chosen deliberately; retries must not replay non-idempotent side effects by default.

## Trade-offs

The custom dispatcher avoids an external mediator dependency and keeps request behavior legible. The maintenance cost belongs to this project: handler uniqueness, generic constraints, scope behavior, ordering, cancellation, and DI changes must remain tested. It does not provide source generation, mediator ecosystem integrations, or benchmark-proven performance advantages. Re-evaluate only if requirements justify those costs.
