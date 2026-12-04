using Cads.Cds.BuildingBlocks.Infrastructure.Database.Abstractions;
using Cads.Cds.BuildingBlocks.Infrastructure.Database.Factories;
using Cads.Cds.BuildingBlocks.Testing.Support.TestFixtures.Containers;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Utils;
using FluentAssertions;
using Moq;
using Npgsql;

namespace Cads.Cds.SystemAdmin.Tests.Integration.Generation;

[Collection("SystemAdminIntegration"), Trait("Dependence", "testcontainers")]
public class BusinessKeysAllocatorIntegrationTests(ApiContainerFixture apiContainerFixture)
{
    [Fact]
    public async Task AllocateAsync_WhenAllocatingMultipleBatches_ReturnsDistinctIncreasingSequenceKeys()
    {
        using var dataSource = NpgsqlDataSource.Create(apiContainerFixture.PostgresFixture.HostConnectionString);
        var factory = new Mock<IPostgresDataSourceFactory>();
        factory
            .Setup(x => x.CreateDataSource(PostgresDataSourceFactory.DefaultConnectionIdentifier))
            .Returns(dataSource);
        var sut = new BusinessKeysAllocator(factory.Object);

        var firstAllocation = await sut.AllocateAsync(3, TestContext.Current.CancellationToken);
        var secondAllocation = await sut.AllocateAsync(2, TestContext.Current.CancellationToken);

        firstAllocation.Should().HaveCount(3);
        firstAllocation.Should().OnlyHaveUniqueItems();
        firstAllocation.Should().BeInAscendingOrder();
        secondAllocation.Should().HaveCount(2);
        secondAllocation.Should().OnlyHaveUniqueItems();
        secondAllocation.Should().BeInAscendingOrder();
        secondAllocation.Min().Should().BeGreaterThan(firstAllocation.Max());
        factory.Verify(
            x => x.CreateDataSource(PostgresDataSourceFactory.DefaultConnectionIdentifier),
            Times.Exactly(2));
    }
}
