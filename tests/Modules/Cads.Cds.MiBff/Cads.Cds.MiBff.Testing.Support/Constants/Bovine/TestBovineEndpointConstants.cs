namespace Cads.Cds.MiBff.Testing.Support.Constants.Bovine;

public static class TestBovineEndpointConstants
{
    // # Bovine reports root url
    public const string MiBffBovineRoot = "/api/v1/bovine/reports";

    // ## Bovine Amsl2
    // ## Bovine Amsl2 root url
    public const string BovineAmsl2Root = MiBffBovineRoot + "/amsl2/";

    // ### Bovine Amsl2 - AnimalSummary
    public const string BovineAmsl2AnimalSummaryEndpoint = BovineAmsl2Root + "animal-summary/{0}";

    // ### Bovine Amsl2 - DetailedMovements 
    public const string BovineAmsl2DetailedMovementByIdEndpoint = BovineAmsl2Root + "detailed-movement/{0}";

    // ### Bovine Amsl2 - MovementsInSuspense
    public const string BovineAmsl2MovementsInSuspenseEndpoint = BovineAmsl2Root + "movements-in-suspense";

    // ### Bovine Amsl2 - SummaryPremiseDetails
    public const string BovineAmsl2SummaryPremiseDetailsEndpoint = BovineAmsl2Root + "summary-premise-details";

    // ### Bovine Amsl2 - AnnualInventory
    public const string BovineAmsl2AnnualInventoryEndpoint = BovineAmsl2Root + "annual-inventory";

    // ### Bovine Amsl2 - DepartyreDetails
    public const string BovineAmsl2DepartureDetailsEndpoint = BovineAmsl2Root + "departure-details/{0}";

    // ### Bovine Amsl2 - DestinationDetails
    public const string BovineAmsl2DestinationDetailsEndpoint = BovineAmsl2Root + "destination-details/{0}/{1}";

    // ### Bovine Amsl2 - AnimalSummary
    public const string BovineAmsl2AnnimalSummaryEndpoint = BovineAmsl2Root + "animal-summary/{0}";

    // ## Bovine UKV
    // ## Bovine UKV root url
    public const string BovineUkvRoot = MiBffBovineRoot + "/";

    // ### Bovine UKV - Animals
    public const string BovineUkvAnimalsEndpoint = BovineUkvRoot + "animals";
    public const string BovineUkvAnimalsByAnimalIdEndpoint = BovineUkvRoot + "animals/{0}";

    // ### Bovine UKV - Audits/Scrapie
    public const string BovineUkvAuditsScrapieEndpoint = BovineUkvRoot + "audits/scrapie";

    // ### Bovine UKV - Cohorts
    public const string BovineUkvCohortsEndpoint = BovineUkvRoot + "cohorts";
    public const string BovineUkvCohortsByAnimalIdEndpoint = BovineUkvRoot + "cohorts/{0}";

    // ### Bovine UKV - DataQuality/Unregistered
    public const string BovineUkvDataQualityUregisteredEndpoint = BovineUkvRoot + "data-quality/unregistered";

    // ### Bovine UKV - Holdings
    public const string BovineUkvHoldingsEndpoint = BovineUkvRoot + "locations";
    public const string BovineUkvHoldingsByCphEndpoint = BovineUkvRoot + "locations/{0}";

    // ### Bovine UKV - Inspections/SheepGoat
    public const string BovineUkvInspectionsSheepGoatEndpoint = BovineUkvRoot + "inspections/sheep-goat";

    // ### Bovine UKV - Journey/Hauliers
    public const string BovineUkvJourneysHauliersEndpoint = BovineUkvRoot + "journeys/hauliers";

    // ### Bovine UKV - Movements
    public const string BovineUkvMovementsEndpoint = BovineUkvRoot + "movements";

    // ### Bovine UKV - Zones
    public const string BovineUkvZonesEndpoint = BovineUkvRoot + "zones";
    public const string BovineUkvZonesByZoneIdEndpoint = BovineUkvRoot + "zones/{0}";
}