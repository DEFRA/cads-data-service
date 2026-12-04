using Cads.Cds.BuildingBlocks.Infrastructure.Database.Abstractions;
using Cads.Cds.BuildingBlocks.Infrastructure.Database.Factories;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Utils;
using FluentAssertions;
using Moq;
using Npgsql;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Generation.Utils;

public class BusinessKeysAllocatorTests
{
    private const string UnreachableConnectionString =
        "Host=127.0.0.1;Port=1;Username=test;Password=test;Timeout=2;Command Timeout=2";

    [Fact]
    public async Task AllocateAsync_WhenRowCountIsZero_ReturnsNoKeysWithoutOpeningConnection()
    {
        var factory = new Mock<IPostgresDataSourceFactory>();
        var sut = new BusinessKeysAllocator(factory.Object);

        var result = await sut.AllocateAsync( 0, TestContext.Current.CancellationToken);

        result.Should().BeEmpty();
        factory.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AllocateAsync_WhenRowCountIsNegative_ThrowsArgumentOutOfRangeException()
    {
        var factory = new Mock<IPostgresDataSourceFactory>();
        var sut = new BusinessKeysAllocator(factory.Object);

        var act = () => sut.AllocateAsync( -1, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        factory.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AllocateAsync_UsesDefaultWritableConnection()
    {
        var dataSource = NpgsqlDataSource.Create(UnreachableConnectionString);
        await using var _ = dataSource;

        var factory = new Mock<IPostgresDataSourceFactory>();
        factory
            .Setup(x => x.CreateDataSource(PostgresDataSourceFactory.DefaultConnectionIdentifier))
            .Returns(dataSource);

        var sut = new BusinessKeysAllocator(factory.Object);
        var act = () => sut.AllocateAsync( 2, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<NpgsqlException>();
        factory.Verify(x => x.CreateDataSource(PostgresDataSourceFactory.DefaultConnectionIdentifier), Times.Once);
    }

    [Fact]
    public async Task AllocateAsync_WhenCancellationIsRequested_DoesNotOpenConnection()
    {
        var factory = new Mock<IPostgresDataSourceFactory>();
        var sut = new BusinessKeysAllocator(factory.Object);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => sut.AllocateAsync( 1, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        factory.VerifyNoOtherCalls();
    }
}
