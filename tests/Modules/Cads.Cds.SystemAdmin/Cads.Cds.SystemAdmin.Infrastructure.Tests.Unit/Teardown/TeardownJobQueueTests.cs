using Cads.Cds.SystemAdmin.Infrastructure.Teardown.Channels;
using FluentAssertions;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Teardown;

public class TeardownJobQueueTests
{
    [Fact]
    public void GivenEmptyQueue_WhenTryEnqueue_ShouldReturnTrue()
    {
        var sut = new TeardownJobQueue();

        sut.TryEnqueue("gk").Should().BeTrue();
    }

    [Fact]
    public async Task GivenJobsQueued_WhenRead_ShouldReturnGroupKeysInOrder()
    {
        var sut = new TeardownJobQueue();
        sut.TryEnqueue("first");
        sut.TryEnqueue("second");

        var groupKeys = new List<string>();
        await foreach (var job in sut.ReadAllAsync(TestContext.Current.CancellationToken))
        {
            groupKeys.Add(job.GroupKey);
            if (groupKeys.Count == 2) break;
        }

        groupKeys.Should().Equal("first", "second");
    }

    [Fact]
    public void GivenFullQueue_WhenTryEnqueue_ShouldReturnFalse()
    {
        var sut = new TeardownJobQueue();
        for (var i = 0; i < TeardownJobQueue.Capacity; i++)
        {
            sut.TryEnqueue($"gk-{i}").Should().BeTrue();
        }

        sut.TryEnqueue("one-too-many").Should().BeFalse();
    }
}