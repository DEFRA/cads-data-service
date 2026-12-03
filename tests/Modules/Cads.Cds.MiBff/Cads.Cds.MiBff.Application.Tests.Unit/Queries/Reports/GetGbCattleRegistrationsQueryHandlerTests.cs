using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using FluentAssertions;
using Moq;
using System.Text.Json;

namespace Cads.Cds.MiBff.Application.Tests.Unit.Queries.Reports;

public class GetGbCattleRegistrationsQueryHandlerTests
{
    private readonly Mock<IMiBirthSummaryRepository> _repositoryMock = new();

    private GetGbCattleRegistrationsQueryHandler CreateSut() => new(_repositoryMock.Object);

    [Theory]
    [InlineData(2024, 2, 2024, 3)]
    [InlineData(2024, 12, 2025, 1)]
    public async Task Handle_QueriesRepositoryForRequestedMonth(int year, int month, int nextYear, int nextMonth)
    {
        _repositoryMock
            .Setup(r => r.GetBirthSummaryAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateSut().Handle(
            new GetGbCattleRegistrationsQuery(GetGbCattleRegistrationsQuery.ExpectedKey, year, month), TestContext.Current.CancellationToken);
        await using var stream = result.Stream;

        _repositoryMock.Verify(r => r.GetBirthSummaryAsync(
            new DateOnly(year, month, 1), new DateOnly(nextYear, nextMonth, 1), TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task Handle_ReturnsJsonStreamOfResults()
    {
        MiBirthSummary[] data =
        [
            new() { BirthYear = 2024, BirthMonth = "January", Country = "England", GovRegion = "North", County = "Cumbria", BreedType = "Beef", Breed = "Angus", Sex = "Male", ApplicationType = "Online", NumberOfBirths = 12 },
            new() { BirthYear = 2024, BirthMonth = "January", Country = "Wales", County = null, NumberOfBirths = 3 }
        ];
        _repositoryMock
            .Setup(r => r.GetBirthSummaryAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(data);

        var result = await CreateSut().Handle(
            new GetGbCattleRegistrationsQuery(GetGbCattleRegistrationsQuery.ExpectedKey, 2024, 1), TestContext.Current.CancellationToken);
        await using var stream = result.Stream;

        result.ContentType.Should().Be("application/json");
        result.FileName.Should().StartWith("gb_cattle_registrations_").And.EndWith(".json");
        stream.Position.Should().Be(0);

        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken);
        document.RootElement[0].GetProperty("numberOfBirths").GetInt64().Should().Be(12);
        document.RootElement[1].GetProperty("county").ValueKind.Should().Be(JsonValueKind.Null);

        stream.Position = 0;
        var rows = await JsonSerializer.DeserializeAsync<MiBirthSummary[]>(stream, JsonSerializerOptions.Web, TestContext.Current.CancellationToken);
        rows.Should().BeEquivalentTo(data, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Handle_WithNoResults_ReturnsEmptyJsonArray()
    {
        _repositoryMock
            .Setup(r => r.GetBirthSummaryAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateSut().Handle(
            new GetGbCattleRegistrationsQuery(GetGbCattleRegistrationsQuery.ExpectedKey, 2000, 1), TestContext.Current.CancellationToken);
        using var reader = new StreamReader(result.Stream);

        (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).Should().Be("[]");
    }
}