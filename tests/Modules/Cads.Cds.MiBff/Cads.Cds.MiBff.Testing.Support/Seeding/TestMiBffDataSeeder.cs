using Cads.Cds.MiBff.Testing.Support.Data;
using Microsoft.EntityFrameworkCore;

namespace Cads.Cds.MiBff.Testing.Support.Seeding;

public static class TestMiBffDataSeeder
{
    /// <summary>
    /// Add in an order that respects FK constraints
    /// </summary>
    /// <param name="context"></param>
    /// <param name="reportPermissionsData"></param>
    public static void Seed(DbContext context, ReportPermissionsData reportPermissionsData)
    {
        // Mi Users, Roles, CadsMiReports and Permissions
        context.AddRange(reportPermissionsData.MiRoles);
        context.AddRange(reportPermissionsData.MiPermissions);
        context.AddRange(reportPermissionsData.MiReports);
        context.AddRange(reportPermissionsData.MiUsers);
        context.AddRange(reportPermissionsData.MiRoleReportPermissions);
        context.AddRange(reportPermissionsData.MiUserRoles);
        context.AddRange(reportPermissionsData.MiRoleReportPermissions);
        context.AddRange(reportPermissionsData.MiEffectiveReportPermissions);
        context.AddRange(reportPermissionsData.MiEffectiveReportAllPermissions);
        context.AddRange(reportPermissionsData.MiEffectiveReportGroupPermissions);
    }

    public static void Seed(DbContext context, GbCattleReportData reportData)
    {
        // GB Cattle CadsMiReports
        context.AddRange(reportData.BirthSummaries);
        context.AddRange(reportData.DeathSummaries);
        context.AddRange(reportData.ImportSummaries);
    }
}