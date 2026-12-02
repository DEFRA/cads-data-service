using Cads.Cds.Api.Tests.Component.TestFixtures;
using FluentAssertions;
using System.Net;
using System.Text.Json;

namespace Cads.Cds.Api.Tests.Component.Endpoints;

public class DocumentationEndpointTests : IAsyncLifetime
{
    // Real authentication (no fake auth) and no auth header, as the CDP API Gateway forwards these requests.
    private readonly ApiWebApplicationFactory _factory = new();
    private HttpClient _client = null!;

    public ValueTask InitializeAsync()
    {
        _client = _factory.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task GivenNoCredentials_WhenGetDocumentationRequested_ShouldReturnPageLinkingEveryVersion()
    {
        var response = await _client.GetAsync("documentation", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
        body.Should().Contain("href=\"/documentation/v1.json\"")
            .And.Contain("href=\"/documentation/v1.yaml\"")
            .And.Contain("href=\"/documentation/v2.json\"")
            .And.Contain("href=\"/documentation/v2.yaml\"");
    }

    [Theory]
    [InlineData("v1", "1.0")]
    [InlineData("v2", "2.0")]
    public async Task GivenNoCredentials_WhenGetDocumentationJsonRequested_ShouldReturnOpenApiDocumentOfThatVersion(string version, string expectedApiVersion)
    {
        var response = await _client.GetAsync($"documentation/{version}.json", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

        using var document = JsonDocument.Parse(body);
        document.RootElement.TryGetProperty("openapi", out _).Should().BeTrue();
        document.RootElement.GetProperty("info").GetProperty("version").GetString().Should().Be(expectedApiVersion);
        document.RootElement.GetProperty("paths").EnumerateObject().Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task GivenNoCredentials_WhenGetOldOpenApiRouteRequested_ShouldNotServeIt(string version)
    {
        var response = await _client.GetAsync($"openapi/{version}.json", TestContext.Current.CancellationToken);

        response.StatusCode.Should().NotBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task GivenNoCredentials_WhenGetDocumentationYamlRequested_ShouldReturnOpenApiYaml(string version)
    {
        var response = await _client.GetAsync($"documentation/{version}.yaml", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Contain("yaml");
        body.Should().StartWith("openapi:");
        body.Should().Contain("paths:");
    }
}