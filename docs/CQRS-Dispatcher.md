# CQRS application dispatcher

## Contracts and semantics

Commands (`ICommand`, `ICommand<TResponse>`) represent intent to change state and resolve exactly one command handler. Queries (`IQuery<TResponse>`) express reads and should not intentionally change business state. Both support cancellation and return the existing `Result` abstractions. CQRS is a code-level separation here; it does not require separate databases, Event Sourcing, async commands, a broker, or microservices.

The contracts and dispatch infrastructure are in `src/BuildingBlocks/CinemaTicket.Application/Cqrs/`. Handlers receive request plus `CancellationToken`, not `IServiceProvider`, HTTP context, database, or messaging metadata. A request may carry a business-relevant value, but transport metadata such as correlation IDs and user identity should be provided by an execution context or explicit operation needs rather than copied onto every command.

## Dispatcher and pipeline

Call `DispatchAsync` with the concrete request or its `ICommand`, `ICommand<T>`, or `IQuery<T>` contract. The response type is inferred from that contract. The first dispatch for a concrete request and contract uses reflection to bind an open static delegate. Subsequent dispatches use the lookup and delegate. The cache holds types and delegates for the process lifetime. Each invocation supplies the current scoped pipeline, request, and token. Runtime generic construction and optional validator assembly scanning require explicit preservation or a different registration strategy for trimming and Native AOT. Neither publish mode is verified.

```csharp
services.AddCinemaTicketApplication();
services.AddCommandHandler<RefreshCatalog, RefreshCatalogHandler>();
services.AddCommandHandler<CreateCinema, CinemaId, CreateCinemaHandler>();
services.AddQueryHandler<GetCinema, CinemaDto, GetCinemaHandler>();
services.AddScoped<IValidator<CreateCinema>, CreateCinemaValidator>();

// Resolve dispatchers from the request or worker scope. Names are illustrative.
ICommand refresh = new RefreshCatalog();
ICommand<CinemaId> create = new CreateCinema(name);
IQuery<CinemaDto> get = new GetCinema(id);
Result refreshed = await commandDispatcher.DispatchAsync(refresh, cancellationToken);
Result<CinemaId> created = await commandDispatcher.DispatchAsync(create, cancellationToken);
Result<CinemaDto> cinema = await queryDispatcher.DispatchAsync(get, cancellationToken);
```

Register exactly one unkeyed handler per closed request contract. The dispatcher checks the registration count before validation, so invalid requests cannot hide missing or duplicate registrations. This constructs handlers and their dependencies even when validation rejects a request. Keep constructors free of business side effects.

`AddCinemaTicketApplication` registers the dispatcher, common pipeline, and open generic behaviors as scoped services. Modules register their own handler implementations through `AddCommandHandler` / `AddQueryHandler`, and provide assemblies containing validators to `AddCinemaTicketApplication`. Validators and handlers are scoped, suitable for future scoped EF Core contexts. A `BackgroundService` must create an `IServiceScope` for each unit of work and resolve the dispatcher from that scope; it must not capture the scoped dispatcher in its singleton constructor.

Behavior registration is ordered: operation logging, performance measurement, validation, then handler. The pipeline is composed in reverse so execution enters in that order and unwinds in reverse. Validation short-circuits with `Result.Failure`; exceptions and cancellation are not swallowed. Custom behaviors registered after the built-ins run inside validation, before the handler. Keep registration order explicit.

Future transaction, authorization, idempotency, caching, retry, and locking policies can be added as behaviors when concrete semantics exist. Transaction placement relative to validation and logging must be chosen deliberately; retries must not replay non-idempotent side effects by default.

## Trade-offs

The custom dispatcher avoids an external mediator dependency and keeps request behavior legible. The maintenance cost belongs to this project: handler uniqueness, generic constraints, scope behavior, ordering, cancellation, and DI changes must remain tested. It does not provide source generation, mediator ecosystem integrations, or benchmark-proven performance advantages. Re-evaluate only if requirements justify those costs.

The API enables scope and build validation. Concurrent operations in distinct scopes use separate scoped dependencies. Within one scope, handlers and validators can share a non-thread-safe DbContext. A worker should create an async scope per operation and handle unexpected exceptions at its own operation boundary. The timing behavior runs in `finally` across success, failure, exception, and cancellation.

Model-level errors use `$model`. Field and model messages appear in Problem Details `errors`, with corresponding application codes in `validationCodes`. Preserve dotted module codes. Missing and nonconforming codes use `Application.Validation.Invalid`. Retain the original value as application diagnostics so a malformed custom code remains distinguishable from the public fallback.

Future benchmarks should compare direct handler calls, dispatch without and with behaviors, successful and failed validation, and several concurrency levels. Measure allocations from DI handler enumeration, collection materialization, delegates, validation contexts and async state machines before optimizing.
