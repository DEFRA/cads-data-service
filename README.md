# CADS Central Data Service (CDS)

## Table of Contents

- [Overview](#overview)
- [Prerequisites](#prerequisites)
- [Project Structure](#project-structure)
- [Authentication](#authentication)
- [Getting Started](#getting-started)
  - [Repository Layout](#repository-layout)
  - [Backend setup](#backend-setup)
  - [Running the Application](#running-the-application)
- [Accessing Services](#accessing-services)
- [Verifying Everything Is Running](#verifying-everything-is-running)
- [OpenApi documentation and testing](#openapi-documentation-and-testing)
- [Testing](#testing)
- [Development](#development) 
  - [Database](#database)
  - [Liquibase Workflow Guide](#liquibase-workflow-guide)

## Overview

The CADS Central Data Service (CDS) will provide a central authoritative store of animal data across GB.

The CDS will provide a single data system and reporting service bringing together all GB livestock data to enable faster disease control, value-added services to industry, integration with national livestock systems, policy insight and compliance across DEFRA and partner bodies.

Objectives:

 - Integrate and standardise animal data across species and sources
 - Improve timeliness and accuracy of traceability data
 - Enable secure, governed data access for analytics and policy use
 - Support transition to nation-specific multi-species traceability regimes

**Technology Stack:**
- .NET 10
- ASP.NET Core
- PostgreSQL
- AWS S3
- AWS SQS
- AWS (LocalStack for local development)
- Docker & Docker Compose

### MI report jobs

`Modules:MiBff:EnableReporting` defaults to `true`. Set it to `false` (or set
`Modules__MiBff__EnableReporting=false` as an environment variable) before starting
the application in environments without the reporting buckets. This disables the
report job endpoints, workers, queue and MiBff S3 client and health-check setup.
Report listing and permissions endpoints remain available. Restart the application
after changing the setting.

`gb_cattle_deaths`, `gb_cattle_registrations` and `gb_cattle_imports` use asynchronous
report jobs. Submit parameters to `POST /api/v1/bff/mi/reports/{reportKey}/jobs`
to receive a job ID (202 Accepted), then poll
`GET /api/v1/bff/mi/reports/{reportKey}/jobs/{jobId}` until complete.
Retrieve results with `GET /api/v1/bff/mi/reports/{reportKey}/job/{jobId}?fileType=json`
for paged JSON (`page` defaults to 1), or `fileType=xlsx` for a download URL.
Registrations require `year` and `month`; deaths and imports require `year`.
Jobs store encrypted JSON, with XLSX generated on retrieval. The synchronous
`POST /api/v1/bff/mi/reports/{reportKey}` endpoint has been removed.

Every 15 minutes, the cleanup worker on each replica will attempt to claim up to 50 `complete` jobs whose `updated_at`
is at least 30 minutes old. Claims atomically set `expiring`, using PostgreSQL
`FOR UPDATE SKIP LOCKED` so replicas do not clean up the same job. The worker deletes
the internal encrypted JSON and any external XLSX, then marks the job `expired`.
Both reporting bucket credentials need `s3:DeleteObject` permission.
Cleanup failures set `failed` with a stage-specific error in the job row and logs;
they are not retried. Jobs left `expiring` by a hard crash, or when the final status
cannot be saved, require manual intervention. XLSX publication holds a job row lock
and rechecks its status to prevent uploads recreating files after cleanup.

## Prerequisites

- **.NET 10 SDK** - [Download](https://dotnet.microsoft.com/download/dotnet/10.0)
- **Docker & Docker Compose** - [Download](https://www.docker.com/products/docker-desktop)
- **Git** - [Download](https://git-scm.com/)
- **CADS Tools** - [CADS Tools](https://github.com/DEFRA/cads-tools)
- **CADS Data Seed** - [CADS DATA SEED](https://github.com/DEFRA/cads-data-seed)
- **CADS Bridge** - [CADS Tools](https://github.com/DEFRA/cads-bridge)
- **CADS Admin Frontend** - [CADS MIS](https://github.com/DEFRA/cads-admin-frontend)
- **CADS MIS (optional)** - [CADS MIS](https://github.com/DEFRA/cads-mis)
- **AWS CLI** - [Download](https://docs.aws.amazon.com/cli/latest/userguide/install-cliv2.html)

## Project Structure

```
/Cads.Cds.sln
/src
  /Cads.Cds                          <-- HOST (Composition Root)
    Program.cs
    appsettings.json
    /Configuration
    /Middleware
      ExceptionHandlingMiddleware.cs
    /Setup
      ModuleRegistration.cs
      ServiceCollectionExtensions.cs
      HostBuilderExtensions.cs

  /ApiSurface                        <-- Shared API contracts
    /Contracts
    /DTOs
    /Events

  /BuildingBlocks                    <-- Shared cross-cutting foundation
    /Cads.Cds.BuildingBlocks.Core
    /Cads.Cds.BuildingBlocks.Application
    /Cads.Cds.BuildingBlocks.Infrastructure
    /Cads.Cds.BuildingBlocks.Testing.Support

  /Modules                           <-- Vertical feature modules
    /Cads.Cds.Api
      /Cads.Cds.Api.Core
      /Cads.Cds.Api.Application
      /Cads.Cds.Api.Infrastructure
      /Cads.Cds.Api (Host-facing API surface)

    /Cads.Cds.Ingester
      /Cads.Cds.Ingester.Core
      /Cads.Cds.Ingester.Application
      /Cads.Cds.Ingester.Infrastructure
      /Cads.Cds.Ingester (Host-facing worker surface)

    /Cads.Cds.MiBff
      /Cads.Cds.MiBff.Core
      /Cads.Cds.MiBff.Application
      /Cads.Cds.MiBff.Infrastructure
      /Cads.Cds.MiBff (Host-facing API surface)

    /Cads.Cds.StorageBridge
      /Cads.Cds.StorageBridge.Core
      /Cads.Cds.StorageBridge.Application
      /Cads.Cds.StorageBridge.Infrastructure
      /Cads.Cds.StorageBridge (Host-facing worker surface)

    /Cads.Cds.SystemAdmin
      /Cads.Cds.SystemAdmin.Core
      /Cads.Cds.SystemAdmin.Application
      /Cads.Cds.SystemAdmin.Infrastructure
      /Cads.Cds.SystemAdmin (Host-facing worker surface)

  /Database
    /Liquibase
    /Scripts
    /SeedData

/tests
  Cads.Cds.Tests.Unit
  
  /BuildingBlocks
    Cads.Cds.BuildingBlocks.Core.Tests.Unit
    Cads.Cds.BuildingBlocks.Application.Tests.Unit
    Cads.Cds.BuildingBlocks.Infrastructure.Tests.Unit

  /Modules
    /Api
      Cads.Cds.Api.Tests.Component
      Cads.Cds.Api.Tests.Integration
      Cads.Cds.Api.Core.Tests.Unit
      Cads.Cds.Api.Application.Tests.Unit
      Cads.Cds.Api.Infrastructure.Tests.Unit
      Cads.Cds.Api.Testing.Support

    /Ingester
      Cads.Cds.Ingester.Tests.Component
      Cads.Cds.Ingester.Tests.Integration
      Cads.Cds.Ingester.Core.Tests.Unit
      Cads.Cds.Ingester.Application.Tests.Unit
      Cads.Cds.Ingester.Infrastructure.Tests.Unit
      Cads.Cds.Ingester.Testing.Support

    /MiBff
      Cads.Cds.MiBff.Tests.Component
      Cads.Cds.MiBff.Tests.Integration
      Cads.Cds.MiBff.Core.Tests.Unit
      Cads.Cds.MiBff.Application.Tests.Unit
      Cads.Cds.MiBff.Infrastructure.Tests.Unit
      Cads.Cds.MiBff.Testing.Support

    /StorageBridge
      Cads.Cds.StorageBridge.Tests.Component
      Cads.Cds.StorageBridge.Tests.Integration
      Cads.Cds.StorageBridge.Core.Tests.Unit
      Cads.Cds.StorageBridge.Application.Tests.Unit
      Cads.Cds.StorageBridge.Infrastructure.Tests.Unit
      Cads.Cds.StorageBridge.Testing.Support

    /SystemAdmin
      Cads.Cds.SystemAdmin.Tests.Component
      Cads.Cds.SystemAdmin.Tests.Integration
      Cads.Cds.SystemAdmin.Core.Tests.Unit
      Cads.Cds.SystemAdmin.Application.Tests.Unit
      Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit
      Cads.Cds.SystemAdmin.Testing.Support
```

### Project Dependency Flow

![Project Dependencies Diagram](./docs/diagrams/project-dependencies/project-dependencies.png)

### Project Details

#### Cads.Cds (Host)

The composition root of the Modular Monalithic Service.

This is responsible for:

 - how the application starts
 - middleware
 - configuration
 - logging
 - dependency injection & wiring up the modules

#### ApiSurface (Shared Contracts)

A **shared contract layer** used across all modules.

Contains:
- DTOs
- API request/response models
- Event contracts
- Shared enums and value objects

This ensures all modules do not need to reference each other.

#### BuildingBlocks (Shared Foundation)

These are stable, reusable building blocks that modules depend on.

- Core: domain primitives, exceptions, abstractions
- Application: behaviours, pipelines, interfaces
- Infrastructure: shared infrastructure (JSON, AWS helpers etc)
- Testing.Support: reusable test fixtures, mocks, helpers

#### Modules

Each module is a vertical slice with clean internal layering@

```
Module.Surface → Module.Infrastructure → Module.Application → Module.Core
```

Each module is fully isolated and independently testable.

#### Database

Contains:
- Liquibase changelogs
- SQL scripts
- Seed data

This is the authoritative source of schema evolution.

#### Tests

Tests are structured to mirror the production code:

- Unit tests for each layer
- Component tests for module surfaces
- Integration tests for module infrastructure
- Shared test utilities in Testing.Support

This structure ensures clarity, isolation, and high coverage.

## Authentication

### API Key
Used for internal service‑to‑service calls.

### AWS STS
Used for internal service‑to‑service calls.

Settings (`AuthenticationConfiguration:AwsSts`), set per environment in `cdp-app-config` (locally in `docker-compose.override.yml`):

| Setting | Meaning |
|---|---|
| `Enabled` | Feature flag for the scheme |
| `Audience` | This service's own identity; tokens for another service are rejected |
| `TrustedOrgId` | AWS Organization ID the caller must belong to |
| `Environment` | Must match the caller's `principal_tags.Environment` |
| `RequireHttpsMetadata` | `false` only for a local http mock |

Allowed callers and their scopes are listed in `Acl:StsClients`, keyed by the caller's `ServiceName`.

### Cognito
Used for external user authentication (e.g., mobile/web).

### Azure AD
Used for internal staff / enterprise users.

### Policies
Different scheme support applies for different groups of endpoints.

## Getting Started

### Repository Layout

Your local workspace should contain all three repos side‑by‑side:

```
D:\git\cads-data-service      # Backend (this repo)
D:\git\cads-bridge            # Cads Bridge Backend
D:\git\cads-mis               # Cads MIP Frontend
D:\git\cads-admin-frontend    # Cads Admin Frontend
D:\git\cads-tools             # Shared infra, OIDC mock, harness scripts
D:\git\cads-data-seed         # Private repository containing pseudo-anonymised reference data for testing
```

Clone them like this:

```
git clone https://github.com/DEFRA/cads-data-service.git
git clone https://github.com/DEFRA/cads-bridge.git
git clone https://github.com/DEFRA/cads-mis.git
git clone https://github.com/DEFRA/cads-admin-frontend.git
git clone https://github.com/DEFRA/cads-tools.git
git clone https://github.com/DEFRA/cads-data-seed.git
```

### Backend setup

**Restore NuGet packages:**

```bash
dotnet restore
```

**Create a .env file in the backend root:**

These values are used by the backend’s Docker Compose:
   
```bash
ENV=local
POSTGRES_USER=postgres
POSTGRES_PASSWORD=*****
POSTGRES_DB=cads_data_service
POSTGRES_REF_DB=reference_schema
PGADMIN_EMAIL=pgadmin@pgadmin.com
PGADMIN_PASSWORD=*****
STORAGE_MANAGER_SALT=*****
ENCRYPTION_CURRENTKEYID=V1
ENCRYPTION_KEY==*****
```

Passwords can be anything for local development.

`STORAGE_MANAGER_SALT` must match cads-bridge's `DataLoad__Salt` so both services
decrypt the same CTSM files.

### Running the Application

The backend now uses a unified orchestration script:

```
platform/platform.sh
```

This script starts:

- Shared infra (Postgres, Redis, LocalStack, OIDC mock)
- Imports reference data from `cads-data-seed` into the s3 bucket in LocalStack
- Backend projects (`cads-data-service`, `cads-bridge`)
- Frontend projects (`cads-mis`, `cads-admin-frontend`)
- Or any combination you want

It delegates infra to `cads-tools/harness/run-harness.sh`.

#### platform.sh — Commands

**Start shared infra only**

```
./platform/platform.sh tools
```

Starts:
- Postgres
- Redis
- LocalStack (S3, SQS)
- Imports reference data from `cads-data-seed` into the s3 bucket in LocalStack
- OIDC mock

**Start 'cads-data-service' + shared infra**

```
./platform/platform.sh cds
```

Starts:
- cads-data-service
- pgAdmin
- Liquibase migration
- Reference postgres database

**Start 'cads-bridge' + shared infra**

```
./platform/platform.sh bridge
```

Starts:
- cads-bridge

**Start 'cads-mis' + shared infra**

```
./platform/platform.sh mis
```

**Start 'cads-admin-frontend' + shared infra**

```
./platform/platform.sh admin
```

**Start everything (all frontends / backends + infra)**

```
./platform/platform.sh all
```

**Stop everything**

To stop everything without removing the postgresql data volume, use:
```
./platform/platform.sh down
```
To remove the postgresql data volume and start with a clean slate, use the `--clean` flag.
```
./platform/platform.sh down --clean
```

This stops:
- cads-data-service
- cads-bridge
- cads-mis
- cads-admin-frontend
- Shared infra

#### Mac Users — Architecture Override

Mac developers must specify their architecture when starting the backend or full platform.

**Mac Intel**

```
./platform/platform.sh backend --mac-intel
```

**Mac ARM (M1/M2/M3)**

```
./platform/platform.sh backend --mac-arm
```

**Full platform (all frontends / backends + infra)**

```
./platform/platform.sh all --mac-arm
```

Windows/Linux users do not need an override.

#### Data seeding optional argument

You can command the platform script to copy the seed data from your locally cloned cads-data-seed repository into the LocalStack S3 bucket, `cads-internal-bucket` on startup with the `--sync-data-seed` flag:

```
./platform/platform.sh backend --sync-data-seed
```

This is an optional flag and if not used the syncing of the data seed scripts into the localstack bucket will be skipped.

#### Generate SystemAdmin local development seed files

`LocalDevelopmentSeedDataGenerator.GenerateAsync` creates one JSON file per supplied DbContext, with generated rows for each mapped table. Resolve and pass all six SystemAdmin contexts (`SystemAdminReadDbContext`, `SystemAdminWriteDbContext`, `CadsGQDbContext`, `CtsGQDbContext`, `CtsAuditGQDbContext`, and `CtsTransactionsGQDbContext`) from a local DI scope:

```csharp
await LocalDevelopmentSeedDataGenerator.GenerateAsync(
    Path.Combine(AppContext.BaseDirectory, "seed-data"),
    dbContexts,
    rowsPerTable: 1,
    seed: 123);
```

This writes synthetic sample data only; it does not connect to or modify databases. Foreign keys are linked to generated principal keys within the same DbContext seed file; optional references to principals not represented by that context are set to null, while required unresolved references stop generation. Pass `includedDbContextTypes` to generate seed files only for selected DbContext types; included contexts must still contain the principals required by their foreign keys. Other database constraints (such as unique indexes or check constraints) can still reject synthetic values. Use the importer below to validate a file first; invalid data is rolled back, not partially applied.

To generate and import seed files automatically at application startup, set `Modules__SystemAdmin__LocalDevelopmentSeedData__Enabled=true` in the local environment (for example, in `docker-compose.override.yml`). This feature refuses to run outside the `Development` environment. Optional settings are `Modules__SystemAdmin__LocalDevelopmentSeedData__OutputDirectory` (defaults to `seed-data`), `Modules__SystemAdmin__LocalDevelopmentSeedData__RowsPerTable` (defaults to `1`), `Modules__SystemAdmin__LocalDevelopmentSeedData__Seed` (defaults to `1`), and `Modules__SystemAdmin__LocalDevelopmentSeedData__IncludedDbContexts` (defaults to `CadsGQDbContext`, `CtsAuditGQDbContext`, `CtsGQDbContext`, and `CtsTransactionsGQDbContext`). Configure included contexts by type name or fully qualified type name, for example `Modules__SystemAdmin__LocalDevelopmentSeedData__IncludedDbContexts__0=CadsGQDbContext`. Restart the application to truncate the `cads`, `cts`, `cts_audit`, and `cts_transactions` application data, reset identities, generate seed files for the included contexts, and import them. The read and write persistence contexts map the same file-import table, so neither is included by default. Imports remain insert-only; startup cleanup prevents existing seed keys from colliding.

#### Import SystemAdmin local development seed files

Import one seed file at a time using the matching DbContext, configured for your local PostgreSQL database. The importer rejects non-local PostgreSQL hosts, validates the file's context, tables, columns and required values against the EF model, preserves generated-on-add keys needed by foreign keys, and inserts without updating or deleting existing records. Each file is applied in a transaction. If a database constraint rejects rows (including foreign-key or uniqueness constraints), that file's transaction is rolled back.

```csharp
var dbContext = serviceProvider.GetRequiredService<CtsGQDbContext>();
var seedFile = Path.Combine(AppContext.BaseDirectory, "seed-data", "CtsGQDbContext.seed.json");

// Check model and database constraints without keeping the inserted rows.
await LocalDevelopmentSeedDataImporter.ImportAsync(seedFile, dbContext, validateOnly: true);

// Import after reviewing a successful validation.
await LocalDevelopmentSeedDataImporter.ImportAsync(seedFile, dbContext);
```

Import only files for contexts you intend to write to, and avoid importing duplicate tables from overlapping contexts (for example, both SystemAdmin read and write context files contain the shared file-import table). The local Compose configuration points its read and write connection strings at the local Postgres service; do not override this utility's local-host guard or point it at a shared environment. Imports do not upsert, so duplicate keys or unique values fail rather than overwrite existing data.

## Accessing Services

**'cads-data-service'**
http://localhost:5555

**'cads-bridge'**
http://localhost:5550

**'cads-mis'**
http://localhost:3000

**'cads-admin-frontend'**
http://localhost:3010

**pgAdmin**
http://localhost:16543

Login for pgAdmin:
- Email: pgadmin@pgadmin.com
- Password: (value from .env)

## Verifying Everything Is Running

```
docker compose ps
```

Or use Docker Desktop.

## Get a token from the oidc

Signs in through the browser using the authorization code flow and prints the tokens.

```
./platform/get-token.ps1                # cads-mis (default)
./platform/get-token.ps1 -App mis       # cads-mis
./platform/get-token.ps1 -App admin     # cads-admin-frontend
```

| App     | Client                      | Test user         | Default scopes                                                                         |
|---------|-----------------------------|-------------------|----------------------------------------------------------------------------------------|
| `mis`   | `local-cads-mis`            | `mip-viewer-user` | `reports.read`                                                                         |
| `admin` | `local-cads-admin-frontend` | `cads-admin-user` | `admin.db.execute`, `admin.s3.manager`, `admin.queue.manager`                          |

Both use the password `password`. Use `-Scopes "openid profile email ..."` to override the scopes.
Client details must match `oidc/config/clients.yml`.

## OpenApi documentation and testing

The CADS Data Services provides access to the OpenApi schema files directly or through an interactive web-based UI using [Scalar](https://scalar.com/products/api-references/integrations/aspnetcore/integration).

Currently there are two defined schemas which are versioned as "v1" and "v2".
They are served without authentication under `/documentation`. The CDP API Gateway forwards its default `/documentation/` entry to these routes, which is how the API appears in the CDP API directory.

| Route                                              | Content                              |
| -------------------------------------------------- | ------------------------------------ |
| `/documentation`                                   | Web page with links to every version |
| `/documentation/v1.json`, `/documentation/v1.yaml` | Version 1 OpenApi schema             |
| `/documentation/v2.json`, `/documentation/v2.yaml` | Version 2 OpenApi schema             |

To access the interactive API reference for testing each endpoint, simply navigate to http://localhost:5555/scalar.

### Testing

A guide for the testing standards can be [found here](https://eaflood.atlassian.net/wiki/spaces/LDD/pages/6435308220/Backend+development+testing+baseline).

Because the integration tests projects must be run in sequence they must be run using a special command - an unfiltere `dotnet test` of the whole solution will fail the integration tests. 

To execute all tests except integration tests:

```
dotnet test Cads.Cds.sln --filter Dependence!=testcontainers
```

To execute all integration tests:

```
dotnet test cads.integrationtests.proj --filter Dependence=testcontainers -p:BuildInParallel=false
```

Note: All test classes in *Tests.Integration.csproj projects must be decorated with Dependence=testcontainers, or this readme and check-pull-request.yml workflow must be updated

#### Test Code Coverage Reports

To generate test coverage reports locally during development, you can use the below:

Step 1: Install the report generator globally

```
dotnet tool install --global dotnet-reportgenerator-globaltool
```

Step 2: Run all tests except integration tests

```
dotnet test Cads.Cds.sln --collect:"XPlat Code Coverage" --filter Dependence!=testcontainers
```

Step 3: Create the report but exclude the `Cads.Cds.BuildingBlocks.Testing.Support` project

```
reportgenerator -reports:"**/TestResults/**/coverage.cobertura.xml" -targetdir:"coverage-report" -reporttypes:"Cobertura;Html;MarkdownSummary" -filefilters:"-*.g.cs" -assemblyfilters:"-*.Tests.*;-Cads.Cds.*.Testing.Support"
```

Before running steps 2 & 3, it is a good idea to delete any existing coverage report files to avoid interference from previous results.

```
Get-ChildItem -Directory -Recurse -Filter "TestResults" | Remove-Item -Recurse -Force
Get-ChildItem -Directory -Recurse -Filter "coverage-report" | Remove-Item -Recurse -Force
```

## Development

### Database
The database schema is managed using [Liquibase](https://www.liquibase.org/).
The database schema is defined in the `changelog` directory with the various migrations defined in the `db.changelog.xml` file.
When docker-compose is run, any outstanding migrations will be applied to the database automatically and the liquibase container will continue to run.
A migration can be automatically generated using the following command:

```
docker exec -it cads_cds-liquibase-1 liquibase \
  --url=jdbc:postgresql://postgres:5432/<POSTGRES_DB> \
  --username=<POSTGRES_USER> \
  --password=<POSTGRES_PASSWORD> \
  --changelog-file=changelog/<new-migration-name>.sql \
  generate-changelog
```

Ensure to replace the postgres username, password and database name with the values from the `.env` file and specify the new migration name.
The newly generated migration will be placed in the `changelog` directory. Ensure that this is reviewd before adding an entry for this in the `db.changelog.xml` file and committing the change.

### Liquibase Workflow Guide

See detailed `Liquibase Workflow Guide` [here](./changelog/ReadMe.md).

### About the licence

The Open Government Licence (OGL) was developed by the Controller of Her Majesty's Stationery Office (HMSO) to enable
information providers in the public sector to license the use and re-use of their information under a common open licence.

It is designed to encourage use and re-use of information freely and flexibly, with only a few conditions.