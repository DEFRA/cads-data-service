using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Extensions;

public static class RulesRxtensions
{
    public static object? GenerateDefaultValue(this Bogus.Faker faker, PropertyInfo property, IReadOnlyProperty? entityTypeProperty = null)
        => faker.GenerateDefaultValue(property.Name, property.PropertyType, entityTypeProperty);

    public static object? GenerateDefaultValue(
        this Bogus.Faker faker,
        string propertyName,
        Type propertyType,
        IReadOnlyProperty? entityTypeProperty = null,
        string? tableName = null)
    {
        var type = Nullable.GetUnderlyingType(propertyType)
            ?? propertyType;

        if (type == typeof(string))
            return GenerateConstrainedString(faker, propertyName, entityTypeProperty, tableName);

        if (type == typeof(int))
            return faker.Random.Int(1, 1000);

        if (type == typeof(long))
            return faker.Random.Long(1, 100000);

        if (type == typeof(short))
            return (short)faker.Random.Int(1, 1000);

        if (type == typeof(ushort))
            return (ushort)faker.Random.Int(1, 1000);

        if (type == typeof(byte))
            return (byte)faker.Random.Int(1, byte.MaxValue);

        if (type == typeof(sbyte))
            return (sbyte)faker.Random.Int(sbyte.MinValue, sbyte.MaxValue);

        if (type == typeof(uint))
            return (uint)faker.Random.Int(1, 100000);

        if (type == typeof(ulong))
            return (ulong)faker.Random.Long(1, 100000);

        if (type == typeof(bool))
            return faker.Random.Bool();

        if (type == typeof(float))
            return faker.Random.Float(0, 1000);

        if (type == typeof(double))
            return faker.Random.Double(0, 1000);

        if (type == typeof(char))
            return faker.Random.Char('a', 'z');

        if (type == typeof(byte[]))
            return faker.Random.Bytes(8);

        if (type == typeof(decimal))
            return GenerateDecimal(faker, entityTypeProperty?.GetPrecision(), entityTypeProperty?.GetScale());

        if (type == typeof(DateTime))
            return DateTime.UtcNow.AddDays(-faker.Random.Int(0, 3650)).Date;

        if (type == typeof(DateOnly))
            return DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-faker.Random.Int(0, 3650)));

        if (type == typeof(DateTimeOffset))
            return faker.Date.RecentOffset(3650);

        if (type == typeof(TimeOnly))
            return TimeOnly.FromDateTime(faker.Date.Recent());

        if (type == typeof(TimeSpan))
            return TimeSpan.FromMinutes(faker.Random.Int(0, 1440));

        if (type == typeof(Guid))
            return faker.Random.Guid();

        if (type.IsEnum)
        {
            var values = Enum.GetValues(type);
            return values.Length == 0 ? null : values.GetValue(faker.Random.Int(0, values.Length - 1));
        }

        return null;
    }

    private static string GenerateConstrainedString(
        Bogus.Faker faker,
        string propertyName,
        IReadOnlyProperty? entityTypeProperty,
        string? tableName)
    {
        if (entityTypeProperty is not null)
        {
            var declaringEntityType = entityTypeProperty.DeclaringType as IReadOnlyEntityType;
            string[] constrainedValues = [];
            try
            {
                constrainedValues = declaringEntityType?.GetCheckConstraints()
                    .Where(constraint => constraint.Sql.Contains(propertyName, StringComparison.OrdinalIgnoreCase))
                    .SelectMany(constraint => Regex.Matches(constraint.Sql, "'((?:''|[^'])*)'"))
                    .Select(match => match.Groups[1].Value.Replace("''", "'"))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray() ?? [];
            }
            catch (InvalidOperationException)
            {
                // In-memory EF models do not store relational check constraints.
            }

            if (constrainedValues.Length > 0)
                return faker.PickRandom(constrainedValues);

            tableName ??= declaringEntityType?.GetTableName();
            if (string.Equals(propertyName, "AuditAction", StringComparison.OrdinalIgnoreCase))
            {
                return faker.PickRandom("UPDATE", "DELETE");
            }

            if (string.Equals(propertyName, "LogLevel", StringComparison.OrdinalIgnoreCase)
                && string.Equals(tableName, "cts_file_imports_log", StringComparison.OrdinalIgnoreCase))
            {
                return faker.PickRandom("info", "warning", "error");
            }

            if (string.Equals(propertyName, "Status", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(tableName, "cla_pseudo_anonymisation_progress", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(tableName, "cts_pseudo_anonymisation_progress", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("PENDING", "RUNNING", "COMPLETED", "ERROR");

                if (string.Equals(tableName, "cts_parallel_import_runs", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("planning", "ready", "processing bulk", "bulk complete", "processing errors", "complete", "complete with errors", "failed");

                if (string.Equals(tableName, "cts_parallel_import_status", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("not started", "blocked by parents", "ready", "processing bulk", "bulk complete", "bulk complete with deferred rows", "processing errors", "complete", "complete with errors", "failed");

                if (string.Equals(tableName, "cts_parallel_import_constraint_restore_log", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("restored", "already present", "failed", "skipped");

                if (string.Equals(tableName, "cts_parallel_import_workers", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("starting", "working", "waiting", "complete", "failed");

                if (string.Equals(tableName, "cts_parallel_import_deferred_rows", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("pending", "resolved", "error");

                if (string.Equals(tableName, "mi_report_job", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("pending", "processing", "complete", "failed", "expiring", "expired");

                if (string.Equals(tableName, "mi_report_job_outbox", StringComparison.OrdinalIgnoreCase))
                    return faker.PickRandom("pending", "dispatching", "dispatched", "failed");
            }

            if (string.Equals(propertyName, "State", StringComparison.OrdinalIgnoreCase)
                && string.Equals(tableName, "cts_parallel_import_work_queue", StringComparison.OrdinalIgnoreCase))
            {
                return faker.PickRandom("blocked", "ready", "processing", "complete", "complete with deferred rows", "failed");
            }
        }

        return GenerateString(faker, propertyName, entityTypeProperty?.GetMaxLength());
    }

    public static string GenerateString(this Bogus.Faker faker, string propertyName, int? maxLength = null)
    {
        var value = propertyName.ToLower() switch
        {
            var x when x.Contains("firstname") => faker.Name.FirstName(),
            var x when x.Contains("lastname") => faker.Name.LastName(),
            var x when x.Contains("email") => faker.Internet.Email(),
            var x when x.Contains("phone") => faker.Phone.PhoneNumber("###########"),
            _ => null
        };

        if (value is not null)
            return maxLength is > 0 && value.Length > maxLength ? value[..maxLength.Value] : value;

        const int suffixLength = 8;
        if (maxLength is not > 0 || maxLength >= propertyName.Length + 1 + suffixLength)
            return $"{propertyName}_{faker.Random.AlphaNumeric(suffixLength)}";

        // Too long for the column: keep a random suffix so values stay distinct, shorten the prefix instead.
        var max = maxLength.Value;
        if (max <= suffixLength)
            return faker.Random.AlphaNumeric(max);

        return $"{propertyName[..(max - suffixLength - 1)]}_{faker.Random.AlphaNumeric(suffixLength)}";
    }

    public static decimal GenerateDecimal(this Bogus.Faker faker, int? precision, int? scale)
    {
        // No precision configured: keep the previous behaviour.
        if (precision is null)
            return Math.Round((decimal)faker.Random.Double() * 1000, 2);

        var effectiveScale = Math.Min(scale ?? 0, precision.Value);
        var integerDigits = Math.Min(precision.Value - effectiveScale, 3); // keep values modest
        var max = integerDigits == 0 ? 0.9m : (decimal)Math.Pow(10, integerDigits) - 1;
        return Math.Round(faker.Random.Decimal(0, max), effectiveScale);
    }
}