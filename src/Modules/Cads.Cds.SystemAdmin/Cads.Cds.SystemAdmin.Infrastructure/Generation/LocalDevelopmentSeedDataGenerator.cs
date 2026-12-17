using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Extensions;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation;

public static class LocalDevelopmentSeedDataGenerator
{
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static async Task<IReadOnlyList<string>> GenerateAsync(
        string outputDirectory,
        IEnumerable<DbContext> dbContexts,
        int rowsPerTable = 1,
        int seed = 1,
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<Type>? includedDbContextTypes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(dbContexts);

        if (rowsPerTable <= 0)
            throw new ArgumentOutOfRangeException(nameof(rowsPerTable), "Rows per table must be greater than zero.");

        var suppliedContexts = dbContexts.ToArray();
        if (suppliedContexts.Length == 0)
            throw new ArgumentException("At least one DbContext is required.", nameof(dbContexts));

        if (suppliedContexts.Any(context => context is null))
            throw new ArgumentException("DbContexts cannot contain null values.", nameof(dbContexts));

        var includedTypes = includedDbContextTypes?.ToArray();
        if (includedTypes?.Any(type => type is null) == true)
            throw new ArgumentException("Included DbContext types cannot contain null values.", nameof(includedDbContextTypes));

        var contexts = includedTypes is null
            ? suppliedContexts
            : suppliedContexts
                .Where(context => includedTypes.Any(type => type.IsAssignableFrom(context.GetType())))
                .ToArray();
        if (contexts.Length == 0)
            throw new ArgumentException("At least one supplied DbContext must match the inclusion list.", nameof(includedDbContextTypes));

        var unmatchedTypes = includedTypes?
            .Where(type => !suppliedContexts.Any(context => type.IsAssignableFrom(context.GetType())))
            .ToArray() ?? [];
        if (unmatchedTypes.Length > 0)
        {
            throw new ArgumentException(
                $"Included DbContext types were not supplied: {string.Join(", ", unmatchedTypes.Select(type => type.Name))}.",
                nameof(includedDbContextTypes));
        }

        var duplicateContextNames = contexts
            .GroupBy(context => context.GetType().Name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();
        if (duplicateContextNames.Length > 0)
            throw new ArgumentException($"DbContext names must be unique: {string.Join(", ", duplicateContextNames)}.", nameof(dbContexts));

        Directory.CreateDirectory(outputDirectory);
        var outputFiles = new List<string>(contexts.Length);
        var seedFiles = new List<(DbContext DbContext, TableSeed[] TableSeeds)>(contexts.Length);

        foreach (var dbContext in contexts)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var generatedTables = dbContext.Model.GetEntityTypes()
                .Where(entityType => entityType.BaseType is null
                    && !entityType.IsOwned()
                    && entityType.GetTableName() is not null
                    && entityType.GetViewName() is null)
                .OrderBy(entityType => entityType.GetSchema(), StringComparer.Ordinal)
                .ThenBy(entityType => entityType.GetTableName(), StringComparer.Ordinal)
                .Select((entityType, index) => GenerateTableSeed(dbContext, entityType, rowsPerTable, unchecked(seed + index)))
                .ToArray();
            var tableSeeds = LinkForeignKeys(generatedTables);
            seedFiles.Add((dbContext, tableSeeds));
        }

        LinkCrossContextForeignKeys(seedFiles);
        RemoveDuplicateTableSeeds(seedFiles);

        foreach (var (dbContext, tableSeeds) in seedFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var seedFile = new DbContextSeedFile(dbContext.GetType().Name, seed, DateTime.UtcNow, tableSeeds);
            var filePath = Path.Combine(outputDirectory, $"{dbContext.GetType().Name}.seed.json");
            await File.WriteAllTextAsync(filePath, JsonSerializer.Serialize(seedFile, s_jsonOptions), cancellationToken);
            outputFiles.Add(filePath);
        }

        return outputFiles;
    }

    private static GeneratedTableSeed GenerateTableSeed(DbContext dbContext, IEntityType entityType, int rowsPerTable, int seed)
    {
        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException($"Entity '{entityType.Name}' is not mapped to a table.");
        IReadOnlyList<IReadOnlyDictionary<string, object?>> rows;
        try
        {
            rows = GenerateCanonicalLookupRows(entityType, tableName)
                ?? (typeof(IDictionary<string, object>).IsAssignableFrom(entityType.ClrType)
                    ? GenerateDictionaryRows(entityType, tableName, rowsPerTable, seed)
                    : GenerateRows(
                        dbContext,
                        entityType.ClrType,
                        [.. entityType.GetProperties()
                            .Where(property => property.PropertyInfo?.CanWrite == true
                                && property.ValueGenerated != ValueGenerated.OnAddOrUpdate)
                            .Select((property, order) => new ColumnDefinition(property.Name, order: order))],
                        rowsPerTable,
                        seed));
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            throw new InvalidOperationException(
                $"Failed to generate seed rows for '{entityType.GetSchema()}.{tableName}' ({entityType.ClrType.Name}).",
                exception.InnerException);
        }

        ConformCrossColumnConstraints(entityType.GetSchema(), tableName, rows);
        return new GeneratedTableSeed(entityType, entityType.GetSchema(), tableName, rows);
    }

    private static void ConformCrossColumnConstraints(
        string? schema,
        string tableName,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> rows)
    {
        foreach (var row in rows)
        {
            if (string.Equals(schema, "cads", StringComparison.Ordinal)
                && string.Equals(tableName, "cts_parallel_import_work_queue", StringComparison.Ordinal)
                && row.TryGetValue("minimum_trans_id", out var minimumValue)
                && row.TryGetValue("maximum_trans_id", out var maximumValue)
                && minimumValue is not null
                && maximumValue is not null)
            {
                var minimum = Convert.ToInt64(minimumValue);
                var maximum = Convert.ToInt64(maximumValue);
                if (maximum < minimum)
                    ((IDictionary<string, object?>)row)["maximum_trans_id"] = minimum;
            }

            if (string.Equals(schema, "cads", StringComparison.Ordinal)
                && row.TryGetValue("start_date", out var startValue)
                && row.TryGetValue("end_date", out var endValue)
                && startValue is not null
                && endValue is not null)
            {
                var startDate = ConvertToDateOnly(startValue);
                var endDate = ConvertToDateOnly(endValue);
                if (startDate is not null && endDate is not null && endDate < startDate)
                    ((IDictionary<string, object?>)row)["end_date"] = startDate;
            }

            if (string.Equals(schema, "cads", StringComparison.Ordinal)
                && row.TryGetValue("issue_date", out var issueValue)
                && row.TryGetValue("end_date", out var noticeEndValue)
                && issueValue is not null
                && noticeEndValue is not null)
            {
                var issueDate = ConvertToDateOnly(issueValue);
                var endDate = ConvertToDateOnly(noticeEndValue);
                if (issueDate is not null && endDate is not null && endDate < issueDate)
                    ((IDictionary<string, object?>)row)["end_date"] = issueDate;
            }
        }
    }

    private static DateOnly? ConvertToDateOnly(object value)
    {
        return value switch
        {
            DateOnly date => date,
            DateTime dateTime => DateOnly.FromDateTime(dateTime),
            DateTimeOffset dateTimeOffset => DateOnly.FromDateTime(dateTimeOffset.DateTime),
            string text when DateOnly.TryParse(text, out var date) => date,
            _ => null
        };
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, object?>>? GenerateCanonicalLookupRows(
        IEntityType entityType,
        string tableName)
    {
        (short Id, string Description)[] values;
        string idColumn;

        if (string.Equals(entityType.GetSchema(), "cads", StringComparison.Ordinal)
            && string.Equals(tableName, "cts_file_import_statuses", StringComparison.Ordinal))
        {
            idColumn = "import_status_id";
            values =
            [
                (1, "pending"),
                (2, "transferred"),
                (3, "split"),
                (4, "completed"),
                (5, "error")
            ];
        }
        else if (string.Equals(entityType.GetSchema(), "cads", StringComparison.Ordinal)
            && string.Equals(tableName, "cts_file_processing_statuses", StringComparison.Ordinal))
        {
            idColumn = "processing_status_id";
            values =
            [
                (1, "pending"),
                (2, "processing"),
                (3, "completed"),
                (4, "error")
            ];
        }
        else
        {
            return null;
        }

        var table = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());
        return values.Select(value =>
        {
            var row = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                [idColumn] = value.Id,
                ["status_description"] = value.Description
            };

            foreach (var property in entityType.GetProperties())
            {
                var column = property.GetColumnName(table);
                if (column is not null && !row.ContainsKey(column))
                    row[column] = null;
            }

            return (IReadOnlyDictionary<string, object?>)row;
        }).ToArray();
    }

    private static bool IsCanonicalLookupTable(GeneratedTableSeed table)
        => string.Equals(table.Schema, "cads", StringComparison.Ordinal)
            && (string.Equals(table.Table, "cts_file_import_statuses", StringComparison.Ordinal)
                || string.Equals(table.Table, "cts_file_processing_statuses", StringComparison.Ordinal));

    private static void RemoveDuplicateTableSeeds(IList<(DbContext DbContext, TableSeed[] TableSeeds)> seedFiles)
    {
        var canonicalTableOwners = seedFiles
            .SelectMany(seedFile => seedFile.TableSeeds
                .Select(table => (seedFile.DbContext, Table: table)))
            .GroupBy(item => (item.Table.Schema, item.Table.Table))
            .ToDictionary(
                group => group.Key,
                group => group
                    .Where(item => item.DbContext.GetType().Name == "CadsGQDbContext")
                    .Select(item => item.DbContext)
                    .FirstOrDefault()
                    ?? group.First().DbContext);

        for (var index = 0; index < seedFiles.Count; index++)
        {
            var (dbContext, tableSeeds) = seedFiles[index];
            seedFiles[index] = (
                dbContext,
                tableSeeds
                    .Where(table => ReferenceEquals(canonicalTableOwners[(table.Schema, table.Table)], dbContext))
                    .ToArray());
        }
    }

    private static void LinkCrossContextForeignKeys(IReadOnlyList<(DbContext DbContext, TableSeed[] TableSeeds)> seedFiles)
    {
        var tables = seedFiles
            .SelectMany(seedFile => seedFile.TableSeeds)
            .GroupBy(table => (table.Schema, table.Table))
            .ToDictionary(group => group.Key, group => group.First());

        var canonicalFileImportTable = seedFiles
            .FirstOrDefault(seedFile =>
                seedFile.DbContext.GetType().Name == "CadsGQDbContext")
            .TableSeeds?
            .FirstOrDefault(table =>
                string.Equals(table.Schema, "cads", StringComparison.Ordinal)
                && string.Equals(table.Table, "cts_file_imports", StringComparison.Ordinal));

        if (canonicalFileImportTable is null
            && tables.TryGetValue(("cads", "cts_file_imports"), out var groupedFileImportTable))
        {
            canonicalFileImportTable = groupedFileImportTable;
        }

        if (canonicalFileImportTable?.Rows.Count > 0)
        {
            var fileImportRow = canonicalFileImportTable.Rows[0] as Dictionary<string, object?>;
            if (fileImportRow is not null
                && fileImportRow.TryGetValue("cts_file_import_id", out var fileImportId)
                && fileImportId is not null)
            {
                foreach (var seedFile in seedFiles)
                {
                    foreach (var table in seedFile.TableSeeds)
                    {
                        foreach (var row in table.Rows)
                        {
                            if (row is Dictionary<string, object?> mutableRow
                                && mutableRow.ContainsKey("cts_file_import_id"))
                            {
                                mutableRow["cts_file_import_id"] = fileImportId;
                            }
                        }
                    }
                }
            }
        }

        foreach (var auditTable in tables
                     .Where(item => string.Equals(item.Key.Schema, "cts_audit", StringComparison.Ordinal))
                     .Select(item => item.Value))
        {
            if (!tables.TryGetValue(("cts_transactions", auditTable.Table), out var principalTable)
                || principalTable.Rows.Count == 0
                || auditTable.Rows.Count == 0)
                continue;

            for (var index = 0; index < auditTable.Rows.Count; index++)
            {
                var auditRow = auditTable.Rows[index] as Dictionary<string, object?>;
                if (auditRow is null || !auditRow.ContainsKey("audit_trans_id"))
                    continue;

                var principalRow = principalTable.Rows[index % principalTable.Rows.Count] as Dictionary<string, object?>;
                if (principalRow is not null && principalRow.TryGetValue("trans_id", out var transId))
                    auditRow["audit_trans_id"] = transId;
            }
        }
    }

    private static TableSeed[] LinkForeignKeys(IReadOnlyList<GeneratedTableSeed> generatedTables)
    {
        var tablesByEntityType = generatedTables.ToDictionary(table => table.EntityType);
        var rowsByTable = generatedTables.ToDictionary(
            table => table,
            table => table.Rows.Select(row => new Dictionary<string, object?>(row, StringComparer.Ordinal)).ToArray());
        var linkedValues = new DisjointSet<FieldAddress>();

        foreach (var table in generatedTables)
        {
            var tableIdentifier = StoreObjectIdentifier.Table(table.Table, table.Schema);
            var rows = rowsByTable[table];

            foreach (var foreignKey in table.EntityType.GetForeignKeys())
            {
                var dependentColumns = foreignKey.Properties
                    .Select(property => (Property: property, Column: property.GetColumnName(tableIdentifier)))
                    .ToArray();
                if (dependentColumns.Any(column => column.Column is null))
                    continue;

                if (!tablesByEntityType.TryGetValue(foreignKey.PrincipalEntityType, out var principalTable)
                    || principalTable.Rows.Count == 0)
                {
                    if (dependentColumns.All(column => column.Property.IsNullable))
                    {
                        foreach (var row in rows)
                            foreach (var column in dependentColumns)
                                row[column.Column!] = null;
                        continue;
                    }

                    throw new InvalidOperationException(
                        $"Cannot generate referentially safe rows for '{table.Schema}.{table.Table}': " +
                        $"required foreign key references '{foreignKey.PrincipalEntityType.GetSchema()}.{foreignKey.PrincipalEntityType.GetTableName()}', " +
                        "which is not included in this DbContext seed.");
                }

                var principalTableIdentifier = StoreObjectIdentifier.Table(principalTable.Table, principalTable.Schema);
                var principalColumns = foreignKey.PrincipalKey.Properties
                    .Select(property => property.GetColumnName(principalTableIdentifier))
                    .ToArray();
                if (principalColumns.Any(column => column is null))
                {
                    throw new InvalidOperationException(
                        $"Cannot generate referentially safe rows for '{table.Schema}.{table.Table}': " +
                        $"the principal key for '{principalTable.Schema}.{principalTable.Table}' is not mapped to columns.");
                }

                for (var index = 0; index < rows.Length; index++)
                {
                    var principalRowIndex = index % principalTable.Rows.Count;
                    for (var keyIndex = 0; keyIndex < dependentColumns.Length; keyIndex++)
                    {
                        var dependentColumn = dependentColumns[keyIndex].Column!;
                        var principalColumn = principalColumns[keyIndex]!;
                        if (!rowsByTable[principalTable][principalRowIndex].ContainsKey(principalColumn))
                        {
                            throw new InvalidOperationException(
                                $"Cannot generate referentially safe rows for '{table.Schema}.{table.Table}': " +
                                $"principal key column '{principalColumn}' was not generated for '{principalTable.Schema}.{principalTable.Table}'.");
                        }

                        if (IsCanonicalLookupTable(principalTable))
                        {
                            rows[index][dependentColumn] = rowsByTable[principalTable][principalRowIndex][principalColumn];
                            continue;
                        }

                        linkedValues.Union(
                            new FieldAddress(table, index, dependentColumn),
                            new FieldAddress(principalTable, principalRowIndex, principalColumn));
                    }
                }
            }
        }

        foreach (var group in linkedValues.Groups())
        {
            var value = group
                .Select(address => rowsByTable[address.Table][address.RowIndex][address.Column])
                .FirstOrDefault(candidate => candidate is not null);
            foreach (var address in group)
                rowsByTable[address.Table][address.RowIndex][address.Column] = value;
        }

        return [.. generatedTables.Select(table => new TableSeed(table.Schema, table.Table, rowsByTable[table]))];
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, object?>> GenerateDictionaryRows(
        IEntityType entityType,
        string tableName,
        int rowsPerTable,
        int seed)
    {
        var faker = new Bogus.Faker
        {
            Random = new Bogus.Randomizer(seed)
        };
        var table = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());

        return Enumerable.Range(0, rowsPerTable)
            .Select(_ => (IReadOnlyDictionary<string, object?>)entityType.GetProperties()
                .Where(property => property.ValueGenerated != ValueGenerated.OnAddOrUpdate)
                .ToDictionary(
                    property => property.GetColumnName(table) ?? property.Name,
                    property => faker.GenerateDefaultValue(property.Name, property.ClrType, property, tableName)))
            .ToArray();
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, object?>> GenerateRows(
        DbContext dbContext,
        Type entityType,
        IReadOnlyList<ColumnDefinition> columns,
        int rowsPerTable,
        int seed)
    {
        var method = typeof(LocalDevelopmentSeedDataGenerator)
            .GetMethod(nameof(GenerateRows), BindingFlags.NonPublic | BindingFlags.Static, [typeof(DbContext), typeof(IReadOnlyList<ColumnDefinition>), typeof(int), typeof(int)])
            ?? throw new InvalidOperationException("Generic seed row generator could not be found.");
        var genericMethod = method.MakeGenericMethod(entityType);

        return (IReadOnlyList<IReadOnlyDictionary<string, object?>>)(genericMethod.Invoke(null, [dbContext, columns, rowsPerTable, seed])
            ?? throw new InvalidOperationException($"Seed rows could not be generated for entity '{entityType.Name}'."));
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, object?>> GenerateRows<TEntity>(
        DbContext dbContext,
        IReadOnlyList<ColumnDefinition> columns,
        int rowsPerTable,
        int seed)
        where TEntity : class, new()
    {
        var keys = Enumerable.Range(1, rowsPerTable).Select(value => (decimal)value).ToArray();
        var context = new GenerationContext(keys
            .Select(key => new GenerationRowContext(key, new Dictionary<string, decimal>()))
            .ToArray());
        var request = new CreateGenerationRequestDto
        {
            Scenario = "local-development-seed",
            UpdateBusinessKeys = keys
        };
        var generator = new ContentGenerator<TEntity>(dbContext, columnDefinitions: columns);

        return generator.Generate(request, context, seed);
    }

    private sealed record DbContextSeedFile(
        string Context,
        int Seed,
        DateTime GeneratedAtUtc,
        IReadOnlyList<TableSeed> Tables);

    private readonly record struct FieldAddress(GeneratedTableSeed Table, int RowIndex, string Column);

    private sealed class DisjointSet<T> where T : notnull
    {
        private readonly Dictionary<T, T> _parents = [];

        public void Union(T left, T right)
        {
            var leftRoot = Find(left);
            var rightRoot = Find(right);
            if (!EqualityComparer<T>.Default.Equals(leftRoot, rightRoot))
                _parents[leftRoot] = rightRoot;
        }

        public IEnumerable<IReadOnlyList<T>> Groups()
            => _parents.Keys
                .GroupBy(Find)
                .Select(group => (IReadOnlyList<T>)group.ToArray());

        private T Find(T value)
        {
            if (!_parents.TryGetValue(value, out var parent))
            {
                _parents.Add(value, value);
                return value;
            }

            if (EqualityComparer<T>.Default.Equals(parent, value))
                return value;

            var root = Find(parent);
            _parents[value] = root;
            return root;
        }
    }

    private sealed class GeneratedTableSeed(
        IEntityType entityType,
        string? schema,
        string table,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> rows)
    {
        public IEntityType EntityType { get; } = entityType;
        public string? Schema { get; } = schema;
        public string Table { get; } = table;
        public IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows { get; set; } = rows;
    }

    private sealed record TableSeed(
        string? Schema,
        string Table,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows);
}