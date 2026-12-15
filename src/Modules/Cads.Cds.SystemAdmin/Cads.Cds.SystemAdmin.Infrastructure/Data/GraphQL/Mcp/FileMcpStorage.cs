using HotChocolate.Adapters.Mcp.Storage;
using HotChocolate.Language;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Mcp;

public sealed class FileMcpStorage : IMcpStorage
{
    private readonly string _toolsDirectory;

    public FileMcpStorage(string schemaName, string? baseDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);

        _toolsDirectory = Path.Combine(
            baseDirectory ?? AppContext.BaseDirectory,
            "McpTools",
            schemaName);
    }

    public async ValueTask<IEnumerable<OperationToolDefinition>>
        GetOperationToolDefinitionsAsync(
            CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_toolsDirectory))
        {
            return Array.Empty<OperationToolDefinition>();
        }

        var definitions = new List<OperationToolDefinition>();
        var files = Directory.EnumerateFiles(_toolsDirectory, "*.graphql")
            .OrderBy(path => path, StringComparer.Ordinal);

        foreach (var file in files)
        {
            var operation = await File.ReadAllTextAsync(file, cancellationToken);
            definitions.Add(new OperationToolDefinition(Utf8GraphQLParser.Parse(operation)));
        }

        return definitions;
    }

    public ValueTask<IEnumerable<PromptDefinition>> GetPromptDefinitionsAsync(
        CancellationToken cancellationToken = default)
        => ValueTask.FromResult(Enumerable.Empty<PromptDefinition>());

    public IDisposable Subscribe(IObserver<OperationToolStorageEventArgs> observer)
        => NoChanges.Instance;

    public IDisposable Subscribe(IObserver<PromptStorageEventArgs> observer)
        => NoChanges.Instance;

    private sealed class NoChanges : IDisposable
    {
        public static readonly NoChanges Instance = new();
        public void Dispose() { }
    }
}