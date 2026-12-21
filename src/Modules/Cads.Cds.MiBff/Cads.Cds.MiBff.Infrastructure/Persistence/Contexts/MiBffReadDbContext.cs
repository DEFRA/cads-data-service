using Cads.Cds.BuildingBlocks.Application.Extensions;
using Cads.Cds.BuildingBlocks.Application.Schema;
using Cads.Cds.BuildingBlocks.Infrastructure.Database;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace Cads.Cds.MiBff.Infrastructure.Persistence.Contexts;

[ExcludeFromCodeCoverage]
public class MiBffReadDbContext(DbContextOptions<MiBffReadDbContext> options) : CadsDbContext(options)
{
    // Tables
    public DbSet<MiPermission> Permissions => Set<MiPermission>();

    public DbSet<MiReport> Reports => Set<MiReport>();

    public DbSet<MiReportGroup> ReportGroups => Set<MiReportGroup>();

    public DbSet<MiRole> Roles => Set<MiRole>();

    public DbSet<MiRoleReportPermission> RoleReportPermissions => Set<MiRoleReportPermission>();

    public DbSet<MiUser> Users => Set<MiUser>();

    public DbSet<MiUserRole> UserRoles => Set<MiUserRole>();

    public DbSet<MiUserReportPermission> UserReportPermissions => Set<MiUserReportPermission>();

    public DbSet<MiReportJob> ReportJobs => Set<MiReportJob>();

    public DbSet<MiReportJobOutbox> ReportJobOutboxMessages => Set<MiReportJobOutbox>();

    // Functions
    public virtual IQueryable<MiEffectiveReportGroupPermission> GetMiEffectiveReportGroupPermission(string externalSubject, string? groupKey)
        => FromExpression(() => GetMiEffectiveReportGroupPermission(externalSubject, groupKey));

    public virtual IQueryable<MiEffectiveReportPermission> GetMiEffectiveReportPermission(string externalSubject, string? groupKey, string? reportKey)
        => FromExpression(() => GetMiEffectiveReportPermission(externalSubject, groupKey, reportKey));

    public virtual IQueryable<MiEffectiveReportAllPermission> GetMiEffectiveReportAllPermission(string externalSubject, string reportKey)
        => FromExpression(() => GetMiEffectiveReportAllPermission(externalSubject, reportKey));

    public virtual IQueryable<MiBirthSummary> GetBirthsSummary(DateOnly birthDateFrom, DateOnly birthDateTo)
        => FromExpression(() => GetBirthsSummary(birthDateFrom, birthDateTo));

    public virtual IQueryable<MiDeathSummary> GetDeathsSummary(DateOnly deathDateFrom, DateOnly deathDateTo)
        => FromExpression(() => GetDeathsSummary(deathDateFrom, deathDateTo));

    public virtual IQueryable<MiImportSummary> GetImportsSummary(DateOnly importDateFrom, DateOnly importDateTo)
        => FromExpression(() => GetImportsSummary(importDateFrom, importDateTo));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MiBffReadDbContext).Assembly);

        modelBuilder.HasDbFunction(
            typeof(MiBffReadDbContext).GetMethod(nameof(GetMiEffectiveReportGroupPermission))!)
            .HasName("get_mi_effective_report_group_permission")
            .HasSchema(SchemaName.Cads.GetDescription());

        modelBuilder.HasDbFunction(
            typeof(MiBffReadDbContext).GetMethod(nameof(GetMiEffectiveReportPermission))!)
            .HasName("get_mi_effective_report_permission")
            .HasSchema(SchemaName.Cads.GetDescription());

        modelBuilder.HasDbFunction(
            typeof(MiBffReadDbContext).GetMethod(nameof(GetMiEffectiveReportAllPermission))!)
            .HasName("get_mi_effective_report_all_permission")
            .HasSchema(SchemaName.Cads.GetDescription());

        modelBuilder.HasDbFunction(
            typeof(MiBffReadDbContext).GetMethod(nameof(GetBirthsSummary))!)
            .HasName("get_births_summary")
            .HasSchema(SchemaName.Cads.GetDescription());

        modelBuilder.HasDbFunction(
                typeof(MiBffReadDbContext).GetMethod(nameof(GetDeathsSummary))!)
            .HasName("get_deaths_summary")
            .HasSchema(SchemaName.Cads.GetDescription());

        modelBuilder.HasDbFunction(
                typeof(MiBffReadDbContext).GetMethod(nameof(GetImportsSummary))!)
            .HasName("get_imports_summary")
            .HasSchema(SchemaName.Cads.GetDescription());

        base.OnModelCreating(modelBuilder);
    }
}