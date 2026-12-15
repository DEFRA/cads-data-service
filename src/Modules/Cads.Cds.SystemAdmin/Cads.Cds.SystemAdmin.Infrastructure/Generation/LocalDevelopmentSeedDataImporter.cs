using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using NpgsqlTypes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation;

public static class LocalDevelopmentSeedDataImporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static async Task<int> ImportAsync(
        string seedFilePath,
        DbContext dbContext,
        bool validateOnly = false,
        CancellationToken cancellationToken = default,
        ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(seedFilePath);
        ArgumentNullException.ThrowIfNull(dbContext);

        EnsureLocalPostgresTarget(dbContext);
        if (validateOnly && !dbContext.Database.IsRelational())
            throw new InvalidOperationException("Validate-only imports require a relational database transaction.");
        if (dbContext.ChangeTracker.Entries().Any())
            throw new InvalidOperationException("Seed imports require a DbContext with no tracked entities.");

        var fileContent = await File.ReadAllTextAsync(seedFilePath, cancellationToken);
        var seedFile = JsonSerializer.Deserialize<DbContextSeedFile>(fileContent, JsonOptions)
            ?? throw new InvalidDataException("The seed file is empty or invalid.");

        if (!string.Equals(seedFile.Context, dbContext.GetType().Name, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Seed file context '{seedFile.Context}' does not match DbContext '{dbContext.GetType().Name}'.");
        }

        var rows = ExcludeDuplicatePrimaryKeyRows(ValidateRows(dbContext, seedFile), logger);
        await using var transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            if (string.Equals(
                    dbContext.Database.ProviderName,
                    "Npgsql.EntityFrameworkCore.PostgreSQL",
                    StringComparison.Ordinal))
            {
                await InsertPostgresRowsAsync(dbContext, rows, cancellationToken);
            }
            else
            {
                foreach (var row in rows)
                    AddRow(dbContext, row);

                await dbContext.SaveChangesAsync(cancellationToken);
            }

            if (transaction is not null)
            {
                if (validateOnly)
                    await transaction.RollbackAsync(cancellationToken);
                else
                    await transaction.CommitAsync(cancellationToken);
            }

            return rows.Count;
        }
        catch(Exception ex)
        {
            if (transaction is not null)
                await transaction.RollbackAsync(CancellationToken.None);

            dbContext.ChangeTracker.Clear();
            throw;
        }
        finally
        {
            if (validateOnly)
                dbContext.ChangeTracker.Clear();
        }
    }

    private static void EnsureLocalPostgresTarget(DbContext dbContext)
    {
        if (!dbContext.Database.IsRelational())
        {
            if (string.Equals(
                    dbContext.Database.ProviderName,
                    "Microsoft.EntityFrameworkCore.InMemory",
                    StringComparison.Ordinal))
                return;

            throw new InvalidOperationException("Seed imports are supported only for local PostgreSQL databases.");
        }

        if (!string.Equals(
                dbContext.Database.ProviderName,
                "Npgsql.EntityFrameworkCore.PostgreSQL",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Seed imports are supported only for local PostgreSQL databases.");
        }

        var connection = dbContext.Database.GetDbConnection();
        var connectionString = connection.ConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("The DbContext has no configured PostgreSQL connection string.");

        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        if (!IsLocalHost(settings.Host))
        {
            throw new InvalidOperationException(
                $"Refusing to import seed data into non-local PostgreSQL host '{settings.Host}'. " +
                "Use a local PostgreSQL database (localhost, loopback, or cads-postgres).");
        }
    }

    private static bool IsLocalHost(string host)
        => string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "cads-postgres", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase)
            || System.Net.IPAddress.TryParse(host, out var address) && System.Net.IPAddress.IsLoopback(address);

    private static void ConfigureNpgsqlParameter(
        NpgsqlParameter parameter,
        IProperty property,
        StoreObjectIdentifier table,
        object value)
    {
        var columnType = property.GetColumnType(table)?.ToLowerInvariant();
        if (columnType is not ("json" or "jsonb"))
        {
            parameter.Value = value;
            return;
        }

        parameter.NpgsqlDbType = columnType == "jsonb" ? NpgsqlDbType.Jsonb : NpgsqlDbType.Json;

        if (value is DBNull or null)
        {
            parameter.Value = value;
        }
        else if (value is JsonElement element)
        {
            parameter.Value = element.Clone();
        }
        else if (value is string text)
        {
            try
            {
                using var document = JsonDocument.Parse(text);
                parameter.Value = document.RootElement.Clone();
            }
            catch (JsonException)
            {
                parameter.Value = JsonSerializer.SerializeToElement(text);
            }
        }
        else
        {
            parameter.Value = JsonSerializer.SerializeToElement(value, value.GetType());
        }
    }

    private static IReadOnlyList<ValidatedRow> ValidateRows(DbContext dbContext, DbContextSeedFile seedFile)
    {
        ArgumentNullException.ThrowIfNull(seedFile.Tables);

        var entityTypes = dbContext.Model.GetEntityTypes()
            .Where(entityType => entityType.BaseType is null
                && !entityType.IsOwned()
                && entityType.GetTableName() is not null
                && entityType.GetViewName() is null)
            .ToDictionary(
                entityType => (entityType.GetSchema(), entityType.GetTableName()!),
                entityType => entityType);

        var validatedRows = new List<ValidatedRow>();
        var seenTables = new HashSet<(string? Schema, string Table)>();

        foreach (var tableSeed in seedFile.Tables)
        {
            if (string.IsNullOrWhiteSpace(tableSeed.Table))
                throw new InvalidDataException("A seed table is missing its table name.");

            var tableKey = (tableSeed.Schema, tableSeed.Table);
            if (!seenTables.Add(tableKey))
                throw new InvalidDataException($"Seed file contains duplicate table '{tableSeed.Schema}.{tableSeed.Table}'.");

            if (!entityTypes.TryGetValue(tableKey, out var entityType))
            {
                throw new InvalidDataException(
                    $"Table '{tableSeed.Schema}.{tableSeed.Table}' is not mapped by DbContext '{dbContext.GetType().Name}'.");
            }

            if (tableSeed.Rows is null)
                throw new InvalidDataException($"Seed table '{tableSeed.Table}' has no rows collection.");

            var table = StoreObjectIdentifier.Table(tableSeed.Table, tableSeed.Schema);
            var propertiesByColumn = entityType.GetProperties()
                .Select(property => (Property: property, ColumnName: property.GetColumnName(table)))
                .Where(item => item.ColumnName is not null)
                .ToDictionary(item => item.ColumnName!, item => item.Property, StringComparer.Ordinal);

            foreach (var row in tableSeed.Rows)
            {
                if (row is null)
                    throw new InvalidDataException($"Seed table '{tableSeed.Table}' contains a null row.");

                var unknownColumns = row.Keys.Where(column => !propertiesByColumn.ContainsKey(column)).ToArray();
                if (unknownColumns.Length > 0)
                {
                    throw new InvalidDataException(
                        $"Seed table '{tableSeed.Table}' contains unmapped column(s): {string.Join(", ", unknownColumns)}.");
                }

                var values = new Dictionary<IProperty, object?>();
                foreach (var property in entityType.GetProperties())
                {
                    var columnName = property.GetColumnName(table);
                    if (columnName is null || property.ValueGenerated == ValueGenerated.OnAddOrUpdate)
                        continue;

                    if (!row.TryGetValue(columnName, out var jsonValue))
                    {
                        if (property.ValueGenerated == ValueGenerated.Never && !property.IsNullable)
                        {
                            throw new InvalidDataException(
                                $"Seed row for '{tableSeed.Table}' is missing required column '{columnName}'.");
                        }

                        continue;
                    }

                    if (jsonValue.ValueKind == JsonValueKind.Null && !property.IsNullable)
                    {
                        throw new InvalidDataException(
                            $"Seed row for '{tableSeed.Table}' has null for required column '{columnName}'.");
                    }

                    try
                    {
                        values.Add(property, JsonSerializer.Deserialize(jsonValue.GetRawText(), property.ClrType, JsonOptions));
                    }
                    catch (JsonException exception)
                    {
                        throw new InvalidDataException(
                            $"Seed value for column '{columnName}' in table '{tableSeed.Table}' has the wrong type.", exception);
                    }
                }

                validatedRows.Add(new ValidatedRow(entityType, values));
            }
        }

        return validatedRows;
    }

    private static IReadOnlyList<ValidatedRow> ExcludeDuplicatePrimaryKeyRows(
        IReadOnlyList<ValidatedRow> rows,
        ILogger? logger)
    {
        var seenKeys = new HashSet<PrimaryKey>();
        var uniqueRows = new List<ValidatedRow>(rows.Count);

        foreach (var row in rows)
        {
            var primaryKey = row.EntityType.FindPrimaryKey();
            if (primaryKey is null)
            {
                uniqueRows.Add(row);
                continue;
            }

            var keyValues = primaryKey.Properties
                .Select(property => row.Values.TryGetValue(property, out var value) ? value : null)
                .ToArray();
            if (keyValues.Any(value => value is null))
            {
                uniqueRows.Add(row);
                continue;
            }

            if (seenKeys.Add(new PrimaryKey(row.EntityType, keyValues)))
            {
                uniqueRows.Add(row);
                continue;
            }

            var tableName = row.EntityType.GetTableName()
                ?? throw new InvalidDataException($"Entity '{row.EntityType.Name}' is not mapped to a table.");
            var table = StoreObjectIdentifier.Table(tableName, row.EntityType.GetSchema());
            var keyDescription = string.Join(", ", primaryKey.Properties.Select((property, index) =>
                $"{property.GetColumnName(table)}={keyValues[index]}"));
            logger?.LogWarning(
                "Excluded duplicate seed record for {Schema}.{Table} with primary key {PrimaryKey}",
                row.EntityType.GetSchema() ?? "public",
                tableName,
                keyDescription);
        }

        return uniqueRows;
    }

    private sealed class PrimaryKey : IEquatable<PrimaryKey>
    {
        private readonly IEntityType _entityType;
        private readonly object?[] _values;

        public PrimaryKey(IEntityType entityType, object?[] values)
        {
            _entityType = entityType;
            _values = values;
        }

        public bool Equals(PrimaryKey? other)
            => other is not null
                && _entityType == other._entityType
                && _values.SequenceEqual(other._values);

        public override bool Equals(object? obj) => obj is PrimaryKey other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(_entityType);
            foreach (var value in _values)
                hash.Add(value);
            return hash.ToHashCode();
        }
    }

    private static async Task InsertPostgresRowsAsync(
        DbContext dbContext,
        IReadOnlyList<ValidatedRow> rows,
        CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection();
        await using (var deferConstraints = connection.CreateCommand())
        {
            deferConstraints.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            deferConstraints.CommandText = "SET CONSTRAINTS ALL DEFERRED";
            await deferConstraints.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var row in OrderRows(rows))
            await InsertPostgresRowAsync(dbContext, row, cancellationToken);

        foreach (var group in rows
            .SelectMany(row => row.Values.Keys
                .Where(property => ShouldAdvanceSequence(row.EntityType, property))
                .Select(property => (Row: row, Property: property)))
            .GroupBy(item => (item.Row.EntityType, item.Property)))
        {
            await AdvanceSequenceAsync(dbContext, group.Key.EntityType, group.Key.Property, cancellationToken);
        }
    }

    internal static bool ShouldAdvanceSequence(IEntityType entityType, IProperty property)
    {
        var tableName = entityType.GetTableName()
            ?? throw new InvalidDataException($"Entity '{entityType.Name}' is not mapped to a table.");
        var table = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());

        return property.GetValueGenerationStrategy(table) is
            NpgsqlValueGenerationStrategy.IdentityAlwaysColumn or
            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn or
            NpgsqlValueGenerationStrategy.SerialColumn;
    }

    private static IEnumerable<ValidatedRow> OrderRows(IReadOnlyList<ValidatedRow> rows)
    {
        var remaining = rows.Select(row => row.EntityType).Distinct().ToHashSet();
        var orderedTypes = new List<IEntityType>(remaining.Count);

        while (remaining.Count > 0)
        {
            var readyTypes = remaining
                .Where(entityType => !entityType.GetForeignKeys().Any(foreignKey =>
                    foreignKey.PrincipalEntityType != entityType && remaining.Contains(foreignKey.PrincipalEntityType)))
                .ToArray();
            if (readyTypes.Length == 0)
            {
                orderedTypes.AddRange(remaining.OrderBy(entityType => entityType.GetSchema(), StringComparer.Ordinal)
                    .ThenBy(entityType => entityType.GetTableName(), StringComparer.Ordinal));
                break;
            }

            orderedTypes.AddRange(readyTypes);
            remaining.ExceptWith(readyTypes);
        }

        var order = orderedTypes.Select((entityType, index) => (entityType, index))
            .ToDictionary(item => item.entityType, item => item.index);
        return rows.OrderBy(row => order[row.EntityType]);
    }

    private static async Task InsertPostgresRowAsync(
        DbContext dbContext,
        ValidatedRow row,
        CancellationToken cancellationToken)
    {
        var tableName = row.EntityType.GetTableName()
            ?? throw new InvalidDataException($"Entity '{row.EntityType.Name}' is not mapped to a table.");
        var table = StoreObjectIdentifier.Table(tableName, row.EntityType.GetSchema());
        var columns = row.Values
            .Select(item => (Property: item.Key, Column: item.Key.GetColumnName(table), item.Value))
            .Where(item => item.Column is not null)
            .ToArray();
        var qualifiedTable = QualifyTable(row.EntityType.GetSchema(), tableName);
        var command = dbContext.Database.GetDbConnection().CreateCommand();
        await using (command)
        {
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            if (columns.Length == 0)
            {
                command.CommandText = $"INSERT INTO {qualifiedTable} DEFAULT VALUES";
            }
            else
            {
                var identityAlways = columns.Any(item =>
                    item.Property.GetValueGenerationStrategy(table) == NpgsqlValueGenerationStrategy.IdentityAlwaysColumn);
                var names = string.Join(", ", columns.Select(item => QuoteIdentifier(item.Column!)));
                var parameters = string.Join(", ", columns.Select((_, index) => $"@p{index}"));
                command.CommandText = $"INSERT INTO {qualifiedTable} ({names}) " +
                    (identityAlways ? "OVERRIDING SYSTEM VALUE " : string.Empty) +
                    $"VALUES ({parameters})";

                for (var index = 0; index < columns.Length; index++)
                {
                    var parameter = command.CreateParameter();
                    parameter.ParameterName = $"p{index}";
                    var property = columns[index].Property;
                    var converter = property.GetTypeMapping().Converter;
                    var value = converter?.ConvertToProvider(columns[index].Value)
                        ?? columns[index].Value
                        ?? DBNull.Value;

                    if (parameter is NpgsqlParameter npgsqlParameter)
                        ConfigureNpgsqlParameter(npgsqlParameter, property, table, value);
                    else
                        parameter.Value = value;

                    command.Parameters.Add(parameter);
                }
            }

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task AdvanceSequenceAsync(
        DbContext dbContext,
        IEntityType entityType,
        IProperty property,
        CancellationToken cancellationToken)
    {
        var tableName = entityType.GetTableName()
            ?? throw new InvalidDataException($"Entity '{entityType.Name}' is not mapped to a table.");
        var table = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());
        var columnName = property.GetColumnName(table);
        if (columnName is null)
            return;

        var command = dbContext.Database.GetDbConnection().CreateCommand();
        await using (command)
        {
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = $"SELECT setval(pg_get_serial_sequence(@table, @column), " +
                $"GREATEST(COALESCE(MAX({QuoteIdentifier(columnName)}), 1), 1), " +
                $"MAX({QuoteIdentifier(columnName)}) IS NOT NULL) FROM {QualifyTable(entityType.GetSchema(), tableName)}";
            var tableParameter = command.CreateParameter();
            tableParameter.ParameterName = "table";
            tableParameter.Value = QualifyTable(entityType.GetSchema(), tableName);
            command.Parameters.Add(tableParameter);
            var columnParameter = command.CreateParameter();
            columnParameter.ParameterName = "column";
            columnParameter.Value = columnName;
            command.Parameters.Add(columnParameter);
            await command.ExecuteScalarAsync(cancellationToken);
        }
    }

    private static string QualifyTable(string? schema, string table)
        => $"{QuoteIdentifier(schema ?? "public")}.{QuoteIdentifier(table)}";

    private static string QuoteIdentifier(string identifier)
        => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static void AddRow(DbContext dbContext, ValidatedRow row)
    {
        var isPropertyBag = typeof(IDictionary<string, object>).IsAssignableFrom(row.EntityType.ClrType);
        var entity = isPropertyBag
            ? new Dictionary<string, object?>()
            : Activator.CreateInstance(row.EntityType.ClrType)
                ?? throw new InvalidDataException($"Cannot create entity '{row.EntityType.ClrType.Name}'.");
        var propertyBag = entity as Dictionary<string, object?>;

        foreach (var (property, value) in row.Values)
        {
            if (propertyBag is not null)
                propertyBag[property.Name] = value!;
            else if (property.PropertyInfo?.CanWrite == true)
                property.PropertyInfo.SetValue(entity, value);
        }

        if (propertyBag is not null)
        {
            dbContext.Set<Dictionary<string, object?>>(row.EntityType.Name).Add(propertyBag);
            return;
        }

        dbContext.Add(entity);
        foreach (var (property, value) in row.Values)
        {
            if (property.PropertyInfo?.CanWrite != true)
                dbContext.Entry(entity).Property(property.Name).CurrentValue = value;
        }
    }

    private sealed record DbContextSeedFile(string Context, IReadOnlyList<TableSeed> Tables);

    private sealed record ValidatedRow(IEntityType EntityType, IReadOnlyDictionary<IProperty, object?> Values);

    private sealed record TableSeed(
        string? Schema,
        string Table,
        IReadOnlyList<Dictionary<string, JsonElement>> Rows);
}
