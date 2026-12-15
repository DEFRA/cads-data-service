using Bogus;
using Cads.Cds.SystemAdmin.Application.Generation.ContentGenerators;
using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Extensions;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Models;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Rules;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation;

public class ContentGenerator<T>(
    DbContext dbContext,
    RuleBuilder<T>? rulesBuilder = null,
    Func<CreateGenerationRequestDto, T, GenerationRowContext, T>? transform = null,
    IEnumerable<ColumnDefinition>? columnDefinitions = null)
    : IContentGenerator
    where T : class, new()
{
    private readonly IReadOnlyList<ColumnDefinition> _columnDefinitions = ResolveColumnDefinitions(columnDefinitions);

    protected RuleBuilder<T>? OverrideRulesBuilder { get; set; } = rulesBuilder;

    // hook for per-item bulk transform: (entity, businessKey) => modifiedEntity
    protected Func<CreateGenerationRequestDto, T, GenerationRowContext, T>? Transform { get; set; } = transform;

    private static ColumnDefinition[] ResolveColumnDefinitions(IEnumerable<ColumnDefinition>? columnDefinitions)
    {
        if (columnDefinitions != null)
            return [.. columnDefinitions];

        return [.. typeof(T)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.CanRead)
            .Select((property, order) => new ColumnDefinition(property.Name, order: order))];
    }

    private void ApplyDefaultRules(Faker<T> faker, HashSet<string> hiddenProperties)
    {
        var entityType = dbContext.Model.FindEntityType(typeof(T));

        foreach (var property in typeof(T)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(x => x.CanWrite && !hiddenProperties.Contains(x.Name)))
        {
            var entityTypeProperty = entityType?.FindProperty(property.Name);
            var tableName = entityType?.GetTableName();
            faker.RuleFor(property.Name, f => f.GenerateDefaultValue(property.Name, property.PropertyType, entityTypeProperty, tableName));
        }
    }

    private static void ApplyOverrideRules(Faker<T> faker, RuleBuilder<T>? rulesBuilder, HashSet<string> hiddenProperties)
    {
        if (rulesBuilder == null)
            return;

        foreach (var rule in rulesBuilder.Rules.Where(x => !hiddenProperties.Contains(x.Key)))
        {
            faker.RuleFor(rule.Key, f => rule.Value(f));
        }
    }

    protected Faker<T> CreateFaker(int seed)
    {
        var faker = new Faker<T>();
        var hiddenProperties = _columnDefinitions
            .Where(x => !x.IsVisible)
            .Select(x => x.PropertyName)
            .ToHashSet(StringComparer.Ordinal);
        ApplyDefaultRules(faker, hiddenProperties);
        ApplyOverrideRules(faker, OverrideRulesBuilder, hiddenProperties);
        faker.UseSeed(seed);
        return faker;
    }

    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Generate(CreateGenerationRequestDto request, GenerationContext context, int seed)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var keys = request.BusinessKeys?.ToArray()
            ?? throw new ArgumentException("Business keys are required.", nameof(request));

        if (keys.Length != context.Rows.Count)
        {
            throw new ArgumentException(
                $"The number of row contexts {{context.Rows.Count}} must match the number of business keys {{keys.Length}}.");
        }

        var faker = CreateFaker(seed);

        return [.. keys.Select((key, index) =>
        {
            var rowContext = context.Rows[index];

            if (rowContext.BusinessKey != key)
            {
                throw new ArgumentException(
                    $"Row context business key {{rowContext.BusinessKey}} at index {{index}} does not match the request key {{key}}.");
            }

            var entity = faker.Generate();

            if (Transform != null)
                entity = Transform(request, entity, rowContext);

            ConformToModel(entity);
            return entity.ToDictionary(dbContext, _columnDefinitions);
        })];
    }

    /// <summary>
    /// Final guard applied after overrides and the transform: makes sure values still fit the
    /// column facets configured in EF Core (max length, decimal precision/scale).
    /// </summary>
    private void ConformToModel(T entity)
    {
        var entityType = dbContext.Model.FindEntityType(typeof(T));
        if (entityType is null)
            return;

        foreach (var property in entityType.GetProperties())
        {
            if (property.PropertyInfo is not { CanWrite: true } info)
                continue;

            var value = info.GetValue(entity);
            switch (value)
            {
                case string text when property.GetMaxLength() is { } max && text.Length > max:
                    info.SetValue(entity, text[..max]);
                    break;
                case decimal number when property.GetPrecision() is { } precision:
                    var scale = Math.Min(property.GetScale() ?? 0, precision);
                    var rounded = Math.Round(number, scale);
                    var limit = (decimal)Math.Pow(10, precision - scale);
                    if (Math.Abs(rounded) >= limit)
                        rounded = Math.Sign(rounded) * (limit - (decimal)Math.Pow(10, -scale));
                    info.SetValue(entity, rounded);
                    break;
            }
        }
    }
}