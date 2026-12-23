using Cads.Cds.BuildingBlocks.Testing.Support.Utilities.Authorization;
using Cads.Cds.SystemAdmin.Testing.Support.ApiClients;
using Cads.Cds.SystemAdmin.Tests.Component.TestFixtures;
using FluentAssertions;
using Moq;
using System.Net;

namespace Cads.Cds.SystemAdmin.Tests.Component.Teardown.Endpoints;

public class TeardownEndpointTests(SystemAdminTestFixture testFixture) : IClassFixture<SystemAdminTestFixture>
{
    private const string KnownGroupKey = "gk";
    private const string UnknownGroupKey = "CTSM_CADS_ETE_BULK_99999_CT_LOCATIONS";

    private readonly SystemAdminTestFixture _testFixture = testFixture;
    private HttpClient _httpClient => _testFixture.HttpClient;

    [Fact]
    public async Task GivenKnownGroupKey_WhenTeardownRequested_ShouldQueueJobAndReturnAccepted()
    {
        SetupQueue(accepts: true);

        var response = await TeardownTestClient.TeardownAsync(
            _httpClient, KnownGroupKey, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        _testFixture.Factory.TeardownJobQueueMock.Verify(x => x.TryEnqueue(KnownGroupKey), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GivenNoGroupKey_WhenTeardownRequested_ShouldReturnBadRequestAndQueueNothing(string groupKey)
    {
        SetupQueue(accepts: true);

        var response = await TeardownTestClient.TeardownAsync(
            _httpClient, groupKey, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _testFixture.Factory.TeardownJobQueueMock.Verify(x => x.TryEnqueue(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GivenUnknownGroupKey_WhenTeardownRequested_ShouldReturnNotFoundAndQueueNothing()
    {
        SetupQueue(accepts: true);

        var response = await TeardownTestClient.TeardownAsync(
            _httpClient, UnknownGroupKey, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        _testFixture.Factory.TeardownJobQueueMock.Verify(x => x.TryEnqueue(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GivenFullQueue_WhenTeardownRequested_ShouldReturnConflict()
    {
        SetupQueue(accepts: false);

        var response = await TeardownTestClient.TeardownAsync(
            _httpClient, KnownGroupKey, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GivenGenerationEndpointsDisabled_WhenTeardownRequested_ShouldReturnNotFound()
    {
        await using var factory = new SystemAdminWebApplicationFactory(
            configOverrides: new Dictionary<string, string?>
            {
                ["Modules:SystemAdmin:EnableGenerationEndpoints"] = "false"
            },
            useFakeAuth: true);
        factory.TeardownJobQueueMock.Setup(x => x.TryEnqueue(It.IsAny<string>())).Returns(true);

        var client = factory.CreateClient();
        client.AddJwt();

        var response = await TeardownTestClient.TeardownAsync(
            client, KnownGroupKey, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        factory.TeardownJobQueueMock.Verify(x => x.TryEnqueue(It.IsAny<string>()), Times.Never);
    }

    private void SetupQueue(bool accepts)
    {
        _testFixture.Factory.TeardownJobQueueMock.Reset();
        _testFixture.Factory.TeardownJobQueueMock
            .Setup(x => x.TryEnqueue(It.IsAny<string>()))
            .Returns(accepts);
    }
}