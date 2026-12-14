# CinemaTicket

CinemaTicket is an advanced .NET engineering laboratory for senior engineers and technical leaders. It demonstrates a Modular Monolith with six bounded modules and focuses on Booking, durable idempotency, Payments, Outbox/Inbox messaging, Saga compensation, Ticketing, concurrency, observability, and failure recovery. It is an educational system, not a commercial cinema platform or production-ready service.

<div dir="rtl" lang="fa">

## دورهٔ آموزشی فارسی

[راهنمای ۳۳ جلسهٔ <span dir="ltr">CinemaTicket</span>](LEARNING.fa.md) نقطهٔ شروع دوره است. راهنمای هر بخش در صفحهٔ همان پوشه، درس‌های مرتبط، سورس و تست‌های آن بخش را نشان می‌دهد.

- [سورس پروژه](src/)
- [تست‌ها](tests/)
- [آزمایش‌های کارایی](perf/)
- [مستندات پروژه](docs/)
- [ثبت پیشرفت دوره](docs/education/LEARNING-STATE.fa.md)

</div>

## Architecture

The ASP.NET Core API is the composition root. Each module owns its domain, application workflows, contracts, infrastructure, PostgreSQL schema, migrations, and presentation routes where applicable. Modules communicate through versioned contracts, not cross-module database access. RabbitMQ carries at-least-once messages; transactional Outbox and Inbox records protect local state transitions. PostgreSQL transactions, unique constraints, conditional updates, leases, and fencing protect concurrent work.

See [the architecture reference](docs/ARCHITECTURE.md) for diagrams and source paths, [known limitations](docs/KNOWN-LIMITATIONS.md), and the [Persian senior engineering roadmap](docs/education/STUDY-ROADMAP.fa.md).

## Prerequisites

- .NET SDK 10.0.403 (selected by `global.json`)
- Docker Engine and Docker Compose v2 for PostgreSQL, RabbitMQ, and real integration tests
- Optional: `actionlint` for CI workflow linting; k6 and Docker Compose for the isolated load-test lab

The project centrally manages NuGet package versions, enables NuGet Audit, and targets PostgreSQL. Never use or reset your development database for tests; database tests create uniquely named disposable databases. See [Development Database](docs/Development-Database.md).

## Reproduce locally

From a clean checkout:

```bash
dotnet restore CinemaTicket.slnx -p:NuGetAuditMode=all
dotnet build CinemaTicket.slnx --configuration Release --no-restore
```

Database-independent suites:

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --no-build --filter 'Category!=Database&Category!=Messaging'
dotnet test tests/CinemaTicket.ArchitectureTests -c Release --no-build --filter 'Category!=Database&Category!=Messaging'
dotnet test tests/CinemaTicket.IntegrationTests -c Release --no-build --filter 'Category!=Database&Category!=Messaging'
```

Run all tests with real PostgreSQL and RabbitMQ using the test connection variables documented in [Development Database](docs/Development-Database.md), then:

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --no-build --filter 'Category=Database&Category!=Messaging'
dotnet test tests/CinemaTicket.IntegrationTests -c Release --no-build --filter 'Category=Messaging'
```

Run migration and dependency checks:

```bash
dotnet tool restore
for module in Catalog Scheduling Booking Payments Ticketing Fulfillment; do
  dotnet ef migrations has-pending-model-changes \
    --project "src/Modules/$module/$module.Infrastructure" \
    --startup-project src/Hosts/CinemaTicket.Api \
    --context "${module}DbContext" --configuration Release --no-build
done
dotnet package list --project CinemaTicket.slnx --no-restore --vulnerable --include-transitive
git diff --check
```

For local dependencies and application startup, follow [Development Database](docs/Development-Database.md) and `.env.example`. The host does not apply schema migrations automatically. Apply migrations explicitly to a disposable database before starting features that need them. To reproduce performance measurements, follow [the bounded load-test runbook](docs/performance/LOAD-TEST-RUNBOOK.md); it uses a separate disposable Compose project and workload data.

## Project status

Phase 6 passed hosted CI at the baseline commit and its full local quality gate. Phase 7 verification and final readiness are tracked in [execution state](docs/EXECUTION-STATE.md) and [progress](docs/PROGRESS.md). Remaining laboratory limitations are listed in [KNOWN-LIMITATIONS.md]. The project makes no production-readiness claim.
