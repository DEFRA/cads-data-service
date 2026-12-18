using Cads.Cds.BuildingBlocks.Core.Domain.Imports;

namespace Cads.Cds.SystemAdmin.Application.Teardown.Contexts;

public sealed record TeardownContext(string GroupKey, IReadOnlyList<FileImport> FileImports);