namespace Cads.Cds.SystemAdmin.Testing.Support.Constants;

public class TestEndpointConstants
{
    // # SystemAdmin root url
    public const string SystemAdminRoot = "/api/v1/cads/systemadmin/";

    // ## FileImports
    // ## FileImports root url
    public const string SystemAdminFileImportsRoot = SystemAdminRoot + "fileimports";

    // ### FileImports - GetByFileName
    public const string FileImportsGetByFileNameEndpoint = SystemAdminFileImportsRoot + "/search";

    // ### FileImports - GetAll
    public const string FileImportsGetAllEndpoint = SystemAdminFileImportsRoot;

    // ### FileImports - GetById
    public const string FileImportsGetByIdEndpoint = SystemAdminFileImportsRoot + "/{0}";

    // ### FileImports - GetByIdWithSiblings    
    public const string FileImportsGetByIdWithSiblingsEndpoint = SystemAdminFileImportsRoot + "/{0}/group";

    // ### FileImports - Create
    public const string FileImportsCreateEndpoint = SystemAdminFileImportsRoot;

    // ### FileImports - Update
    public const string FileImportsUpdateEndpoint = SystemAdminFileImportsRoot + "/{0}";

    // ### FileImports - Batch Update
    public const string FileImportsBatchUpdateEndpoint = SystemAdminFileImportsRoot + "/batch";

    // ### FileImports - MarkTransferred
    public const string FileImportsTransferredEndpoint = SystemAdminFileImportsRoot + "/{0}/transferred";

    // ### FileImports - MarkSplit
    public const string FileImportsSplitEndpoint = SystemAdminFileImportsRoot + "/{0}/split";

    // ### FileImports - MarkCompleted
    public const string FileImportsCompleteEndpoint = SystemAdminFileImportsRoot + "/{0}/completed";

    // ### FileImports - MarkFailed
    public const string FileImportsFailedEndpoint = SystemAdminFileImportsRoot + "/{0}/failed";

    // ### FileImports - Reset
    public const string FileImportsResetEndpoint = SystemAdminFileImportsRoot + "/{0}/reset";

    // ## Generation
    // ## Generation root url
    public const string SystemAdminGenerationRoot = SystemAdminRoot + "generation";

    // ### Generation - Create
    public const string GenerationCreateEndpoint = SystemAdminGenerationRoot;

    // ### Generation - Create with dependencies
    public const string GenerationCreateWithDependenciesEndpoint = SystemAdminGenerationRoot + "/dependencies";

    // ### Generation - Scenarios
    public const string GenerationGetScenariosEndpoint = SystemAdminGenerationRoot + "/scenarios";

    // ### Generation - Dependencies
    public const string GenerationDependenciesEndpoint = SystemAdminGenerationRoot + "/{schemaName}/{tableName}/dependencies";

    // ## DbAdmin
    // ## DbAdmin root url
    public const string SystemAdminDbAdminRoot = SystemAdminRoot + "dbadmin";

    // ### DbAdmin - ExecuteCommand
    public const string DbAdminExecuteCommandEndpoint = SystemAdminDbAdminRoot + "/execute-command";

    // ### DbAdmin - CtsImport
    public const string DbAdminCtsImportEndpoint = SystemAdminDbAdminRoot + "/cts-import";

    // ## SqsAdmin
    // ## SqsAdmin root url
    public const string SystemAdminSqsAdminRoot = SystemAdminRoot + "sqs/queues";

    // ### SqsAdmin - GetQueues
    public const string SqsAdminGetQueuesEndpoint = SystemAdminSqsAdminRoot;

    // ### SqsAdmin - GetMetrics
    public const string SqsAdminGetMetricsEndpoint = SystemAdminSqsAdminRoot + "/{0}/metrics";

    // ### SqsAdmin - GetMessages
    public const string SqsAdminGetMessagesEndpoint = SystemAdminSqsAdminRoot + "/{0}/messages";

    // ### SqsAdmin - GetDlqMessages
    public const string SqsAdminGetDlqMessagesEndpoint = SystemAdminSqsAdminRoot + "/{0}/dlq/messages";

    // ### SqsAdmin - GetDlqMetrics
    public const string SqsAdminGetDlqMetricsEndpoint = SystemAdminSqsAdminRoot + "/{0}/dlq/metrics";

    // ### SqsAdmin - ReplayDlq
    public const string SqsAdminReplayDlqEndpoint = SystemAdminSqsAdminRoot + "/{0}/dlq/replay";

    // ### SqsAdmin - ReplayDlqMessage
    public const string SqsAdminReplayDlqMessageEndpoint = SystemAdminSqsAdminRoot + "/{0}/dlq/replay/{1}";

    // ## Promotion
    // ## Promotion root url
    public const string SystemAdminPromotionRoot = SystemAdminRoot + "promote";

    // ### Promotion - PromoteImport
    public const string PromoteImportEndpoint = SystemAdminPromotionRoot + "/{0}";

    // ## Teardown
    // ## Teardown root url
    public const string SystemAdminTeardownEndpoint = SystemAdminRoot + "teardown";
}