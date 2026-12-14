# CinemaTicket architecture reference

CinemaTicket is an advanced .NET engineering laboratory, not a commercial cinema platform. It is one ASP.NET Core deployment with six modules, six PostgreSQL schema owners, a shared RabbitMQ broker, and opt-in telemetry. Booking, Payments, durable messaging, recovery, and failure semantics are the primary learning scope. Catalog stays intentionally small.

## System context

```mermaid
flowchart LR
  Client[Developer or k6 client] --> API[CinemaTicket.Api]
  API --> PG[(PostgreSQL 18<br/>module-owned schemas)]
  API --> MQ[(RabbitMQ 4<br/>durable queues and exchanges)]
  API -. optional OTLP .-> Collector[OTel Collector]
  Collector --> Backend[Local telemetry backend]
  API --> Sim[Simulated payment gateways]
```

The host is the composition root. The lab uses simulated gateways, educational actor headers, local/disposable credentials, and explicit migration commands. It does not provide production authentication, real payment processing, or production deployment guarantees.

## Modular Monolith boundaries

```mermaid
flowchart TB
  subgraph Host[CinemaTicket.Api composition root]
    P[Presentation routes]
    DI[DI and hosted worker registration]
    P --> DI
  end
  subgraph Modules[Six modules]
    C[Catalog]
    S[Scheduling]
    B[Booking]
    Pay[Payments]
    T[Ticketing]
    F[Fulfillment]
  end
  P --> C
  P --> S
  P --> B
  P --> Pay
  DI --> T
  DI --> F
  C -->|public contracts| S
  S -->|public snapshot contract| B
  B -->|reservation events and confirmation contract| Pay
  Pay -->|captured payment contract| F
  F -->|ticket issuer contract| T
  F -->|refund contract| Pay
```

Each module owns `Domain`, `Application`, `Contracts` where needed, `Infrastructure`, and `Presentation` where HTTP exists. Domain has no framework or infrastructure dependency. Application uses domain/contracts and shared application building blocks. Infrastructure implements persistence and adapters. Presentation maps HTTP and ProblemDetails. Cross-module code uses contracts; it does not read another module's tables or internal types.

## Module dependency graph

```mermaid
flowchart LR
  subgraph Core[Building blocks]
    Shared[SharedKernel]
    App[Application: Result + CQRS]
    Infra[Infrastructure: Outbox transport]
  end
  Catalog[Catalog] --> Shared
  Scheduling[Scheduling] --> Shared
  Scheduling --> CatalogContracts[Catalog.Contracts]
  Booking[Booking] --> Shared
  Booking --> SchedulingContracts[Scheduling.Contracts]
  Payments[Payments] --> Shared
  Payments --> BookingContracts[Booking.Contracts]
  Fulfillment[Fulfillment] --> Shared
  Fulfillment --> PaymentsContracts[Payments.Contracts]
  Fulfillment --> TicketingContracts[Ticketing.Contracts]
  Booking --> App
  Payments --> App
  Scheduling --> App
  Fulfillment --> App
  Booking --> Infra
  Payments --> Infra
  Scheduling --> Infra
  Fulfillment --> Infra
```

This summarizes allowed contract-level edges, not every project reference. `tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs` validates declared project edges and `CompiledDependencyTests.cs` inspects assembly references and contract signatures. These tests do not prove runtime behavior of arbitrary plugins or infrastructure deployments.

## PostgreSQL schema ownership

```mermaid
flowchart TB
  subgraph Database[One PostgreSQL database]
    ca[catalog schema<br/>CatalogDbContext]
    sc[scheduling schema<br/>SchedulingDbContext + Outbox]
    bo[booking schema<br/>BookingDbContext + idempotency + Outbox + Inbox]
    pa[payments schema<br/>PaymentsDbContext + reconciliation + Inbox + Outbox]
    ti[ticketing schema<br/>TicketingDbContext]
    fu[fulfillment schema<br/>FulfillmentDbContext + process + Inbox]
  end
```

Each infrastructure project owns its context, migrations, and schema. Cross-module identifiers are logical identifiers or immutable contracts; there are no cross-module foreign keys. The Host does not call `EnsureCreated` or apply migrations on startup. See migrations under each `src/Modules/*/*Infrastructure/Persistence/Migrations` directory and the model snapshot beside them.

## Reservation lifecycle

```mermaid
stateDiagram-v2
  [*] --> Held: reserve available seats atomically
  Held --> Confirmed: valid captured payment before expiry
  Held --> Expired: expiry worker after deadline
  Expired --> [*]: release only seats still owned by reservation
  Confirmed --> [*]: inventory remains booked
```

Booking copies a versioned seat snapshot from Scheduling. `BookingStore` uses a transaction, deterministic row lock order, conditional updates and affected-row checks. PostgreSQL `clock_timestamp()` is used for decisions after lock waits. The status/availability read is advisory; the write path rechecks ownership and state. Reservation and current seat ownership change atomically.

Implementation: `Booking.Domain/Reservation.cs`, `Booking.Infrastructure/BookingStore.cs`, `Booking.Infrastructure/BookingExpirationWorker.cs`, `Booking.Presentation/BookingEndpoints.cs`. See ADR-0005 and Phase 1/2 reports.

## Payment state machine

```mermaid
stateDiagram-v2
  [*] --> Pending: admission
  Pending --> Captured: gateway confirms capture
  Pending --> Declined: gateway confirms decline
  Pending --> Unknown: timeout or uncertain provider outcome
  Unknown --> Captured: reconciliation with stable operation ID
  Unknown --> Declined: reconciliation confirms decline
  Captured --> BookingConfirmed: payment-bound confirmation accepted
  Captured --> RefundPending: Booking rejects or expires
  RefundPending --> Refunded: durable refund succeeds
```

The included gateways are simulators. An unknown result is not treated as a decline and does not immediately switch to another gateway. Reconciliation checks the original operation identity. Circuit breakers are process-local per simulator; they do not coordinate across hosts. Webhook and event identities are stored durably within the module.

Implementation: `Payments.Domain/PaymentIntent.cs`, `Payments.Infrastructure/PaymentStore.cs`, `PaymentReconciliationWorker.cs`, `SimulatedGateways.cs`, `GatewayWebhook.cs`, `PaymentRefunds.cs`; Booking confirmation is in `Booking.Infrastructure/BookingStore.cs`.

## Outbox and Inbox processing

```mermaid
sequenceDiagram
  participant U as Use case
  participant DB as Owning PostgreSQL schema
  participant W as OutboxPublisher
  participant R as RabbitMQ
  participant C as Consumer
  U->>DB: business write + Outbox row in one transaction
  W->>DB: claim due row with lease and increasing fence
  W->>R: publish stable message ID with confirmation
  R-->>C: at-least-once delivery
  C->>DB: Inbox identity + local effect in one transaction
  DB-->>C: duplicate or identity conflict result
```

Outbox claims use `FOR UPDATE SKIP LOCKED`, leases, and fencing predicates. Publication occurs outside the business transaction; lost confirmation may cause a duplicate. Consumers commit their inbox identity and local business effect together, then acknowledge through MassTransit. This supports at-least-once transport with idempotent local effects, not exactly-once networking.

Implementation: `src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/*`, `Hosts/CinemaTicket.Api/MessagingRegistration.cs`, module consumers such as `Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs` and `Fulfillment.Infrastructure/FulfillmentConsumer.cs`.

## Durable idempotency and concurrent claims

```mermaid
sequenceDiagram
  participant A as API request
  participant DB as Booking PostgreSQL
  A->>DB: lookup (actor, operation, key)
  alt existing completed claim and same fingerprint
    DB-->>A: original stored success result
  else absent claim
    A->>DB: insert unique claim and business writes
    Note over A,DB: one transaction includes claim, seats, reservation, replay result, Outbox
    DB-->>A: commit once
  else same actor, operation, key with changed fingerprint
    DB-->>A: conflict
  end
  Note over A,DB: Another actor may independently use the same key.
  par simultaneous first claims
    A->>DB: unique insert / ON CONFLICT path
  and
    A->>DB: unique insert / ON CONFLICT path
  end
```

Booking preserves the successful response as a durable snapshot separate from mutable reservation read state. A unique database key serializes first claims; existing completed claims are read without a redundant insert. The documented retry window is 24 hours. An uncertain commit must be resolved using the original idempotency identity before retrying the write. See ADR-0003 and `Booking.Infrastructure/BookingStore.cs`, `BookingDbContext.cs`, and Phase 2.

## Saga and compensation

```mermaid
sequenceDiagram
  participant P as Payments Outbox
  participant C as PaymentCapturedConsumer
  participant H as ResolveCapturedPaymentHandler
  participant B as Booking confirmation contract
  participant R as Payments resolution store and Outbox
  participant F as Fulfillment process manager
  participant T as Ticketing
  P->>C: PaymentCapturedV1
  C->>H: dispatch ResolveCapturedPayment
  H->>B: confirm reservation using payment identity
  B-->>H: confirmation disposition
  H->>R: persist resolution and PaymentBookingResolvedV1
  R->>F: publish PaymentBookingResolvedV1
  alt confirmation accepted
    F->>T: issue tickets idempotently
  else late, rejected, or conflicting confirmation
    F->>P: request refund
    P-->>F: refund outcome
  end
```

Fulfillment persists process state and effect jobs. It does not create a cross-module transaction. Each step is retriable and uses stable identities; compensation is a new business action, not rollback of earlier module commits. Implementation: `Fulfillment.Domain/FulfillmentProcess.cs`, `Fulfillment.Infrastructure/FulfillmentStore.cs`, `FulfillmentConsumer.cs`, `FulfillmentWorker.cs`, `Ticketing.Infrastructure/TicketingStore.cs`, and `Payments.Infrastructure/PaymentRefunds.cs`.

## Lease and fencing

```mermaid
sequenceDiagram
  participant W1 as Worker A (owner A, fence 4)
  participant DB as PostgreSQL row
  participant W2 as Worker B
  W1->>DB: claim lease, fence becomes 4
  Note over W1,DB: worker pauses; lease expires
  W2->>DB: takeover; fence becomes 5
  W1->>DB: stale completion with fence 4
  DB-->>W1: update affects zero rows
  W2->>DB: completion with fence 5
  DB-->>W2: accepted
```

Fencing is enforced by the database write predicate, not by an in-memory lease timer. The real Outbox and worker stores use owner/fence checks; a separate Booking lease experiment is test-only. Leases do not guarantee that only one worker is executing; fencing prevents a stale owner from committing a protected state transition.

## Deployment and observability

```mermaid
flowchart LR
  Dev[Developer] --> Compose[Docker Compose]
  Compose --> Api[CinemaTicket.Api]
  Compose --> Pg[(PostgreSQL)]
  Compose --> Broker[(RabbitMQ)]
  Api --> Pg
  Api --> Broker
  Api -. optional OTLP traces, metrics, logs .-> OTel[OTel Collector]
  OTel --> Sink[Local observability sink]
  K6[k6 capped workloads] --> Api
```

`compose.yaml` is the development stack; `perf/compose.yaml` is an isolated resource-capped measurement stack. OpenTelemetry export is opt-in via host configuration. Custom metrics report Outbox backlog/publication, reconciliation backlog, and consumer timing. Telemetry callbacks are guarded so observation exceptions do not prevent durable workers from progressing. k6 durations, VUs, polling loops, and abort-on-failure thresholds are bounded in `perf/k6`.

## Key decisions and limits

- [ADR-0001](adr/ADR-0001-modular-monolith.md): one deployable modular monolith and dependency direction.
- [ADR-0002](adr/ADR-0002-domain-identity.md): domain identity behavior.
- [ADR-0003](adr/ADR-0003-result-and-problem-details.md): expected Result outcomes and presentation mapping.
- [ADR-0004](adr/ADR-0004-application-dispatcher.md): custom typed CQRS dispatcher and scoped pipelines.
- [ADR-0005](adr/ADR-0005-catalog-aggregate-boundaries.md): Catalog aggregate and persistence ownership.
- [Known limitations](KNOWN-LIMITATIONS.md): explicit laboratory assumptions, untested paths, and exclusions.

The strongest evidence is deterministic tests and real PostgreSQL/RabbitMQ integration tests described in the phase reports. Hosted CI run 49216844134 passed for the Phase 6 baseline commit. Local Phase 7 verification is recorded separately in `EXECUTION-STATE.md`; passing tests do not establish production readiness.
