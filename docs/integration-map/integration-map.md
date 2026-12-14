# CADS integration map

Built from source on 13 December 2026 (`main` branches, including local working-tree state).
This page shows what the code can do. For what is configured in each environment, see
[environments.md](environments.md). AWS API Gateway routing is not visible in either.

## Who calls who

```mermaid
flowchart LR
    admin["cads-admin-frontend"]
    mis["cads-mis"]
    bridge["cads-bridge"]
    lis["lis-api-cattle<br/>(another team)"]
    other["ls-keeper-data-api<br/>(in ACL, repo not reviewed)"]
    cds["cads-data-service"]
    entra(["Entra ID"])

    admin -. "sign-in and tokens" .-> entra
    mis -. "sign-in and tokens" .-> entra
    admin -- "Entra bearer<br/>admin.db.execute, admin.s3.manager, admin.queue.manager" --> cds
    admin -- "Entra bearer<br/>admin.queue.manager" --> bridge
    mis -- "Entra bearer<br/>reports.read" --> cds
    bridge -- "AWS STS bearer, or Basic API key" --> cds
    lis -- "Basic API key<br/>(+ x-api-key if set)" --> cds
    other -. "AWS STS allowed" .-> cds
```

## Calls

| Caller | Callee | Endpoints | Callee policy | Caller sends |
|---|---|---|---|---|
| cads-admin-frontend | data-service | `GET /api/v1/systemadmin/sqs/queues...`, `POST .../dlq/replay[/{messageId}]` | scope `admin.queue.manager` | Entra user token |
| cads-admin-frontend | data-service | `POST /api/v1/systemadmin/db-admin-cts-import` | scope `admin.db.execute` | Entra user token |
| cads-admin-frontend | data-service | `GET /api/v1/storage/s3/buckets`, `.../objects`, `.../object/rows` | scope `admin.s3.manager` | Entra user token |
| cads-admin-frontend | bridge | `GET /api/v1/systemadmin/sqs/queues...`, `POST .../dlq/replay[/{messageId}]` | scope `admin.queue.manager` | Entra user token (data-service token) |
| cads-mis | data-service | `GET /api/v1/bff/mi/reports`, `GET .../{reportKey}/permissions` | scope `reports.read` | Entra user token |
| cads-mis | data-service | `POST .../{reportKey}/jobs`, `GET .../jobs/{jobId}`, `GET .../job/{jobId}` | scope `reports.read` and `ReportAccess` (per-user) | Entra user token |
| cads-bridge | data-service | `GET /api/v1/systemadmin/fileimports/search`, `POST /fileimports`, `PUT /{id}`, `POST /{id}/failed`, `/{id}/reset` | any authenticated caller | STS token if enabled, otherwise Basic API key |
| lis-api-cattle | data-service | `GET /api/v1/bovine/animals`, `GET /api/v1/bovine/animals/{identifier}` | any authenticated caller | Basic API key, plus `x-api-key` if configured |

## Authentication schemes accepted

| Scheme | data-service | bridge | Carries scopes that satisfy scope policies |
|---|---|---|---|
| Basic API key | if enabled | if enabled | No |
| AWS STS | if enabled | if enabled | No |
| Entra ID (Azure AD) | if enabled | if enabled | Yes |
| Cognito (API Gateway route) | if enabled | not supported | Yes |

"Any authenticated caller" means any enabled scheme. Scope policies only pass for Entra ID or Cognito scope claims.

## Data-service endpoints with no caller in the reviewed repos

`/api/v1/bff/mi/ukv/*`, `/api/v1/bff/mi/amsl2/*`, `/api/v1/location`, `/api/v1/nation/{nation}/animal-movements`,
`/api/v1/storage/s3import/*`, `/api/v1/storage/s3/.../search` and `.../object`,
`/api/v1/systemadmin/db-admin-execute-command`, `.../promote/{type}`, `.../generation*`,
`/api/v1/systemadmin/fileimports` batch and group routes, `/graphql/*`.

Other consumers may use them. Several are only registered when a configuration flag is on.

## Bridge endpoints with no caller in the reviewed repos

`/api/v1/import`, `/api/v1/split`, `/api/v1/data-seed/import`, `/api/v1/test-support/*`.

## Evidence

| What | File |
|---|---|
| Admin frontend calls and tokens | `cads-admin-frontend/src/server/common/clients/`, `src/auth/resource-tokens.js`, `src/auth/config/auth-config.js` |
| MIS calls and tokens | `cads-mis/src/server/common/clients/`, `src/auth/config/auth-config.js` |
| Bridge client | `cads-bridge/CadsBridge.Infrastructure/ApiClients/` |
| Cattle API client | `lis-api-cattle/src/Api/Services/CadsService.cs`, `Configurations/StrategyConfiguration.cs` |
| Data-service policies and clients | `cads-data-service/src/Cads.Cds/Setup/ServiceCollectionExtensions.cs`, `appsettings.json` |
| Bridge policies | `cads-bridge/CadsBridge/Setup/ServiceCollectionExtensions.cs` |
