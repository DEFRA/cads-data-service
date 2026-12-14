# CADS Data Service architecture rules

Items marked **[test]** are enforced by `tests/Cads.Cds.Tests.Unit/Architecture`.
Items marked **[review]** need judgement.

## 1. Dependencies point inwards

| Project | May reference |
|---|---|
| `ApiSurface` | nothing |
| `BuildingBlocks.Core` | nothing |
| `BuildingBlocks.Application` | shared Core, `ApiSurface` |
| `BuildingBlocks.Infrastructure` | shared Core and Application, `ApiSurface` |
| `<Module>.Core` | shared Core |
| `<Module>.Application` | own Core, shared Core and Application, `ApiSurface` |
| `<Module>.Infrastructure` | own Core and Application, BuildingBlocks, `ApiSurface` |
| `<Module>` (web) | own layers, BuildingBlocks, `ApiSurface` |
| `Cads.Cds` (host) | anything |

- **[test]** Project references follow the table. Modules never reference each other.
- **[test]** Core and Application do not import outer namespaces through transitive references.

## 2. Where things live

| Thing | Location |
|---|---|
| Interface for something outside the process (database, S3, SQS, HTTP) | Application, or Core if the domain needs it |
| Implementation of that interface | Infrastructure |
| Business logic with no I/O | Core (domain rules) or Application (use cases) |
| Interface used only inside Infrastructure | Infrastructure |
| Domain entities | Core |
| Command and query results, application models | Application |
| HTTP request and response types | web project, or `ApiSurface` when shared with callers |

- **[review]** Follow the table above. Where a feature already has an `Abstractions` folder, put its interfaces there.
- **[test]** Models (`*Dto`, `*Model`, `*Request`, `*Response`, `*Result`, `*Options`, `*Settings`) do not sit in a `Services` folder or share a file with a service.
- **[test]** Controllers and endpoints do not use `DbContext`, `IRepository`, AWS clients or Npgsql directly.
- **[review]** Controllers and endpoints only validate input, send a command or query, and map the result.

## 3. Naming

- **[test]** In a module, a single word plus `Service`, `Manager`, `Helper`, `Factory`, `Processor`, `Client` or `Utils`
  is not enough. `StorageService` fails; `S3ToPostgresCopyService` passes.
- **[review]** The name says what the class works on and what it does, and still matches after the change.
- **[review]** In BuildingBlocks a general name is acceptable only for module-neutral code, and it still names the capability.
- **[test]** A module type does not reuse the name of a BuildingBlocks type (extension classes excepted).
- **[test]** The folder is spelled `Persistence`.

## 4. Entities and persistence

See `docs/solution-structure/shared-and-module-db.md`.

- **[review]** Only entities used by more than one module go in `BuildingBlocks.Core`.
- **[test]** A module does not write its own EF configuration for a `BuildingBlocks.Core` domain entity.
- **[review]** Shared configurations live in `BuildingBlocks.Infrastructure/Persistence/Configurations`.
- **[review]** A module does not read or write another module's own tables.
- **[test]** Module `DbContext` classes live in the module's Infrastructure project.

## 5. Commands, queries and the domain

- **[test]** Commands end in `Command`, queries in `Query`, business rules in `Rule`.
- **[test]** Handlers use `ICommandHandler`, `ITrackedCommandHandler`, `IQueryHandler` or a shared query handler base,
  not MediatR's `IRequestHandler` directly.
- **[test]** Commands and queries have no public setters; use `init` or constructor parameters.
- **[test]** Shared domain types have no public setters.
- **[review]** Command handler names end in `CommandHandler`, query handler names in `QueryHandler`.