using Cads.Cds.BuildingBlocks.Core.Domain.Imports;
using Cads.Cds.BuildingBlocks.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Cads.Cds.BuildingBlocks.Infrastructure.Tests.Unit.Persistence.Configurations.Imports;

public class FileImportConfigurationTests
{
    [Fact]
    public void Id_UsesIdentityAlwaysColumn()
    {
        var options = new DbContextOptionsBuilder<TestCadsDbContext>()
            .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
            .Options;
        using var dbContext = new TestCadsDbContext(options);
        var entityType = dbContext.Model.FindEntityType(typeof(FileImport))!;
        var property = entityType.FindProperty(nameof(FileImport.Id))!;
        var table = StoreObjectIdentifier.Table("cts_file_imports", "cads");

        Assert.Equal(NpgsqlValueGenerationStrategy.IdentityAlwaysColumn, property.GetValueGenerationStrategy(table));
    }

    private sealed class TestCadsDbContext(DbContextOptions<TestCadsDbContext> options) : CadsDbContext(options);
}
