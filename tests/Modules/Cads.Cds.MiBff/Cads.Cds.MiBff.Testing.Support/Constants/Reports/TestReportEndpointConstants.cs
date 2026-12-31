namespace Cads.Cds.MiBff.Testing.Support.Constants.Reports;

public static class TestReportEndpointConstants
{
    // # Reports root url
    public const string MiBffReportsRoot = "/api/v1/reports";

    // ## Reports - User report groups
    public const string ReportsUserReportGroupsEndpoint = MiBffReportsRoot + "/groups";

    // ## Reports - User report by group
    public const string ReportsUserReportsByGroupEndpoint = MiBffReportsRoot + "/{0}";

    // ## Reports - User report permissions
    public const string ReportsUserReportPermissionsEndpoint = MiBffReportsRoot + "/{0}/permissions";
}