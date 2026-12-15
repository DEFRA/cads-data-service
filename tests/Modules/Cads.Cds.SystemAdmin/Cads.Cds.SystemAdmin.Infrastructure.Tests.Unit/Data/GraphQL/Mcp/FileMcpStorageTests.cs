using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Mcp;
using FluentAssertions;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Data.GraphQL.Mcp;

public class FileMcpStorageTests
{
    [Fact]
    public async Task GetOperationToolDefinitionsAsync_LoadsOnlyOperationsForItsSchema()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var cadsDirectory = Path.Combine(baseDirectory, "McpTools", "CadsSchema");
        var ctsDirectory = Path.Combine(baseDirectory, "McpTools", "CtsSchema");
        Directory.CreateDirectory(cadsDirectory);
        Directory.CreateDirectory(ctsDirectory);

        try
        {
            await File.WriteAllTextAsync(Path.Combine(cadsDirectory, "animals.graphql"), "query Animals { __typename }");
            await File.WriteAllTextAsync(Path.Combine(cadsDirectory, "locations.graphql"), "query Locations { __typename }");
            await File.WriteAllTextAsync(Path.Combine(ctsDirectory, "addresses.graphql"), "query Addresses { __typename }");

            var storage = new FileMcpStorage("CadsSchema", baseDirectory);

            var definitions = await storage.GetOperationToolDefinitionsAsync();

            definitions.Should().HaveCount(2);
        }
        finally
        {
            Directory.Delete(baseDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task GetOperationToolDefinitionsAsync_WhenSchemaDirectoryIsMissing_ReturnsNoOperations()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(baseDirectory);

        try
        {
            var storage = new FileMcpStorage("CadsSchema", baseDirectory);

            var definitions = await storage.GetOperationToolDefinitionsAsync();

            definitions.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(baseDirectory, recursive: true);
        }
    }
}
