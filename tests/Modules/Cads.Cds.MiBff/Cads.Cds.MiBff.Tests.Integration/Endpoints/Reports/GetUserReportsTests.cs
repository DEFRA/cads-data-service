using Cads.Cds.BuildingBlocks.Testing.Support.TestFixtures.Containers;
using Cads.Cds.MiBff.Testing.Support.Constants.Reports;
using Cads.Cds.MiBff.Testing.Support.Factories.Authorization;
using FluentAssertions;
using System.Net;

namespace Cads.Cds.MiBff.Tests.Integration.Endpoints.Reports;

[Collection("MiBffIntegration"), Trait("Dependence", "testcontainers")]
public class GetUserReportsTests(ApiContainerFixture apiContainerFixture)
{
    [Fact]
    public async Task GivenValidUser_WhenGetUserReportGroupsRequested_ShouldReturnReports()
    {
        var endpoint = TestReportEndpointConstants.ReportsUserReportGroupsEndpoint;
        var client = await apiContainerFixture.CreateAzureAdClientAsync(TestReportsReadTokenFactory.ValidUserToken());

        var response = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        responseBody.Should().NotBeNull().And.Contain("groupId");
    }

    [Fact]
    public async Task GivenValidUser_WhenGetUserReportsRequested_ShouldReturnReports()
    {
        var endpoint = TestReportEndpointConstants.MiBffReportsRoot;
        var client = await apiContainerFixture.CreateAzureAdClientAsync(TestReportsReadTokenFactory.ValidUserToken());

        var response = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        responseBody.Should().NotBeNull().And.Contain("reportId");
    }

    [Fact]
    public async Task GivenValidUser_WhenGetUserReportsByGroupRequested_ShouldReturnReports()
    {
        var endpoint = string.Format(TestReportEndpointConstants.ReportsUserReportsByGroupEndpoint, TestReportGroupKeyConstants.GbStatisticalReportsGroupKey);
        var client = await apiContainerFixture.CreateAzureAdClientAsync(TestReportsReadTokenFactory.ValidUserToken());

        var response = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        responseBody.Should().NotBeNull().And.Contain("reportId");
    }

    [Fact]
    public async Task GivenScopeMissing_WhenGetUserReportsRequested_ShouldFailWithUnauthorized()
    {
        var endpoint = TestReportEndpointConstants.MiBffReportsRoot;
        var client = await apiContainerFixture.CreateAzureAdClientAsync(TestReportsReadTokenFactory.MissingScopeToken());

        var response = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GivenInvalidScope_WhenGetUserReportsRequested_ShouldFailWithForbidden()
    {
        var endpoint = TestReportEndpointConstants.MiBffReportsRoot;
        var client = await apiContainerFixture.CreateAzureAdClientAsync(TestReportsReadTokenFactory.InvalidScopeToken());

        var response = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GivenUserHasNoReportAccess_WhenGetUserReportsRequested_ShouldReturnEmpty()
    {
        var endpoint = TestReportEndpointConstants.MiBffReportsRoot;
        var client = await apiContainerFixture.CreateAzureAdClientAsync(TestReportsReadTokenFactory.ForUser("unknown-user"));

        var response = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Should().Be("[]");
    }
}