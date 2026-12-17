namespace Cads.Cds.Tests.Unit.Architecture;

/// <summary>
/// Violations that existed when the rules were introduced. Only the lead developer approves additions.
/// Remove an entry once it is fixed: the tests fail on entries that no longer apply.
/// <para>
/// How to use this file: each entry is a key produced by the rule named above it (the key format is on the rule's
/// constant in <see cref="ArchitectureRules"/> or <see cref="ConventionTests"/>). The comment above each rule says what it
/// checks, why the entries exist and how to fix them. An empty list means the rule has no known breaches.
/// </para>
/// </summary>
public static class KnownExceptions
{
    public static readonly IReadOnlyDictionary<string, string[]> ByRule = new Dictionary<string, string[]>
    {
        // project-references: a project references a layer it should not.
        // Why: the shared domain uses API import DTOs from ApiSurface, and StorageBridge Core and Application use shared Infrastructure types.
        // Fix: move the DTOs or types to a project the inner layer may reference, or depend on an interface; then delete the entry.
        [ArchitectureRules.ProjectReferences] =
        [
            "Cads.Cds.BuildingBlocks.Core -> Cads.Cds.ApiSurface",
            "Cads.Cds.StorageBridge.Application -> Cads.Cds.BuildingBlocks.Infrastructure",
            "Cads.Cds.StorageBridge.Core -> Cads.Cds.BuildingBlocks.Infrastructure"
        ],
        // inner-layer-usings: an inner layer file has a using for an outer layer namespace.
        // Why: the import business rules and FileImport use API import types; IStorageService uses shared Infrastructure types.
        // Fix: move the type to the layer that owns it, or define the interface in the inner layer. Deleting the entry follows.
        [ArchitectureRules.InnerLayerUsings] =
        [
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkCompletedRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkFailedRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkSplitRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkTransferredRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/FileImport.cs",
            "Cads.Cds.StorageBridge.Application/S3Import/Services/IStorageService.cs"
        ],
        // thin-endpoints: an endpoint file refers to a data access type.
        // Why: the registration code passes DbContext types as generic arguments. It does not query data itself.
        // Fix: register the endpoints through a handler or a helper in Application or Infrastructure, then delete the entry.
        [ArchitectureRules.ThinEndpoints] =
        [
            "Cads.Cds.SystemAdmin/Endpoints/Generation/GenerationEndpointExtensions.cs"
        ],
        // module-type-names: a module type has a vague name (one or two words ending in Service, Manager, Client, Utils and so on).
        // Why: the names pre-date the rule. Rename each one when the code is next worked on, to say what it does.
        // Example: StorageService could become S3ToPostgresCopyService. Rename the interface and the class together, then delete both entries.
        [ArchitectureRules.ModuleTypeNames] =
        [
            "Cads.Cds.Ingester.Infrastructure:IngesterClient",
            "Cads.Cds.MiBff.Application:AnimalService",
            "Cads.Cds.MiBff.Application:AuditService",
            "Cads.Cds.MiBff.Application:CohortService",
            "Cads.Cds.MiBff.Application:HoldingService",
            "Cads.Cds.MiBff.Application:InspectionService",
            "Cads.Cds.MiBff.Application:MovementService",
            "Cads.Cds.MiBff.Application:ZoneService",
            "Cads.Cds.MiBff.Core:IAnimalService",
            "Cads.Cds.MiBff.Core:IAuditService",
            "Cads.Cds.MiBff.Core:ICohortService",
            "Cads.Cds.MiBff.Core:IHoldingService",
            "Cads.Cds.MiBff.Core:IInspectionService",
            "Cads.Cds.MiBff.Core:IMovementService",
            "Cads.Cds.MiBff.Core:IZoneService",
            "Cads.Cds.StorageBridge.Application:IStorageService",
            "Cads.Cds.StorageBridge.Infrastructure:S3Utils",
            "Cads.Cds.StorageBridge.Infrastructure:StorageManager",
            "Cads.Cds.StorageBridge.Infrastructure:StorageService",
            "Cads.Cds.SystemAdmin.Infrastructure:ScenarioFactory"
        ],
        // shared-name-clashes: a module type has the same name as a shared BuildingBlocks type.
        // Why: StorageBridge has its own near-identical copy of the shared filename parser.
        // Fix: delete the copy and use the shared parser. If behaviour differs, rename the module copy instead. Then delete both entries.
        [ArchitectureRules.SharedNameClashes] =
        [
            "Cads.Cds.StorageBridge.Infrastructure:CtsmFilename",
            "Cads.Cds.StorageBridge.Infrastructure:CtsmFilenameParser"
        ],
        // models-in-services: a model type sits in a Services folder or in the same file as a service.
        // Why: the result type for the Postgres status service was written beside the service.
        // Fix: move the model into its own file in a models folder, then delete the entry.
        [ArchitectureRules.ModelsInServices] =
        [
            "Cads.Cds.BuildingBlocks.Infrastructure/Database/Services/PostgresStatusServiceResult.cs"
        ],
        // shared-entity-configuration: a module maps a shared entity itself. No known breaches.
        [ArchitectureRules.SharedEntityConfiguration] = [],
        // dbcontext-location: a module DbContext is outside its Infrastructure project. No known breaches.
        [ArchitectureRules.DbContextLocation] = [],
        // folder-spelling: a folder is named "Persistance".
        // Fix: rename it to "Persistence" and update the namespaces, then delete both entries.
        [ArchitectureRules.FolderSpelling] =
        [
            "Cads.Cds.StorageBridge.Infrastructure:Persistance",
            "Cads.Cds.SystemAdmin.Infrastructure:Persistance"
        ],
        // Everything below is checked by ConventionTests, which inspects compiled types. Keys are full type names.
        //
        // inner-layer-dependencies: a Core or Application type depends on an outer layer in compiled code.
        // Why: the same types as the inner-layer-usings entries above.
        // Fix: as for inner-layer-usings. Delete the entry once the type no longer depends on the outer layer.
        [ConventionTests.InnerLayerDependencies] =
        [
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkCompletedRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkFailedRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkSplitRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkTransferredRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.FileImport",
            "Cads.Cds.StorageBridge.Application.S3Import.Services.IStorageService"
        ],
        // query-names: a class implementing IQuery has a name that does not end in "Query".
        // Fix: rename it (GetAnimalsOnHolding becomes GetAnimalsOnHoldingQuery) and its handler, then delete the entry.
        [ConventionTests.QueryNames] =
        [
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalDetails.GetAnimalDetailsByIdentifier",
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalsOnHolding.GetAnimalsOnHolding"
        ],
        // direct-request-handlers: a handler implements MediatR IRequestHandler directly.
        // Fix: implement ICommandHandler, ITrackedCommandHandler or IQueryHandler (or a shared query handler base class) instead.
        [ConventionTests.DirectRequestHandlers] =
        [
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalDetails.GetAnimalDetailsByIdentifierHandler",
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalsOnHolding.GetAnimalsOnHoldingHandler",
            "Cads.Cds.Api.Application.Queries.Locations.GetLocationsQueryHandler",
            "Cads.Cds.Ingester.Application.Commands.AnimalMovements.AnimalMovementByNationCommandHandler"
        ],
        // mutable-requests: a command, query or shared request base class has a public setter.
        // Fix: use init or constructor parameters (a record works well) so requests cannot change after they are created.
        [ConventionTests.MutableRequests] =
        [
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalDetails.GetAnimalDetailsByIdentifier",
            "Cads.Cds.Api.Application.Queries.Locations.GetLocationsQuery",
            "Cads.Cds.BuildingBlocks.Application.Queries.Pagination.PagedQuery",
            "Cads.Cds.MiBff.Application.Queries.Amsl2.AnnualInventory.GetAnnualInventoryQuery",
            "Cads.Cds.MiBff.Application.Queries.Amsl2.MovementsInSuspense.GetMovementsInSuspenseQuery",
            "Cads.Cds.MiBff.Application.Queries.Amsl2.SummaryPremiseDetails.GetSummaryPremiseDetailsQuery",
            "Cads.Cds.MiBff.Application.Queries.Reports.GetUserReportPermissionsQuery",
            "Cads.Cds.MiBff.Application.Queries.Reports.GetUserReportsQuery",
            "Cads.Cds.MiBff.Application.Queries.Ukv.Holdings.GetHoldingsQuery",
            "Cads.Cds.MiBff.Application.Reports.Commands.CreateReportJob.CreateReportJobCommand",
            "Cads.Cds.MiBff.Application.Reports.Queries.GetReportJobStatus.GetReportJobStatusQuery",
            "Cads.Cds.StorageBridge.Application.S3Import.Commands.S3CsvImportCommand",
            "Cads.Cds.StorageBridge.Application.S3Import.Commands.S3SqlImportCommand"
        ],
        // mutable-domain-types: a shared domain type has a public setter.
        // Fix: make the setter private and change state through methods that enforce the business rules.
        [ConventionTests.MutableDomainTypes] =
        [
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.FileImport"
        ],
        // business-rule-names: a class implementing IBusinessRule has a name that does not end in "Rule". No known breaches.
        [ConventionTests.BusinessRuleNames] = []
    };
}