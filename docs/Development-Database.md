# Local PostgreSQL

The development database uses the official PostgreSQL `18.7-alpine3.25` image. It listens on the host loopback address (default `127.0.0.1:5432`) and on port `5432` inside the Compose network. Other Compose services can connect to host `postgres`, port `5432`; host tools connect to `localhost` and the configured `POSTGRES_PORT`. The loopback binding does not publish the database on external interfaces.

The API reads its database connection string from the standard .NET key `ConnectionStrings:Catalog` (environment variable `ConnectionStrings__Catalog`). Configure it in your shell before running the API; do not put real credentials in tracked files. For example, in PowerShell:

```powershell
$env:ConnectionStrings__Catalog = "Host=localhost;Port=5432;Database=cinematicket;Username=cinematicket_dev;Password=<your-local-password>"
dotnet run --project src/Hosts/CinemaTicket.Api
```

PostgreSQL integration tests require `CINEMATICKET_TEST_CONNECTION_STRING` to contain connection settings for a **dedicated test PostgreSQL server**. The fixture treats the configured database name as server configuration only: it connects to the `postgres` maintenance database, creates a uniquely named `cinematicket_test_<guid>` database, creates the temporary test schema, and drops only the database it successfully created. Tests fail clearly when this setting is missing; database-required tests are never skipped. Use a dedicated test server or credentials authorized to create and drop databases. Do not use production credentials. The development database is not selected, reset, or deleted by the fixture. Temporary test database creation is separate from production migrations; the API does not initialize schemas automatically.

Run the database-independent tests without configuring the test connection string:

```powershell
Remove-Item Env:CINEMATICKET_TEST_CONNECTION_STRING -ErrorAction SilentlyContinue
dotnet test --filter "Category!=Database"
```

Set the connection string to the dedicated test server. The fixture uses a generated database name, so the configured `Database` value can be `postgres`.

```powershell
$env:CINEMATICKET_TEST_CONNECTION_STRING = "Host=localhost;Port=5432;Database=postgres;Username=<test-user>;Password=<test-password>"
dotnet test --filter "Category=Database&Category!=Messaging"
```

Database tests use independent generated names and clean up their own database after execution. They require server-level `CREATE DATABASE` and `DROP DATABASE` privileges.

The `CatalogDbContext` uses the `catalog` default schema and stores its EF migration history in `catalog.__CatalogMigrationsHistory`. These settings do not create the schema, and the API does not create databases or apply migrations during startup. `/health/live` does not depend on PostgreSQL; `/health/ready` checks **Catalog database connectivity only** and returns a generic status without connection details. It does not check the other module schemas or RabbitMQ.

## Start and inspect

Copy `.env.example` to `.env` and set local PostgreSQL and RabbitMQ passwords. `.env` is ignored by Git.

```sh
docker compose up -d
docker compose ps
docker compose logs postgres
docker compose exec postgres pg_isready -U "$POSTGRES_USER" -d "$POSTGRES_DB"
```

## RabbitMQ and messaging tests

Compose starts RabbitMQ 4.3.6 with a dedicated named volume. The default loopback ports are 5672 for AMQP and 15672 for management. Set `Messaging__Enabled=true` and `Messaging__Uri` before starting the API to enable the Outbox worker and consumers. Apply the Scheduling, Booking, and Payments migrations before enabling messaging. Percent-encode credentials with reserved URI characters, including the password, and use `%2F` for the default vhost.

```powershell
$env:Messaging__Enabled = "true"
$env:Messaging__Uri = "amqp://<local-user>:<url-encoded-local-password>@127.0.0.1:5672/%2F"
dotnet run --project src/Hosts/CinemaTicket.Api
```

Use a separate disposable RabbitMQ instance and the dedicated PostgreSQL test server for messaging integration tests. Set `Messaging__Uri` to the test broker before running the messaging filter or full suite. Test hosts enable messaging individually and use unique queue and exchange names.

```powershell
$env:Messaging__Uri = "amqp://<test-user>:<url-encoded-test-password>@127.0.0.1:5672/%2F"
dotnet test --filter "Category=Messaging"
dotnet test
```

See the [Phase 3 report](phases/PHASE-03-MESSAGING.md) for recovery, requeue and retention procedures.

On PowerShell, inspect readiness with:

```powershell
docker compose exec postgres sh -c 'pg_isready -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
```

## Connect

From the host, use `psql -h localhost -p <POSTGRES_PORT> -U <POSTGRES_USER> -d <POSTGRES_DB>` and enter the password from `.env` when prompted. Inside another Compose service, use host `postgres` and port `5432` with the same database credentials.

To check the server release and run a test query:

```sh
docker compose exec postgres psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c 'SELECT version(), current_database(), current_user;'
```

## Stop and reset

`docker compose stop` stops the database and keeps its container and data. `docker compose down` removes the container and network but preserves the named data volume; starting it again with `docker compose up -d` reuses that data.

**Destructive reset:** `docker compose down -v` deletes the named `postgres_data` volume and all database data. The next `up` creates an empty database. This cannot be undone unless you have a backup.

## Task 006.1 runtime note

The Docker Hub pull in the Task 006.1 Windows/WSL environment returned `403 Forbidden` when Docker requested image referrers metadata. Runtime verification completed by pulling the same versioned Docker Library image from `public.ecr.aws/docker/library/postgres:18.7-alpine3.25` and locally tagging it as `postgres:18.7-alpine3.25` for Compose. This is only an image transport workaround; the Compose file continues to identify the official `postgres:18.7-alpine3.25` image. No credentials were used in the documentation for this workaround.

## Explicit Catalog migrations

Catalog migrations are owned by `Catalog.Infrastructure`; EF history is stored at `catalog.__CatalogMigrationsHistory`. Restore the pinned tool with `dotnet tool restore`. Set `ConnectionStrings__Catalog` in the shell to the intended PostgreSQL target, then run explicit commands such as:

```powershell
$env:ConnectionStrings__Catalog = "Host=localhost;Port=5432;Database=<database>;Username=<user>;Password=<local-password>"
dotnet ef migrations list --project src/Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj --startup-project src/Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj --context CatalogDbContext
dotnet ef database update --project src/Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj --startup-project src/Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj --context CatalogDbContext
```

The API never applies migrations automatically. Review the resolved connection target before running `database update`; do not run it against the development database without explicit authorization. Do not put credentials in command examples, tracked files, or logs.

Seat number and row/position uniqueness are PostgreSQL `DEFERRABLE INITIALLY DEFERRED` constraints installed with SQL in the module migration. They are intentionally absent from the EF model and model snapshot so EF does not try to order swap updates around modeled unique indexes. Future Catalog migrations must preserve these constraints explicitly; EF snapshot comparison cannot detect their presence or drift.

## Scheduling, Booking, and Payments migrations

For a fresh disposable database, apply Catalog, Scheduling, Booking, then Payments explicitly. Set `ConnectionStrings__Catalog`, `ConnectionStrings__Scheduling`, `ConnectionStrings__Booking`, and `ConnectionStrings__Payments` to the intended disposable target. Scheduling, Booking, and Payments fall back to the Catalog connection string.

```powershell
dotnet tool restore
dotnet ef database update --project src/Modules/Catalog/Catalog.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context CatalogDbContext
dotnet ef database update --project src/Modules/Scheduling/Scheduling.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context SchedulingDbContext
dotnet ef database update --project src/Modules/Booking/Booking.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context BookingDbContext
dotnet ef database update --project src/Modules/Payments/Payments.Infrastructure --startup-project src/Hosts/CinemaTicket.Api --context PaymentsDbContext
```

Use the same project and context arguments with `dotnet ef migrations has-pending-model-changes` to compare each current model with its build-time snapshot. History tables are `catalog."__CatalogMigrationsHistory"`, `scheduling."__SchedulingMigrationsHistory"`, `booking."__BookingMigrationsHistory"`, and `payments."__PaymentsMigrationsHistory"`.

### Booking configuration

| Environment variable | Default | Supported values |
| --- | --- | --- |
| `Booking__Reservation__Duration` | `00:05:00` | 1 second through 30 minutes as a `TimeSpan` |
| `Booking__Expiration__Enabled` | `false` | Set to `true` after applying the Booking migration to run the hosted worker |
| `Booking__Expiration__BatchSize` | `25` | 1 through 200 reservations per poll |
| `Booking__Expiration__PollInterval` | `00:00:02` | 1 second through 1 minute as a `TimeSpan` |

Each worker iteration uses a fresh scope and at most one transaction per expired reservation. With the worker disabled, expired holds remain unavailable. Set the worker flag on each participating host to exercise cooperation through PostgreSQL.

Phase 2 adds the Booking migration `DurableReservationIdempotency`. Apply it before running a host that accepts reservation creation requests with `Idempotency-Key`. The command above upgrades a Phase 1 Booking schema in place. Rolling back that migration removes retained replay records. Use a disposable database when verifying the rollback.

With the Booking worker enabled, each poll also removes at most `Booking__Expiration__BatchSize` completed replay records older than 24 hours. Keys can remain past the retry window when cleanup is disabled or falls behind. [Phase 2 request contract](phases/PHASE-02-IDEMPOTENCY.md#public-contract)
