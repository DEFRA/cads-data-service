using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cads.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cts.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsAudit.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Generation;
using Cads.Cds.SystemAdmin.Infrastructure.Persistance.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Generation;

public class LocalDevelopmentSeedDataGeneratorTests
{
    private static DbContextOptions<TDbContext> CreateOptions<TDbContext>()
        where TDbContext : DbContext
        => new DbContextOptionsBuilder<TDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

    private static void AssertForeignKeysReferenceGeneratedRows(DbContext dbContext, string filePath)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(filePath));
        var rowsByTable = json.RootElement.GetProperty("tables").EnumerateArray()
            .ToDictionary(
                table => (table.GetProperty("schema").GetString(), table.GetProperty("table").GetString()!),
                table => table.GetProperty("rows").EnumerateArray().ToArray());

        foreach (var entityType in dbContext.Model.GetEntityTypes().Where(entity => entity.BaseType is null && !entity.IsOwned()))
        {
            var tableName = entityType.GetTableName();
            if (tableName is null || entityType.GetViewName() is not null)
                continue;

            var dependentTable = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());
            if (!rowsByTable.TryGetValue((entityType.GetSchema(), tableName), out var dependentRows))
                continue;

            foreach (var foreignKey in entityType.GetForeignKeys())
            {
                var principalTableName = foreignKey.PrincipalEntityType.GetTableName();
                if (principalTableName is null)
                    continue;

                var principalTable = StoreObjectIdentifier.Table(principalTableName, foreignKey.PrincipalEntityType.GetSchema());
                var dependentColumns = foreignKey.Properties.Select(property => property.GetColumnName(dependentTable)!).ToArray();
                var principalColumns = foreignKey.PrincipalKey.Properties.Select(property => property.GetColumnName(principalTable)!).ToArray();

                if (!rowsByTable.TryGetValue((foreignKey.PrincipalEntityType.GetSchema(), principalTableName), out var principalRows))
                {
                    foreach (var dependentRow in dependentRows)
                    {
                        foreach (var (property, column) in foreignKey.Properties.Zip(dependentColumns))
                        {
                            Assert.True(property.IsNullable && dependentRow.GetProperty(column).ValueKind == JsonValueKind.Null,
                                $"{dbContext.GetType().Name}: unresolved optional foreign key '{tableName}.{column}' must be null.");
                        }
                    }
                    continue;
                }

                var principalKeys = principalRows
                    .Select(row => string.Join("|", principalColumns.Select(column => row.GetProperty(column).GetRawText())))
                    .ToHashSet(StringComparer.Ordinal);

                foreach (var dependentRow in dependentRows)
                {
                    var dependentKey = dependentColumns.Select(column => dependentRow.GetProperty(column)).ToArray();
                    if (dependentKey.Any(value => value.ValueKind == JsonValueKind.Null))
                        continue;

                    var dependentKeyValue = string.Join("|", dependentKey.Select(value => value.GetRawText()));
                    Assert.True(
                        principalKeys.Contains(dependentKeyValue),
                        $"{dbContext.GetType().Name}: foreign key '{tableName}({string.Join(", ", dependentColumns)})' " +
                        $"references '{principalTableName}({string.Join(", ", principalColumns)})', but value '{dependentKeyValue}' " +
                        $"was not found among generated principal keys: {string.Join(", ", principalKeys)}.");
                }
            }
        }
    }

    [Fact]
    public async Task GenerateAsync_WritesSeedFileWithGeneratedRowsForMappedTables()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var options = new DbContextOptionsBuilder<SeedTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var dbContext = new SeedTestDbContext(options);

        try
        {
            var files = await LocalDevelopmentSeedDataGenerator.GenerateAsync(
                outputDirectory,
                [dbContext],
                rowsPerTable: 2,
                seed: 123);

            var filePath = Assert.Single(files);
            Assert.Equal("SeedTestDbContext.seed.json", Path.GetFileName(filePath));

            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(filePath));
            var root = json.RootElement;
            Assert.Equal("SeedTestDbContext", root.GetProperty("context").GetString());

            var table = Assert.Single(root.GetProperty("tables").EnumerateArray());
            Assert.Equal("seed_entity", table.GetProperty("table").GetString());
            var rows = table.GetProperty("rows");
            Assert.Equal(2, rows.GetArrayLength());
            Assert.True(rows[0].GetProperty("id").GetInt32() > 0);
            Assert.False(string.IsNullOrWhiteSpace(rows[0].GetProperty("name").GetString()));
            Assert.True(DateOnly.TryParse(rows[0].GetProperty("created_date").GetString(), out _));
        }
        finally
        {
            if (Directory.Exists(outputDirectory))
                Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_UsesGeneratedPrincipalKeysForForeignKeys()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var options = new DbContextOptionsBuilder<SeedRelationshipTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var dbContext = new SeedRelationshipTestDbContext(options);

        try
        {
            var filePath = Assert.Single(await LocalDevelopmentSeedDataGenerator.GenerateAsync(
                outputDirectory,
                [dbContext],
                rowsPerTable: 2,
                seed: 321));
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(filePath));
            var tables = json.RootElement.GetProperty("tables").EnumerateArray().ToArray();
            var parentRows = tables.Single(table => table.GetProperty("table").GetString() == "seed_parent")
                .GetProperty("rows").EnumerateArray().ToArray();
            var parentIds = parentRows.Select(row => row.GetProperty("id").GetInt32()).ToHashSet();
            var childRows = tables.Single(table => table.GetProperty("table").GetString() == "seed_child")
                .GetProperty("rows").EnumerateArray().ToArray();

            Assert.Equal(2, parentIds.Count);
            Assert.All(childRows, row => Assert.Contains(row.GetProperty("parent_id").GetInt32(), parentIds));
        }
        finally
        {
            if (Directory.Exists(outputDirectory))
                Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_LinksCrossContextCtsFileImportIds()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var dbContexts = new DbContext[]
        {
            new CtsTransactionsGQDbContext(CreateOptions<CtsTransactionsGQDbContext>()),
            new CadsGQDbContext(CreateOptions<CadsGQDbContext>())
        };

        try
        {
            var files = await LocalDevelopmentSeedDataGenerator.GenerateAsync(
                outputDirectory,
                dbContexts,
                rowsPerTable: 1,
                seed: 123);

            var cadsFile = files.Single(path =>
                Path.GetFileName(path) == "CadsGQDbContext.seed.json");
            using var cadsJson = JsonDocument.Parse(File.ReadAllText(cadsFile));
            var fileImportId = cadsJson.RootElement.GetProperty("tables").EnumerateArray()
                .Single(table => table.GetProperty("table").GetString() == "cts_file_imports")
                .GetProperty("rows").EnumerateArray()
                .Single()
                .GetProperty("cts_file_import_id")
                .GetInt64();

            var transactionsFile = files.Single(path =>
                Path.GetFileName(path) == "CtsTransactionsGQDbContext.seed.json");
            using var transactionsJson = JsonDocument.Parse(File.ReadAllText(transactionsFile));
            var addressTable = transactionsJson.RootElement.GetProperty("tables").EnumerateArray()
                .Single(table => table.GetProperty("table").GetString() == "ct_addresses");

            foreach (var address in addressTable.GetProperty("rows").EnumerateArray())
            {
                Assert.Equal(fileImportId, address.GetProperty("cts_file_import_id").GetInt64());
            }
        }
        finally
        {
            foreach (var dbContext in dbContexts)
                dbContext.Dispose();

            if (Directory.Exists(outputDirectory))
                Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_IncludesOnlyConfiguredDbContextTypes()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var dbContexts = new DbContext[]
        {
            new SeedTestDbContext(CreateOptions<SeedTestDbContext>()),
            new SeedRelationshipTestDbContext(CreateOptions<SeedRelationshipTestDbContext>())
        };

        try
        {
            var files = await LocalDevelopmentSeedDataGenerator.GenerateAsync(
                outputDirectory,
                dbContexts,
                seed: 123,
                includedDbContextTypes: [typeof(SeedRelationshipTestDbContext)]);

            var filePath = Assert.Single(files);
            Assert.Equal("SeedRelationshipTestDbContext.seed.json", Path.GetFileName(filePath));
            Assert.False(File.Exists(Path.Combine(outputDirectory, "SeedTestDbContext.seed.json")));
        }
        finally
        {
            foreach (var dbContext in dbContexts)
                dbContext.Dispose();

            if (Directory.Exists(outputDirectory))
                Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_WritesSeedFileForEverySystemAdminDbContext()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var dbContexts = new DbContext[]
        {
            new SystemAdminReadDbContext(CreateOptions<SystemAdminReadDbContext>()),
            new SystemAdminWriteDbContext(CreateOptions<SystemAdminWriteDbContext>()),
            new CadsGQDbContext(CreateOptions<CadsGQDbContext>()),
            new CtsGQDbContext(CreateOptions<CtsGQDbContext>()),
            new CtsAuditGQDbContext(CreateOptions<CtsAuditGQDbContext>()),
            new CtsTransactionsGQDbContext(CreateOptions<CtsTransactionsGQDbContext>())
        };

        try
        {
            var files = await LocalDevelopmentSeedDataGenerator.GenerateAsync(outputDirectory, dbContexts, seed: 123);

            Assert.Equal(6, files.Count);
            foreach (var dbContext in dbContexts)
            {
                var filePath = files.Single(path => Path.GetFileName(path) == $"{dbContext.GetType().Name}.seed.json");
                AssertForeignKeysReferenceGeneratedRows(dbContext, filePath);

                if (dbContext is CtsAuditGQDbContext)
                {
                    using var json = JsonDocument.Parse(File.ReadAllText(filePath));
                    var tables = json.RootElement.GetProperty("tables").EnumerateArray().ToArray();
                    foreach (var table in tables)
                    {
                        foreach (var row in table.GetProperty("rows").EnumerateArray())
                        {
                            if (row.TryGetProperty("audit_action", out var auditAction))
                                Assert.Contains(auditAction.GetString(), new[] { "UPDATE", "DELETE" });
                        }
                    }

                    var transactionFile = files.Single(path =>
                        Path.GetFileName(path) == "CtsTransactionsGQDbContext.seed.json");
                    using var transactionJson = JsonDocument.Parse(File.ReadAllText(transactionFile));
                    var transactionTables = transactionJson.RootElement.GetProperty("tables").EnumerateArray().ToArray();

                    foreach (var auditTable in tables)
                    {
                        var tableName = auditTable.GetProperty("table").GetString();
                        var transactionTable = transactionTables.SingleOrDefault(table =>
                            table.GetProperty("table").GetString() == tableName);
                        if (transactionTable.ValueKind == JsonValueKind.Undefined)
                            continue;

                        var transactionIds = transactionTable.GetProperty("rows").EnumerateArray()
                            .Select(row => row.GetProperty("trans_id").GetInt64())
                            .ToHashSet();
                        foreach (var auditRow in auditTable.GetProperty("rows").EnumerateArray())
                        {
                            if (auditRow.TryGetProperty("audit_trans_id", out var auditTransId)
                                && auditTransId.ValueKind != JsonValueKind.Null)
                            {
                                Assert.Contains(auditTransId.GetInt64(), transactionIds);
                            }
                        }
                    }
                }

                if (dbContext is CadsGQDbContext)
                {
                    using var json = JsonDocument.Parse(File.ReadAllText(filePath));
                    var tables = json.RootElement.GetProperty("tables").EnumerateArray().ToArray();
                    var importStatuses = tables
                        .Single(table => table.GetProperty("table").GetString() == "cts_file_import_statuses")
                        .GetProperty("rows")
                        .EnumerateArray()
                        .Select(row => row.GetProperty("import_status_id").GetInt16())
                        .ToArray();
                    Assert.Equal(new short[] { 1, 2, 3, 4, 5 }, importStatuses);

                    var processingStatuses = tables
                        .Single(table => table.GetProperty("table").GetString() == "cts_file_processing_statuses")
                        .GetProperty("rows")
                        .EnumerateArray()
                        .Select(row => row.GetProperty("processing_status_id").GetInt16())
                        .ToArray();
                    Assert.Equal(new short[] { 1, 2, 3, 4 }, processingStatuses);

                    foreach (var table in tables)
                    {
                        var tableName = table.GetProperty("table").GetString();
                        if (tableName is "cla_pseudo_anonymisation_progress" or "cts_pseudo_anonymisation_progress")
                        {
                            foreach (var row in table.GetProperty("rows").EnumerateArray())
                            {
                                Assert.Contains(row.GetProperty("status").GetString(), new[] { "PENDING", "RUNNING", "COMPLETED", "ERROR" });
                            }
                        }
                        else if (tableName == "cts_parallel_import_runs")
                        {
                            foreach (var row in table.GetProperty("rows").EnumerateArray())
                            {
                                Assert.Contains(row.GetProperty("status").GetString(), new[] { "planning", "ready", "processing bulk", "bulk complete", "processing errors", "complete", "complete with errors", "failed" });
                            }
                        }
                        else if (tableName == "cts_file_imports_log")
                        {
                            foreach (var row in table.GetProperty("rows").EnumerateArray())
                            {
                                Assert.Contains(row.GetProperty("log_level").GetString(), new[] { "info", "warning", "error" });
                            }
                        }
                        else if (tableName == "mi_report_job")
                        {
                            foreach (var row in table.GetProperty("rows").EnumerateArray())
                            {
                                Assert.Contains(row.GetProperty("status").GetString(), new[] { "pending", "processing", "complete", "failed", "expiring", "expired" });
                            }
                        }
                        else if (tableName == "mi_report_job_outbox")
                        {
                            foreach (var row in table.GetProperty("rows").EnumerateArray())
                            {
                                Assert.Contains(row.GetProperty("status").GetString(), new[] { "pending", "dispatching", "dispatched", "failed" });
                            }
                        }
                        else if (tableName == "cts_parallel_import_work_queue")
                        {
                            foreach (var row in table.GetProperty("rows").EnumerateArray())
                            {
                                Assert.True(
                                    row.GetProperty("maximum_trans_id").GetInt64() >= row.GetProperty("minimum_trans_id").GetInt64(),
                                    "Generated work queue row must satisfy maximum_trans_id >= minimum_trans_id.");
                            }
                        }

                        if (tableName == "animal_collective_party")
                        {
                            foreach (var row in table.GetProperty("rows").EnumerateArray())
                            {
                                var startDate = DateOnly.Parse(row.GetProperty("start_date").GetString()!);
                                var endDate = DateOnly.Parse(row.GetProperty("end_date").GetString()!);
                                Assert.True(endDate >= startDate,
                                    "Generated animal_collective_party row must satisfy end_date >= start_date.");
                            }
                        }
                    }
                }
            }

            var cadsFile = files.Single(path =>
                Path.GetFileName(path) == "CadsGQDbContext.seed.json");
            using var cadsJson = JsonDocument.Parse(File.ReadAllText(cadsFile));
            var fileImportId = cadsJson.RootElement.GetProperty("tables").EnumerateArray()
                .Single(table => table.GetProperty("table").GetString() == "cts_file_imports")
                .GetProperty("rows").EnumerateArray()
                .Single()
                .GetProperty("cts_file_import_id")
                .GetInt64();

            foreach (var file in files.Where(path =>
                         Path.GetFileName(path) != "CadsGQDbContext.seed.json"))
            {
                using var json = JsonDocument.Parse(File.ReadAllText(file));
                foreach (var table in json.RootElement.GetProperty("tables").EnumerateArray())
                {
                    foreach (var row in table.GetProperty("rows").EnumerateArray())
                    {
                        if (row.TryGetProperty("cts_file_import_id", out var dependentFileImportId)
                            && dependentFileImportId.ValueKind != JsonValueKind.Null)
                        {
                            Assert.Equal(fileImportId, dependentFileImportId.GetInt64());
                        }
                    }
                }
            }

            var writeFile = files.Single(path =>
                Path.GetFileName(path) == "SystemAdminWriteDbContext.seed.json");
            using var writeJson = JsonDocument.Parse(File.ReadAllText(writeFile));
            var writeTableNames = writeJson.RootElement.GetProperty("tables").EnumerateArray()
                .Select(table => table.GetProperty("table").GetString())
                .ToArray();
            Assert.DoesNotContain("cts_file_imports", writeTableNames);

            Assert.Equal(
                new[]
                {
                    "CadsGQDbContext.seed.json",
                    "CtsAuditGQDbContext.seed.json",
                    "CtsGQDbContext.seed.json",
                    "CtsTransactionsGQDbContext.seed.json",
                    "SystemAdminReadDbContext.seed.json",
                    "SystemAdminWriteDbContext.seed.json"
                },
                files.Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal));
        }
        finally
        {
            foreach (var dbContext in dbContexts)
                dbContext.Dispose();

            if (Directory.Exists(outputDirectory))
                Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task ImportAsync_InsertsGeneratedRowsIntoMappedDatabase()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var options = new DbContextOptionsBuilder<SeedTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var dbContext = new SeedTestDbContext(options);

        try
        {
            var seedFile = Assert.Single(await LocalDevelopmentSeedDataGenerator.GenerateAsync(
                outputDirectory,
                [dbContext],
                rowsPerTable: 2,
                seed: 123));

            var importedRows = await LocalDevelopmentSeedDataImporter.ImportAsync(seedFile, dbContext);

            Assert.Equal(2, importedRows);
            Assert.Equal(2, await dbContext.Set<SeedTestEntity>().CountAsync());
        }
        finally
        {
            if (Directory.Exists(outputDirectory))
                Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task ImportAsync_PreservesGeneratedPrincipalKeysAndForeignKeys()
    {
        var outputDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var options = new DbContextOptionsBuilder<SeedRelationshipTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var dbContext = new SeedRelationshipTestDbContext(options);

        try
        {
            var seedFile = Assert.Single(await LocalDevelopmentSeedDataGenerator.GenerateAsync(
                outputDirectory,
                [dbContext],
                rowsPerTable: 2,
                seed: 321));

            var importedRows = await LocalDevelopmentSeedDataImporter.ImportAsync(seedFile, dbContext);

            Assert.Equal(4, importedRows);
            var principalIds = (await dbContext.Set<SeedParent>().Select(parent => parent.Id).ToListAsync()).ToHashSet();
            var childParentIds = await dbContext.Set<SeedChild>().Select(child => child.ParentId).ToListAsync();
            Assert.Equal(2, principalIds.Count);
            Assert.All(childParentIds, parentId => Assert.Contains(parentId, principalIds));
        }
        finally
        {
            if (Directory.Exists(outputDirectory))
                Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task ImportAsync_RejectsUnmappedColumnsBeforeTrackingRows()
    {
        var seedFilePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.seed.json");
        var options = new DbContextOptionsBuilder<SeedTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var dbContext = new SeedTestDbContext(options);
        await File.WriteAllTextAsync(seedFilePath,
            "{\"context\":\"SeedTestDbContext\",\"tables\":[{\"schema\":\"seed\",\"table\":\"seed_entity\",\"rows\":[{\"unexpected\":\"value\"}]}]}");

        try
        {
            var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
                LocalDevelopmentSeedDataImporter.ImportAsync(seedFilePath, dbContext));

            Assert.Contains("unmapped column", exception.Message);
            Assert.Empty(dbContext.ChangeTracker.Entries());
            Assert.Empty(await dbContext.Set<SeedTestEntity>().ToListAsync());
        }
        finally
        {
            File.Delete(seedFilePath);
        }
    }

    [Fact]
    public async Task GenerateAsync_RejectsZeroRowsPerTable()
    {
        var options = new DbContextOptionsBuilder<SeedTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var dbContext = new SeedTestDbContext(options);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            LocalDevelopmentSeedDataGenerator.GenerateAsync(
                Path.GetTempPath(),
                [dbContext],
                rowsPerTable: 0));
    }
}

public sealed class SeedTestDbContext(DbContextOptions<SeedTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SeedTestEntity>(entity =>
        {
            entity.ToTable("seed_entity", "seed");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).HasColumnName("id");
            entity.Property(value => value.Name).HasColumnName("name");
            entity.Property(value => value.CreatedDate).HasColumnName("created_date");
        });
    }
}

public sealed class SeedTestEntity
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public DateOnly CreatedDate { get; set; }
}

public sealed class SeedRelationshipTestDbContext(DbContextOptions<SeedRelationshipTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SeedParent>(entity =>
        {
            entity.ToTable("seed_parent", "seed");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(value => value.Name).HasColumnName("name");
        });

        modelBuilder.Entity<SeedChild>(entity =>
        {
            entity.ToTable("seed_child", "seed");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(value => value.ParentId).HasColumnName("parent_id");
            entity.HasOne<SeedParent>().WithMany().HasForeignKey(value => value.ParentId);
        });
    }
}

public sealed class SeedParent
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;
}

public sealed class SeedChild
{
    public int Id { get; set; }

    public int ParentId { get; set; }
}
