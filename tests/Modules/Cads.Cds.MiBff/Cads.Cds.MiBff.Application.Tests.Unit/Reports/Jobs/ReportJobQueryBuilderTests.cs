using Cads.Cds.BuildingBlocks.Core.Exceptions;
using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Application.Reports.Jobs;
using Cads.Cds.MiBff.Application.Reports.Routing;
using Cads.Cds.MiBff.Application.Reports.Routing.Abstractions;
using Cads.Cds.MiBff.Core.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.MiBff.Application.Tests.Unit.Reports.Jobs;

public class ReportJobQueryBuilderTests
{
    private readonly ReportJobQueryBuilder _sut;

    public ReportJobQueryBuilderTests()
    {
        var services = new ServiceCollection();
        services.AddScoped<GetGbCattleDeathsHandler>();
        services.AddScoped<GetGbCattleRegistrationsHandler>();
        services.AddScoped<GetGbCattleImportsHandler>();

        _sut = new ReportJobQueryBuilder(
            new ReportRegistry([typeof(IReportHandler).Assembly]),
            services.BuildServiceProvider());
    }

    private static MiReportJob NewJob(
        string reportKey = GetGbCattleDeathsQuery.ExpectedKey,
        string requestPayload = "{\"reportKey\":\"gb_cattle_deaths\",\"startDate\":\"2024-02-15\",\"endDate\":\"2025-03-10\"}") => new()
        {
            ReportJobId = Guid.NewGuid(),
            ReportKey = reportKey,
            ExternalSubject = "user@example.test",
            RequestPayload = requestPayload,
            Status = ReportJobStatus.Pending
        };

    [Fact]
    public void Build_WithGbCattleDeathsJob_ReturnsQueryFromStoredPayload()
    {
        var query = _sut.Build(NewJob());

        var deathsQuery = query.Should().BeOfType<GetGbCattleDeathsQuery>().Subject;
        deathsQuery.StartDate.Should().Be(new DateOnly(2024, 2, 15));
        deathsQuery.EndDate.Should().Be(new DateOnly(2025, 3, 10));
        deathsQuery.ReportKey.Should().Be(GetGbCattleDeathsQuery.ExpectedKey);
    }

    [Fact]
    public void Build_WithGbCattleRegistrationsJob_ReturnsQueryFromStoredPayload()
    {
        var query = _sut.Build(NewJob(
            GetGbCattleRegistrationsQuery.ExpectedKey,
            "{\"reportKey\":\"something_else\",\"startDate\":\"2024-12-15\",\"endDate\":\"2025-01-20\"}"));

        var registrationsQuery = query.Should().BeOfType<GetGbCattleRegistrationsQuery>().Subject;
        registrationsQuery.StartDate.Should().Be(new DateOnly(2024, 12, 15));
        registrationsQuery.EndDate.Should().Be(new DateOnly(2025, 1, 20));
        registrationsQuery.ReportKey.Should().Be(GetGbCattleRegistrationsQuery.ExpectedKey);
    }

    [Fact]
    public void Build_WithGbCattleImportsJob_ReturnsQueryFromStoredPayload()
    {
        var query = _sut.Build(NewJob(
            GetGbCattleImportsQuery.ExpectedKey,
            "{\"reportKey\":\"something_else\",\"startDate\":\"2024-03-10\",\"endDate\":\"2024-10-15\"}"));

        var importsQuery = query.Should().BeOfType<GetGbCattleImportsQuery>().Subject;
        importsQuery.StartDate.Should().Be(new DateOnly(2024, 3, 10));
        importsQuery.EndDate.Should().Be(new DateOnly(2024, 10, 15));
        importsQuery.ReportKey.Should().Be(GetGbCattleImportsQuery.ExpectedKey);
    }

    [Fact]
    public void Build_UsesReportKeyFromJob_NotFromStoredPayload()
    {
        var query = _sut.Build(NewJob(requestPayload: "{\"reportKey\":\"something_else\",\"startDate\":\"2020-01-01\",\"endDate\":\"2020-12-31\"}"));

        ((GetGbCattleDeathsQuery)query).ReportKey.Should().Be(GetGbCattleDeathsQuery.ExpectedKey);
    }

    [Fact]
    public void Build_WithInvalidDate_ThrowsNonRetryable()
    {
        var act = () => _sut.Build(NewJob(requestPayload: "{\"startDate\":\"not-a-date\",\"endDate\":\"2023-12-31\"}"));

        act.Should().Throw<NonRetryableException>().WithMessage("*could not be deserialised*");
    }

    [Fact]
    public void Build_WithUnsupportedReportKey_ThrowsNonRetryable()
    {
        var act = () => _sut.Build(NewJob(reportKey: "unsupported_report"));

        act.Should().Throw<NonRetryableException>().WithMessage("*unsupported_report*not supported*");
    }

    [Fact]
    public void Build_WithInvalidPayload_ThrowsNonRetryable()
    {
        var act = () => _sut.Build(NewJob(requestPayload: "not json"));

        act.Should().Throw<NonRetryableException>().WithMessage("*could not be deserialised*");
    }

    [Fact]
    public void Build_WithNullPayload_ThrowsNonRetryable()
    {
        var act = () => _sut.Build(NewJob(requestPayload: "null"));

        act.Should().Throw<NonRetryableException>().WithMessage("*was empty*");
    }
}