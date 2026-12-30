namespace Cads.Cds.StorageBridge.Testing.Support.Constants;

public class TestEndpointConstants
{
    // # StorageBridge root url
    public const string StorageBridgeRoot = "/api/v1/cads/storage/";

    // ## StorageBridge - S3BulkLoad
    public const string S3CsvImportRoot = StorageBridgeRoot + "s3Import/csv-import";
    public const string S3SqlImportRoot = StorageBridgeRoot + "s3Import/sql-import";

    // ## StorageBridge - StorageManagement
    public const string StorageManagementRoot = StorageBridgeRoot + "s3";
}