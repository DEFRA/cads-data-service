using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using FluentAssertions;
using Moq;
using System.Text.Json;

namespace Cads.Cds.MiBff.Application.Tests.Unit.Queries.Reports;

public class GetGbCattleImportsQueryHandlerTests
{
    private readonly Mock<IMiImportSummaryRepository> _repositoryMock = new();

    private GetGbCattleImportsQueryHandler CreateSut() => new(_repositoryMock.Object);

    [Fact]
    public async Task Handle_QueriesRepositoryForRequestedDateRange()
    {
        _repositoryMock
            .Setup(r => r.GetImportSummaryAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateSut().Handle(
            new GetGbCattleImportsQuery(GetGbCattleImportsQuery.ExpectedKey, new DateOnly(2024, 2, 15), new DateOnly(2025, 3, 10)), TestContext.Current.CancellationToken);
        await using var stream = result.Stream;

        _repositoryMock.Verify(r => r.GetImportSummaryAsync(
            new DateOnly(2024, 2, 15), new DateOnly(2025, 3, 10), TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task Handle_ReturnsJsonStreamOfResults()
    {
        MiImportSummary[] data =
        [
            new() { MonthYear = new DateTime(2024, 1, 1), Country = "England", AgeAtImport = 2, AgeBand = "2 to 3", BreedType = "Beef", Sex = "Male", NumberOfImports = 12 },
            new() { MonthYear = new DateTime(2024, 2, 1), Country = "Wales", Sex = null, NumberOfImports = 3 }
        ];
        _repositoryMock
            .Setup(r => r.GetImportSummaryAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(data);

        var result = await CreateSut().Handle(
            new GetGbCattleImportsQuery(GetGbCattleImportsQuery.ExpectedKey, new DateOnly(2024, 1, 1), new DateOnly(2024, 3, 1)), TestContext.Current.CancellationToken);
        await using var stream = result.Stream;

        result.ContentType.Should().Be("application/json");
        result.FileName.Should().StartWith("gb_cattle_imports_").And.EndWith(".json");
        stream.Position.Should().Be(0);

        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken);
        document.RootElement[0].GetProperty("numberOfImports").GetInt64().Should().Be(12);
        document.RootElement[1].GetProperty("sex").ValueKind.Should().Be(JsonValueKind.Null);

        stream.Position = 0;
        var rows = await JsonSerializer.DeserializeAsync<MiImportSummary[]>(stream, JsonSerializerOptions.Web, TestContext.Current.CancellationToken);
        rows.Should().BeEquivalentTo(data, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Handle_WithNoResults_ReturnsEmptyJsonArray()
    {
        _repositoryMock
            .Setup(r => r.GetImportSummaryAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateSut().Handle(
            new GetGbCattleImportsQuery(GetGbCattleImportsQuery.ExpectedKey, new DateOnly(2000, 1, 1), new DateOnly(2001, 1, 1)), TestContext.Current.CancellationToken);
        using var reader = new StreamReader(result.Stream);

        (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).Should().Be("[]");
    }
}