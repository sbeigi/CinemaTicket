# Local PostgreSQL

The development database uses the official PostgreSQL `18.7-alpine3.25` image. It listens on the host loopback address (default `127.0.0.1:5432`) and on port `5432` inside the Compose network. Other Compose services can connect to host `postgres`, port `5432`; host tools connect to `localhost` and the configured `POSTGRES_PORT`. The loopback binding does not publish the database on external interfaces.

The API reads its database connection string from the standard .NET key `ConnectionStrings:Catalog` (environment variable `ConnectionStrings__Catalog`). Configure it in your shell before running the API; do not put real credentials in tracked files. For example, in PowerShell:

```powershell
$env:ConnectionStrings__Catalog = "Host=localhost;Port=5432;Database=cinematicket;Username=cinematicket_dev;Password=<your-local-password>"
dotnet run --project src/Hosts/CinemaTicket.Api
```

PostgreSQL integration tests require `CINEMATICKET_TEST_CONNECTION_STRING` to point to a dedicated database named `cinematicket_task00641_test`. The test fixture verifies that exact database name before using EF `EnsureDeleted` and `EnsureCreated`, then removes the disposable database after the tests. Do not point this setting at the development database. This test-only database setup is separate from production migrations; the API does not initialize schemas automatically.

The `CatalogDbContext` uses the `catalog` default schema and stores its EF migration history in `catalog.__CatalogMigrationsHistory`. These settings do not create the schema, and the API does not create databases or apply migrations during startup. `/health/live` does not depend on PostgreSQL; `/health/ready` checks Catalog database connectivity and returns a generic status without connection details.

## Start and inspect

Copy `.env.example` to `.env` and set a local development password. `.env` is ignored by Git.

```sh
docker compose up -d
docker compose ps
docker compose logs postgres
docker compose exec postgres pg_isready -U "$POSTGRES_USER" -d "$POSTGRES_DB"
```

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
