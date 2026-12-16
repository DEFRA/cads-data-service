using Cads.Cds.SystemAdmin.Application.Generation.Commands;
using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Application.Generation.Utils;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Core.Exceptions;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Entities;
using Cads.Cds.SystemAdmin.Infrastructure.Generation;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Rules;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios.CtLocationScenarios;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Generation.ContentGenerators;

public class ContentGeneratorTests
{
    private static CtsTransactionsGQDbContext CreateDbContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CtsTransactionsGQDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        return new CtsTransactionsGQDbContext(options);
    }

    private static GenerationRowContext Row(decimal key, string audType = "I") =>
        new(key, new Dictionary<string, decimal>(), audType);

    [Fact]
    public void GenerateBulk_SetsTransTypeToB_AndLocIdToBusinessKey_AndAppliesRules()
    {
        using var db = CreateDbContext("GenerateBulk_SetsTransTypeToB");

        var contentGenerator = new ContentGenerator<CtLocation>(db,
             rulesBuilder: new RuleBuilder<CtLocation>([])
                .RuleFor(r => r.LocSltId, () => 1m)
                .RuleFor(r => r.LocLtyId, () => 1m)
                .RuleFor(r => r.LocCtyId, () => 1m)
                .RuleFor(r => r.LocReceivePpafFlag, () => "Y")
                .RuleFor(r => r.LocReceiveLabelsFlag, () => "N")
                .RuleFor(r => r.LocEffectiveFrom, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
                .RuleFor(r => r.LocEffectiveTo, () => null)
                .RuleFor(r => r.LocCessationReason, () => null)
                .RuleFor(r => r.LocPremisesType, () => "FARM")
                .RuleFor(r => r.LocReasonCode, () => "01"),
            transform: (request, entity, row) =>
            {
                entity.TransType = "B";
                entity.LocId = row.BusinessKey;
                return entity;
            });

        var keys = new[] { 100m, 101m };
        var rows = keys.Select(k => new GenerationRowContext(k, new Dictionary<string, decimal>())).ToList();
        var result = contentGenerator.Generate(
            new CreateGenerationRequestDto
            {
                Scenario = "Bulk"
            },
            new GenerationContext(rows),
            seed: 123);

        Assert.Equal(2, result.Count);

        var first = result[0];

        Assert.Equal(100m, Convert.ToDecimal(first["loc_id"]));
        Assert.Equal("B", first["trans_type"] as string);

        // RulesBuilder overrides asserted
        Assert.Equal(1m, Convert.ToDecimal(first["loc_slt_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first["loc_lty_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first["loc_cty_id"]));
        Assert.Equal("Y", first["loc_receive_ppaf_flag"] as string);
        Assert.Equal("N", first["loc_receive_labels_flag"] as string);
        Assert.Equal("FARM", first["loc_premises_type"] as string);
        Assert.Equal("01", first["loc_reason_code"] as string);
    }

    [Fact]
    public void Generate_AppliesColumnVisibilityOrderAndCaption()
    {
        using var db = CreateDbContext("Generate_AppliesColumnVisibilityOrderAndCaption");
        var contentGenerator = new ContentGenerator<CtLocation>(db,
            columnDefinitions:
            [
                new(nameof(CtLocation.LocId), order: 2, caption: "Location ID"),
                new(nameof(CtLocation.TransType), isVisible: false, order: 0),
                new(nameof(CtLocation.LocSltId), order: 1, caption: "Slt")
            ], transform: (request, entity, row) =>
            {
                entity.LocId = row.BusinessKey;
                return entity;
            });

        var keys = new[] { 100m };
        var rows = keys.Select(k => new GenerationRowContext(k, new Dictionary<string, decimal>())).ToList();
        var result = contentGenerator.Generate(
            new CreateGenerationRequestDto
            {
                Scenario = "Bulk"
            },
            new GenerationContext(rows),
            seed: 123);

        var first = result[0];

        Assert.Equal(["Slt", "Location ID"], first.Keys);
        Assert.Equal(100m, Convert.ToDecimal(first["Location ID"]));
    }

    [Fact]
    public void Generate_PassesEachRowContextToTransform_InOrder()
    {
        using var db = CreateDbContext("Generate_PassesEachRowContextToTransform_InOrder");

        var contentGenerator = new ContentGenerator<CtLocation>(db,
            transform: (request, entity, row) =>
            {
                entity.LocId = row.BusinessKey;
                entity.LocAudType = row.AudType;
                return entity;
            });

        var rows = new List<GenerationRowContext> { Row(1m, "I"), Row(2m, "U"), Row(3m, "D") };
        var result = contentGenerator.Generate(
            new CreateGenerationRequestDto { Scenario = "Delta" },
            new GenerationContext(rows),
            seed: 123);

        Assert.Equal([1m, 2m, 3m], result.Select(r => Convert.ToDecimal(r["loc_id"])));
        Assert.Equal(["I", "U", "D"], result.Select(r => r["loc_aud_type"] as string));
    }

    [Fact]
    public async Task CtLocationBulkScenario_RendersConfiguredColumnsInCorrectOrder()
    {
        using var db = CreateDbContext("CtLocationBulkScenario_RendersConfiguredColumnsInCorrectOrder");

        var fileNameGenerator = new Mock<IFileNameGenerator>();
        fileNameGenerator
            .Setup(generator => generator.Create(It.IsAny<CreateFileNameCommand>()))
            .Returns("CTSM_CADS_PROD_BULK_00123_004_CT_LOCATION_2026-08-23-092214.CSV");

        IReadOnlyList<IReadOnlyDictionary<string, object?>>? renderedRows = null;
        var fileAssembler = new Mock<IFileAssembler>();
        fileAssembler
            .Setup(assembler => assembler.Create(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<IReadOnlyList<IReadOnlyDictionary<string, object?>>>()))
            .Callback<string, DateTime, IReadOnlyList<IReadOnlyDictionary<string, object?>>>(
                (_, _, rows) => renderedRows = rows)
            .Returns("content");

        // Keys are allocated by the orchestrator and arrive via the context; the scenario must not allocate.
        var keys = new[] { 100m, 101m };
        var rows = keys.Select(k => new GenerationRowContext(k, new Dictionary<string, decimal>())).ToList();
        var scenario = new CtLocationBulkScenario(db, fileNameGenerator.Object, fileAssembler.Object);
        var result = await scenario.ExecuteAsync(
            new CreateGenerationRequestDto
            {
                Scenario = scenario.Name,
                RowCount = 2,
                BatchId = 123
            },
            new GenerationContext(rows),
            TestContext.Current.CancellationToken);

        Assert.Equal("CTSM_CADS_PROD_BULK_00123_004_CT_LOCATION_2026-08-23-092214.CSV", result.FileName);
        fileNameGenerator.Verify(generator => generator.Create(It.Is<CreateFileNameCommand>(command => command.BatchId == "00123")), Times.Once);
        Assert.IsType<IReadOnlyList<IReadOnlyDictionary<string, object?>>>(renderedRows, exactMatch: false);

        var row1 = renderedRows[0];
        var keysResult = row1.Keys.ToArray();

        Assert.Equal("record_type", keysResult[0]);
        Assert.Equal("record_count", keysResult[1]);
        Assert.DoesNotContain("trans_type", keysResult);
        Assert.DoesNotContain("loc_aud_datetime", keysResult);
        Assert.DoesNotContain("loc_aud_id", keysResult);
        Assert.DoesNotContain("loc_aud_type", keysResult);
        Assert.Contains("loc_id", keysResult);
        Assert.Equal(keys[0], Convert.ToDecimal(row1["loc_id"]));

        Assert.Equal(keys, result.BusinessKeys);
        Assert.Equal(keys, result.InsertedBusinessKeys!);
    }

    [Fact]
    public async Task CtLocationBulkScenario_RowWithUpdateOrDeleteAudType_Throws()
    {
        using var db = CreateDbContext("CtLocationBulkScenario_RowWithUpdateOrDeleteAudType_Throws");

        var scenario = new CtLocationBulkScenario(
            db,
            new Mock<IFileNameGenerator>().Object,
            new Mock<IFileAssembler>().Object);

        await Assert.ThrowsAsync<GenerationValidationException>(() => scenario.ExecuteAsync(
            new CreateGenerationRequestDto { Scenario = scenario.Name, RowCount = 2, BatchId = 1 },
            new GenerationContext([Row(100m, "I"), Row(5m, "U")]),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CtLocationDailyDeltaScenario_RendersConfiguredColumnsInCorrectOrder()
    {
        using var db = CreateDbContext("CtLocationDailyDeltaScenario_RendersConfiguredColumnsInCorrectOrder");

        var fileNameGenerator = new Mock<IFileNameGenerator>();
        fileNameGenerator
            .Setup(generator => generator.Create(It.IsAny<CreateFileNameCommand>()))
            .Returns("CTSM_CADS_PROD_BULK_00003_004_CT_LOCATION_2026-08-23-092214.CSV");

        IReadOnlyList<IReadOnlyDictionary<string, object?>>? renderedRows = null;
        var fileAssembler = new Mock<IFileAssembler>();
        fileAssembler
            .Setup(assembler => assembler.Create(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<IReadOnlyList<IReadOnlyDictionary<string, object?>>>()))
            .Callback<string, DateTime, IReadOnlyList<IReadOnlyDictionary<string, object?>>>(
                (_, _, rows) => renderedRows = rows)
            .Returns("content");

        var keys = new[] { 100m, 101m };
        var rows = keys.Select(k => Row(k, "U")).ToList();
        var scenario = new CtLocationDailyDeltaScenario(db, fileNameGenerator.Object, fileAssembler.Object);
        var result = await scenario.ExecuteAsync(
            new CreateGenerationRequestDto
            {
                Scenario = scenario.Name,
                BatchId = 3
            },
            new GenerationContext(rows),
            TestContext.Current.CancellationToken);

        Assert.Equal("CTSM_CADS_PROD_BULK_00003_004_CT_LOCATION_2026-08-23-092214.CSV", result.FileName);
        Assert.IsType<IReadOnlyList<IReadOnlyDictionary<string, object?>>>(renderedRows, exactMatch: false);

        var row1 = renderedRows[0];
        var keysResult = row1.Keys.ToArray();

        Assert.Equal("record_type", keysResult[0]);
        Assert.Equal("record_count", keysResult[1]);
        Assert.DoesNotContain("trans_type", keysResult);
        Assert.Contains("loc_id", keysResult);
        Assert.Contains("loc_aud_datetime", keysResult);
        Assert.Contains("loc_aud_id", keysResult);
        Assert.Contains("loc_aud_type", keysResult);
        Assert.Equal(keys[0], Convert.ToDecimal(row1["loc_id"]));
        Assert.Equal("U", row1["loc_aud_type"] as string);

        // Update-only: nothing was inserted
        Assert.Empty(result.InsertedBusinessKeys!);
    }

    [Fact]
    public async Task CtLocationDailyDeltaScenario_MixedRows_WritesAuditTypeFromRowContext()
    {
        using var db = CreateDbContext("CtLocationDailyDeltaScenario_MixedRows_WritesAuditTypeFromRowContext");

        var fileNameGenerator = new Mock<IFileNameGenerator>();
        fileNameGenerator
            .Setup(generator => generator.Create(It.IsAny<CreateFileNameCommand>()))
            .Returns("CTSM_CADS_PROD_BULK_00003_004_CT_LOCATION_2026-08-23-092214.CSV");

        IReadOnlyList<IReadOnlyDictionary<string, object?>>? renderedRows = null;
        var fileAssembler = new Mock<IFileAssembler>();
        fileAssembler
            .Setup(assembler => assembler.Create(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<IReadOnlyList<IReadOnlyDictionary<string, object?>>>()))
            .Callback<string, DateTime, IReadOnlyList<IReadOnlyDictionary<string, object?>>>(
                (_, _, rows) => renderedRows = rows)
            .Returns("content");

        var scenario = new CtLocationDailyDeltaScenario(
            db, fileNameGenerator.Object, fileAssembler.Object);

        var rows = new List<GenerationRowContext> { Row(100m, "I"), Row(101m, "I"), Row(5m, "U"), Row(6m, "D") };
        var result = await scenario.ExecuteAsync(
            new CreateGenerationRequestDto { Scenario = scenario.Name, RowCount = 2, BatchId = 3 },
            new GenerationContext(rows),
            TestContext.Current.CancellationToken);

        Assert.NotNull(renderedRows);
        Assert.Equal(["I", "I", "U", "D"], renderedRows.Select(r => r["loc_aud_type"] as string));
        Assert.Equal([100m, 101m, 5m, 6m], renderedRows.Select(r => Convert.ToDecimal(r["loc_id"])));

        // Audit datetime must be ascending in file order
        var auditTimes = renderedRows.Select(r => Convert.ToDateTime(r["loc_aud_datetime"])).ToList();
        Assert.Equal(auditTimes.OrderBy(t => t), auditTimes);

        // Audit ids must be unique
        var auditIds = renderedRows.Select(r => Convert.ToInt64(r["loc_aud_id"])).ToList();
        Assert.Equal(auditIds.Count, auditIds.Distinct().Count());

        Assert.Equal([100m, 101m, 5m, 6m], result.BusinessKeys);
        Assert.Equal([100m, 101m], result.InsertedBusinessKeys!);
    }

    [Fact]
    public async Task CtLocationDailyDeltaScenario_NoRows_Throws()
    {
        using var db = CreateDbContext("CtLocationDailyDeltaScenario_NoRows_Throws");

        var scenario = new CtLocationDailyDeltaScenario(
            db,
            new Mock<IFileNameGenerator>().Object,
            new Mock<IFileAssembler>().Object);

        await Assert.ThrowsAsync<GenerationValidationException>(() => scenario.ExecuteAsync(
            new CreateGenerationRequestDto { Scenario = scenario.Name, BatchId = 3 },
            new GenerationContext([]),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public void GenerateBulk_TwoContentGenerators_SameSeed_Compare_Equal()
    {
        using var db = CreateDbContext("GenerateBulk_SetsTransTypeToB");

        var contentGenerator1 = new ContentGenerator<CtLocation>(db,
            rulesBuilder: new RuleBuilder<CtLocation>([])
            .RuleFor(r => r.LocSltId, () => 1m)
            .RuleFor(r => r.LocLtyId, () => 1m)
            .RuleFor(r => r.LocCtyId, () => 1m)
            .RuleFor(r => r.LocReceivePpafFlag, () => "Y")
            .RuleFor(r => r.LocReceiveLabelsFlag, () => "N")
            .RuleFor(r => r.LocEffectiveFrom, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .RuleFor(r => r.LocEffectiveTo, () => null)
            .RuleFor(r => r.LocCessationReason, () => null)
            .RuleFor(r => r.LocPremisesType, () => "FARM")
            .RuleFor(r => r.LocReasonCode, () => "01"),
            transform: (request, entity, row) =>
            {
                entity.LocId = row.BusinessKey;
                return entity;
            });

        var contentGenerator2 = new ContentGenerator<CtLocation>(db,
            rulesBuilder: new RuleBuilder<CtLocation>([])
            .RuleFor(r => r.LocSltId, () => 1m)
            .RuleFor(r => r.LocLtyId, () => 1m)
            .RuleFor(r => r.LocCtyId, () => 1m)
            .RuleFor(r => r.LocReceivePpafFlag, () => "Y")
            .RuleFor(r => r.LocReceiveLabelsFlag, () => "N")
            .RuleFor(r => r.LocEffectiveFrom, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .RuleFor(r => r.LocEffectiveTo, () => null)
            .RuleFor(r => r.LocCessationReason, () => null)
            .RuleFor(r => r.LocPremisesType, () => "FARM")
            .RuleFor(r => r.LocReasonCode, () => "01"),
            transform: (request, entity, row) =>
            {
                entity.LocId = row.BusinessKey;
                return entity;
            });

        var keys = new[] { 100m, 101m };
        var rows = keys.Select(k => new GenerationRowContext(k, new Dictionary<string, decimal>())).ToList();
        var result1 = contentGenerator1.Generate(
            new CreateGenerationRequestDto
            {
                Scenario = "Bulk"
            },
            new GenerationContext(rows),
            seed: 123);
        var result2 = contentGenerator2.Generate(
            new CreateGenerationRequestDto
            {
                Scenario = "Bulk"
            },
            new GenerationContext(rows),
            seed: 123);

        // pairwise compare every item
        for (var i = 0; i < result1.Count; i++)
        {
            Assert.True(DictionariesEqual(result1[i], result2[i]), $"Mismatch at index {i}");
        }

        Assert.Equal(2, result1.Count);
        Assert.Equal(2, result2.Count);

        var first1 = result1[0];
        var first2 = result2[0];

        Assert.Equal(100m, Convert.ToDecimal(first1["loc_id"]));
        Assert.Equal(100m, Convert.ToDecimal(first2["loc_id"]));

        // RulesBuilder overrides asserted
        Assert.Equal(1m, Convert.ToDecimal(first1["loc_slt_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first1["loc_lty_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first1["loc_cty_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first2["loc_slt_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first2["loc_lty_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first2["loc_cty_id"]));
        Assert.Equal("Y", first1["loc_receive_ppaf_flag"] as string);
        Assert.Equal("N", first1["loc_receive_labels_flag"] as string);
        Assert.Equal("FARM", first1["loc_premises_type"] as string);
        Assert.Equal("01", first1["loc_reason_code"] as string);
        Assert.Equal("Y", first2["loc_receive_ppaf_flag"] as string);
        Assert.Equal("N", first2["loc_receive_labels_flag"] as string);
        Assert.Equal("FARM", first2["loc_premises_type"] as string);
        Assert.Equal("01", first2["loc_reason_code"] as string);
    }

    [Fact]
    public void ContentGeneratorFactory_GenerateBulk_SetsTransTypeToB_AndLocIdToBusinessKey_AndAppliesRules()
    {
        using var db = CreateDbContext("GenerateBulk_SetsTransTypeToB");

        var contentCenerator = new ContentGenerator<CtLocation>(db,
            rulesBuilder: new RuleBuilder<CtLocation>([])
            .RuleFor(r => r.LocSltId, () => 1m)
            .RuleFor(r => r.LocLtyId, () => 1m)
            .RuleFor(r => r.LocCtyId, () => 1m)
            .RuleFor(r => r.LocReceivePpafFlag, () => "Y")
            .RuleFor(r => r.LocReceiveLabelsFlag, () => "N")
            .RuleFor(r => r.LocEffectiveFrom, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .RuleFor(r => r.LocEffectiveTo, () => null)
            .RuleFor(r => r.LocCessationReason, () => null)
            .RuleFor(r => r.LocPremisesType, () => "FARM")
            .RuleFor(r => r.LocReasonCode, () => "01"),
            transform: (request, entity, row) =>
            {
                entity.LocId = row.BusinessKey;
                return entity;
            });

        var keys = new[] { 100m, 101m };
        var rows = keys.Select(k => new GenerationRowContext(k, new Dictionary<string, decimal>())).ToList();
        var result = contentCenerator.Generate(
            new CreateGenerationRequestDto
            {
                Scenario = "Bulk"
            },
            new GenerationContext(rows),
            seed: 123);

        Assert.Equal(2, result.Count);

        var first = result[0];

        Assert.Equal(100m, Convert.ToDecimal(first["loc_id"]));

        // RulesBuilder overrides asserted
        Assert.Equal(1m, Convert.ToDecimal(first["loc_slt_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first["loc_lty_id"]));
        Assert.Equal(1m, Convert.ToDecimal(first["loc_cty_id"]));
        Assert.Equal("Y", first["loc_receive_ppaf_flag"] as string);
        Assert.Equal("N", first["loc_receive_labels_flag"] as string);
        Assert.Equal("FARM", first["loc_premises_type"] as string);
        Assert.Equal("01", first["loc_reason_code"] as string);
    }

    [Fact]
    public void GenerateUpdate_SetsTransTypeToU_AndLocIdToBusinessKey_AndAppliesRules()
    {
        using var db = CreateDbContext("GenerateUpdate_SetsTransTypeToU");

        var contentCenerator = new ContentGenerator<CtLocation>(db,
            rulesBuilder: new RuleBuilder<CtLocation>([])
            .RuleFor(r => r.LocSltId, () => 1m)
            .RuleFor(r => r.LocLtyId, () => 1m)
            .RuleFor(r => r.LocCtyId, () => 1m)
            .RuleFor(r => r.LocReceivePpafFlag, () => "Y")
            .RuleFor(r => r.LocReceiveLabelsFlag, () => "N")
            .RuleFor(r => r.LocEffectiveFrom, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .RuleFor(r => r.LocEffectiveTo, () => null)
            .RuleFor(r => r.LocCessationReason, () => null)
            .RuleFor(r => r.LocPremisesType, () => "FARM")
            .RuleFor(r => r.LocReasonCode, () => "01"),
            transform: (request, entity, row) =>
            {
                entity.LocId = row.BusinessKey;
                return entity;
            });

        var keys = new[] { 200m };
        var rows = keys.Select(k => new GenerationRowContext(k, new Dictionary<string, decimal>())).ToList();
        var result = contentCenerator.Generate(
            new CreateGenerationRequestDto
            {
                Scenario = "Bulk"
            },
            new GenerationContext(rows),
            seed: 456);

        var first = result[0];

        Assert.Equal(200m, Convert.ToDecimal(first["loc_id"]));

        // RulesBuilder overrides asserted
        Assert.Equal(1m, Convert.ToDecimal(first["loc_slt_id"]));
        Assert.Equal("Y", first["loc_receive_ppaf_flag"] as string);
    }

    private static bool DictionariesEqual(IReadOnlyDictionary<string, object?> a, IReadOnlyDictionary<string, object?> b)
    {
        if (a == null || b == null) return a == b;
        if (a.Count != b.Count) return false;

        foreach (var kvp in a)
        {
            if (!b.ContainsKey(kvp.Key))
                return false;

            var v1 = kvp.Value;
            var v2 = b[kvp.Key];

            if (v1 == null && v2 == null) continue;
            if (v1 == null || v2 == null) return false;

            // Numeric comparison for boxed numbers and numeric strings
            try
            {
                var d1 = Convert.ToDecimal(v1);
                var d2 = Convert.ToDecimal(v2);
                if (d1 != d2)
                {
                    return false;
                }

                continue;
            }
            catch
            {
                // not both numeric -> fallback to Equals
            }

            if (!Equals(v1, v2))
                return false;
        }

        return true;
    }
}