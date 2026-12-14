# CADS integrations by environment

Built from cdp-app-config and code defaults. Secrets held outside that folder are not read. Bold or shaded cells differ from the code default, or are a failed token check.

## Configuration differences

| Service | Setting | Code default | dev | test | perf-test | ext-test | prod |
|---|---|---|---|---|---|---|---|
| cads-data-service | Basic API key accepted | off | **on** | **on** | **on** | **on** | **on** |
| cads-data-service | AWS STS accepted | off | **on** | **on** | **on** | **on** | **on** |
| cads-data-service | Cognito accepted | off | **on** | **on** | **on** | **on** | **on** |
| cads-data-service | Entra ID accepted | off | **on** | **on** | **on** | **on** | **on** |
| cads-data-service | Admin endpoints (db, queues) | off | **on** | **on** | **on** | **on** | **on** |
| cads-data-service | Promotion endpoints | off | **on** | off | off | **on** | off |
| cads-data-service | Generation endpoints | off | **on** | **on** | **on** | **on** | off |
| cads-data-service | GraphQL endpoints | off | **on** | **on** | **on** | **on** | off |
| cads-data-service | MI report jobs | on | on | **off** | **off** | **off** | **off** |
| cads-bridge | Basic API key accepted | off | **on** | **on** | **on** | **on** | **on** |
| cads-bridge | AWS STS accepted | off | **on** | **on** | **on** | **on** | **on** |
| cads-bridge | Entra ID accepted | off | **on** | **on** | **on** | **on** | **on** |
| cads-bridge | Admin endpoints | off | **on** | **on** | **on** | **on** | **on** |
| cads-bridge | Data seeding import endpoints | off | **on** | **on** | **on** | **on** | off |
| cads-bridge | Test support endpoints | off | **on** | **on** | **on** | **on** | off |
| cads-admin-frontend | Auth debug endpoints | off | **on** | **on** | **on** | **on** | off |
| cads-mis | Auth debug endpoints | off | **on** | **on** | **on** | **on** | off |
| tokens | Admin UI token matches data service | - | yes | yes | yes | yes | yes |
| tokens | Admin UI token matches bridge | - | **NO** | **NO** | **NO** | **NO** | **NO** |
| tokens | MIS token matches data service | - | yes | yes | yes | yes | **NO** |
| lis-api-cattle | CADS API target | fake | fake | fake | fake | **fake (dev)** | **data service** |

## dev

```mermaid
flowchart LR
    admin["cads-admin-frontend"]
    mis["cads-mis"]
    lis["lis-api-cattle"]
    bridge["cads-bridge"]
    cds["cads-data-service"]
    fake["lis-fake-service"]
    gateway["API Gateway<br/>(callers not visible)"]
    admin -->|"Entra ID<br/>admin scopes"| cds
    admin -->|"admin.queue.manager<br/>audience mismatch"| bridge
    mis -->|"Entra ID<br/>reports.read"| cds
    bridge -->|"AWS STS"| cds
    lis -.->|"fake service"| fake
    gateway -.->|"Cognito"| cds
    linkStyle 1 stroke:#c62828,stroke-width:3px
```

## test

```mermaid
flowchart LR
    admin["cads-admin-frontend"]
    mis["cads-mis"]
    lis["lis-api-cattle"]
    bridge["cads-bridge"]
    cds["cads-data-service"]
    fake["lis-fake-service"]
    gateway["API Gateway<br/>(callers not visible)"]
    admin -->|"Entra ID<br/>admin scopes"| cds
    admin -->|"admin.queue.manager<br/>audience mismatch"| bridge
    mis -->|"Entra ID<br/>reports.read<br/>report jobs off"| cds
    bridge -->|"AWS STS"| cds
    lis -.->|"fake service"| fake
    gateway -.->|"Cognito"| cds
    linkStyle 1 stroke:#c62828,stroke-width:3px
```

## perf-test

```mermaid
flowchart LR
    admin["cads-admin-frontend"]
    mis["cads-mis"]
    lis["lis-api-cattle"]
    bridge["cads-bridge"]
    cds["cads-data-service"]
    fake["lis-fake-service"]
    gateway["API Gateway<br/>(callers not visible)"]
    admin -->|"Entra ID<br/>admin scopes"| cds
    admin -->|"admin.queue.manager<br/>audience mismatch"| bridge
    mis -->|"Entra ID<br/>reports.read<br/>report jobs off"| cds
    bridge -->|"AWS STS"| cds
    lis -.->|"fake service"| fake
    gateway -.->|"Cognito"| cds
    linkStyle 1 stroke:#c62828,stroke-width:3px
```

## ext-test

```mermaid
flowchart LR
    admin["cads-admin-frontend"]
    mis["cads-mis"]
    lis["lis-api-cattle"]
    bridge["cads-bridge"]
    cds["cads-data-service"]
    fake["lis-fake-service"]
    gateway["API Gateway<br/>(callers not visible)"]
    admin -->|"Entra ID<br/>admin scopes"| cds
    admin -->|"admin.queue.manager<br/>audience mismatch"| bridge
    mis -->|"Entra ID<br/>reports.read<br/>report jobs off"| cds
    bridge -->|"AWS STS"| cds
    lis -.->|"fake service"| fake
    gateway -.->|"Cognito"| cds
    linkStyle 1 stroke:#c62828,stroke-width:3px
```

## prod

```mermaid
flowchart LR
    admin["cads-admin-frontend"]
    mis["cads-mis"]
    lis["lis-api-cattle"]
    bridge["cads-bridge"]
    cds["cads-data-service"]
    gateway["API Gateway<br/>(callers not visible)"]
    admin -->|"Entra ID<br/>admin scopes"| cds
    admin -->|"admin.queue.manager<br/>audience mismatch"| bridge
    mis -->|"sign-in not configured"| cds
    bridge -->|"AWS STS"| cds
    lis -->|"Basic API key"| cds
    gateway -.->|"Cognito"| cds
    linkStyle 1 stroke:#c62828,stroke-width:3px
    linkStyle 2 stroke:#c62828,stroke-width:3px
```
