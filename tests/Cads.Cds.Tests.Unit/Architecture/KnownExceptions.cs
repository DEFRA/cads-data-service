namespace Cads.Cds.Tests.Unit.Architecture;

/// <summary>
/// Violations that existed when the rules were introduced. Only the lead developer approves additions.
/// Remove an entry once it is fixed: the tests fail on entries that no longer apply.
/// </summary>
public static class KnownExceptions
{
    public static readonly IReadOnlyDictionary<string, string[]> ByRule = new Dictionary<string, string[]>
    {
        // The shared domain uses API import DTOs, and StorageBridge inner layers reference shared Infrastructure.
        [ArchitectureRules.ProjectReferences] =
        [
            "Cads.Cds.BuildingBlocks.Core -> Cads.Cds.ApiSurface",
            "Cads.Cds.StorageBridge.Application -> Cads.Cds.BuildingBlocks.Infrastructure",
            "Cads.Cds.StorageBridge.Core -> Cads.Cds.BuildingBlocks.Infrastructure"
        ],
        [ArchitectureRules.InnerLayerUsings] =
        [
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkCompletedRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkFailedRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkSplitRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/BusinessRules/MarkTransferredRule.cs",
            "Cads.Cds.BuildingBlocks.Core/Domain/Imports/FileImport.cs",
            "Cads.Cds.StorageBridge.Application/S3Import/Services/IStorageService.cs"
        ],
        // Endpoint registration takes DbContext types as generic arguments.
        [ArchitectureRules.ThinEndpoints] =
        [
            "Cads.Cds.SystemAdmin/Endpoints/Generation/GenerationEndpointExtensions.cs"
        ],
        // Rename these when the code is next worked on.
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
        // StorageBridge has its own copy of the shared filename parser.
        [ArchitectureRules.SharedNameClashes] =
        [
            "Cads.Cds.StorageBridge.Infrastructure:CtsmFilename",
            "Cads.Cds.StorageBridge.Infrastructure:CtsmFilenameParser"
        ],
        [ArchitectureRules.ModelsInServices] =
        [
            "Cads.Cds.BuildingBlocks.Infrastructure/Database/Services/PostgresStatusServiceResult.cs"
        ],
        [ArchitectureRules.SharedEntityConfiguration] = [],
        [ArchitectureRules.DbContextLocation] = [],
        // Should be "Persistence".
        [ArchitectureRules.FolderSpelling] =
        [
            "Cads.Cds.StorageBridge.Infrastructure:Persistance",
            "Cads.Cds.SystemAdmin.Infrastructure:Persistance"
        ],
        // Type-level dependency and convention rules (ConventionTests).
        [ConventionTests.InnerLayerDependencies] =
        [
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkCompletedRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkFailedRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkSplitRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.BusinessRules.MarkTransferredRule",
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.FileImport",
            "Cads.Cds.StorageBridge.Application.S3Import.Services.IStorageService"
        ],
        [ConventionTests.QueryNames] =
        [
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalDetails.GetAnimalDetailsByIdentifier",
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalsOnHolding.GetAnimalsOnHolding"
        ],
        [ConventionTests.DirectRequestHandlers] =
        [
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalDetails.GetAnimalDetailsByIdentifierHandler",
            "Cads.Cds.Api.Application.Queries.Bovine.AnimalsOnHolding.GetAnimalsOnHoldingHandler",
            "Cads.Cds.Api.Application.Queries.Locations.GetLocationsQueryHandler",
            "Cads.Cds.Ingester.Application.Commands.AnimalMovements.AnimalMovementByNationCommandHandler"
        ],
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
        [ConventionTests.MutableDomainTypes] =
        [
            "Cads.Cds.BuildingBlocks.Core.Domain.Imports.FileImport"
        ],
        [ConventionTests.BusinessRuleNames] = []
    };
}