using Cads.Cds.Api.Tests.Component.TestFixtures;
using FluentAssertions;
using System.Net;
using System.Text.Json;

namespace Cads.Cds.Api.Tests.Component.Endpoints;

public class DocumentationEndpointTests(ApiTestFixture testFixture) : IClassFixture<ApiTestFixture>
{
    // The CDP API Gateway forwards GET /documentation without credentials, so no auth header is sent here.
    private readonly HttpClient _anonymousClient = testFixture.Factory.CreateClient();

    [Fact]
    public async Task GivenNoCredentials_WhenGetDocumentationRequested_ShouldReturnOpenApiJson()
    {
        var response = await _anonymousClient.GetAsync("documentation", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

        using var document = JsonDocument.Parse(body);
        document.RootElement.TryGetProperty("openapi", out _).Should().BeTrue();
        document.RootElement.GetProperty("paths").EnumerateObject().Should().NotBeEmpty();
    }

    [Fact]
    public async Task GivenNoCredentials_WhenGetDocumentationRequested_ShouldReturnSameDocumentAsVersion1()
    {
        var documentation = await _anonymousClient.GetStringAsync("documentation", TestContext.Current.CancellationToken);
        var version1 = await _anonymousClient.GetStringAsync("openapi/v1.json", TestContext.Current.CancellationToken);

        documentation.Should().Be(version1);
    }
}