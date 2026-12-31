using Cads.Cds.BuildingBlocks.Testing.Support.Utilities.Authorization;
using Cads.Cds.BuildingBlocks.Testing.Support.Utilities.Http;
using Cads.Cds.MiBff.Application.Reports.Requests;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.DTOs.Reports;
using Cads.Cds.MiBff.Testing.Support.Constants.Reports;
using Cads.Cds.MiBff.Testing.Support.Fakes.Repositories;
using Cads.Cds.MiBff.Tests.Component.TestFixtures;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Cads.Cds.MiBff.Tests.Component.Endpoints.Reports;

public class RequestReportTests
{
    private static string Endpoint =>
        $"{TestReportEndpointConstants.MiBffReportsRoot}/{TestReportKeyConstants.GbCattleDeathsReportKey}/jobs";

    [Theory]
    [InlineData(TestReportKeyConstants.GbCattleDeathsReportKey, "{\"startDate\":\"2024-01-01\",\"endDate\":\"2024-12-31\"}")]
    [InlineData(TestReportKeyConstants.GbCattleRegistrationsReportKey, "{\"startDate\":\"2024-04-01\",\"endDate\":\"2024-05-01\"}")]
    [InlineData(TestReportKeyConstants.GbCattleImportsReportKey, "{\"startDate\":\"2024-01-01\",\"endDate\":\"2024-12-31\"}")]
    public async Task GivenValidRequest_WhenRequestReportRequested_ShouldReturnAcceptedWithJobAndOutboxEntry(string reportKey, string request)
    {
        using var payload = new StringContent(request, Encoding.UTF8, "application/json");

        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var response = await client.PostAsync(
            $"{TestReportEndpointConstants.MiBffReportsRoot}/{reportKey}/jobs", payload, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var body = await response.Content.ReadFromJsonAsync<CreateReportJobResultDto>(TestContext.Current.CancellationToken);
        body.Should().NotBeNull();
        body!.JobId.Should().NotBeEmpty();

        var repository = factory.Services.GetRequiredService<FakeMiReportJobRepository>();
        var job = await repository.GetByReportJobIdAsync(body.JobId, TestContext.Current.CancellationToken);
        job.Should().NotBeNull();
        job!.ReportKey.Should().Be(reportKey);
        job.Status.Should().Be(ReportJobStatus.Pending);
        using var storedRequest = JsonDocument.Parse(job.RequestPayload);
        storedRequest.RootElement.GetProperty("reportKey").GetString().Should().Be(reportKey);
        using var originalRequest = JsonDocument.Parse(request);
        foreach (var parameter in originalRequest.RootElement.EnumerateObject())
            storedRequest.RootElement.GetProperty(parameter.Name).GetString().Should().Be(parameter.Value.GetString());

        var outbox = await repository.GetPendingOutboxMessagesAsync(cancellationToken: TestContext.Current.CancellationToken);
        outbox.Should().ContainSingle().Which.ReportJobId.Should().Be(body.JobId);
    }

    [Fact]
    public async Task GivenUnknownReportKey_WhenRequestReportRequested_ShouldReturnForbidden()
    {
        var request = new GetGbCattleDeathsRequest { StartDate = new DateOnly(2024, 1, 1), EndDate = new DateOnly(2024, 12, 31) };
        var payload = HttpContentUtility.CreateApplicationJsonAsStringContent(request);

        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var response = await client.PostAsync(
            $"{TestReportEndpointConstants.MiBffReportsRoot}/unknown_report_key/jobs",
            payload,
            TestContext.Current.CancellationToken);

        // The user has no granted permission for an unknown reportKey, so the
        // dynamic ReportAccess policy denies the request before the action runs.
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GivenNullJson_WhenRequestReportRequested_ShouldReturnBadRequest()
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var response = await client.PostAsync(
            Endpoint,
            new StringContent("null", System.Text.Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenJobCreated_WhenGetReportJobStatusRequested_ShouldReturnPendingStatus()
    {
        var request = new GetGbCattleDeathsRequest { StartDate = new DateOnly(2024, 1, 1), EndDate = new DateOnly(2024, 12, 31) };
        var payload = HttpContentUtility.CreateApplicationJsonAsStringContent(request);

        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var createResponse = await client.PostAsync(Endpoint, payload, TestContext.Current.CancellationToken);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var created = await createResponse.Content.ReadFromJsonAsync<CreateReportJobResultDto>(TestContext.Current.CancellationToken);
        created.Should().NotBeNull();

        var statusEndpoint = $"{TestReportEndpointConstants.MiBffReportsRoot}/{TestReportKeyConstants.GbCattleDeathsReportKey}/jobs/{created!.JobId}";

        var statusResponse = await client.GetAsync(statusEndpoint, TestContext.Current.CancellationToken);
        statusResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var status = await statusResponse.Content.ReadFromJsonAsync<ReportJobStatusDto>(TestContext.Current.CancellationToken);
        status.Should().NotBeNull();
        status!.JobId.Should().Be(created.JobId);
        status.Status.Should().Be("pending");
        status.IsReady.Should().BeFalse();
    }

    [Fact]
    public async Task GivenUnknownJobId_WhenGetReportJobStatusRequested_ShouldReturnNotFound()
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var statusEndpoint = $"{TestReportEndpointConstants.MiBffReportsRoot}/{TestReportKeyConstants.GbCattleDeathsReportKey}/jobs/{Guid.NewGuid()}";

        var response = await client.GetAsync(statusEndpoint, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}