# CADS Central Data Service

.NET 10 modular monolith using Clean (Onion) architecture, PostgreSQL, S3 and SQS. See `README.md` for local setup.

## Layout

- `src/Cads.Cds` - host: startup, authentication, middleware
- `src/Modules/Cads.Cds.<Module>` - `Api`, `Ingester`, `MiBff`, `StorageBridge`, `SystemAdmin`,
  each split into web, `.Application`, `.Core` and `.Infrastructure`
- `src/BuildingBlocks` - code shared by modules
- `src/ApiSurface` - DTOs and messages
- `tests` - unit and integration tests

## Before adding code

Read `architecture-review/references/rules.md` for where things go and how to name them.
Check BuildingBlocks for an existing implementation before writing a new one.
Do not copy the patterns listed in `tests/Cads.Cds.Tests.Unit/Architecture/KnownExceptions.cs`.

## Checks before a PR

    dotnet build Cads.Cds.sln -warnaserror
    dotnet format Cads.Cds.sln --verify-no-changes
    dotnet test Cads.Cds.sln --filter Dependence!=testcontainers

Integration tests need Docker and run separately:

    dotnet test cads.integrationtests.proj --filter Dependence=testcontainers -p:BuildInParallel=false
