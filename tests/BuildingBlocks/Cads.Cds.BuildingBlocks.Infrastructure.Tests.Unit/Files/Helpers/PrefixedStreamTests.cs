using Cads.Cds.BuildingBlocks.Infrastructure.Files.Helpers;
using FluentAssertions;
using System.Text;

namespace Cads.Cds.BuildingBlocks.Infrastructure.Tests.Unit.Files.Helpers;

public class PrefixedStreamTests
{
    private static readonly byte[] Prefix = "ab"u8.ToArray();

    [Fact]
    public async Task ReadAsync_ShouldReturnPrefixBeforeInnerContent()
    {
        await using var stream = new PrefixedStream(Prefix, new MemoryStream("cd"u8.ToArray()));
        using var output = new MemoryStream();

        await stream.CopyToAsync(output, TestContext.Current.CancellationToken);

        Encoding.UTF8.GetString(output.ToArray()).Should().Be("abcd");
    }

    [Fact]
    public void Read_WithSmallBuffer_ShouldReturnPrefixInPartsThenInnerContent()
    {
        using var stream = new PrefixedStream(Prefix, new MemoryStream("cd"u8.ToArray()));
        var buffer = new byte[1];
        var result = new StringBuilder();

        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            result.Append(Encoding.UTF8.GetString(buffer, 0, read));
        }

        result.ToString().Should().Be("abcd");
    }

    [Fact]
    public void Dispose_ShouldDisposeInnerStream()
    {
        var inner = new MemoryStream();
        var stream = new PrefixedStream(Prefix, inner);

        stream.Dispose();

        inner.CanRead.Should().BeFalse();
    }

    [Fact]
    public void Capabilities_ShouldBeReadOnlyAndForwardOnly()
    {
        using var stream = new PrefixedStream(Prefix, new MemoryStream());

        stream.CanRead.Should().BeTrue();
        stream.CanSeek.Should().BeFalse();
        stream.CanWrite.Should().BeFalse();
        stream.Invoking(s => s.Length).Should().Throw<NotSupportedException>();
        stream.Invoking(s => s.Position).Should().Throw<NotSupportedException>();
        stream.Invoking(s => s.Position = 0).Should().Throw<NotSupportedException>();
        stream.Invoking(s => s.Seek(0, SeekOrigin.Begin)).Should().Throw<NotSupportedException>();
        stream.Invoking(s => s.SetLength(0)).Should().Throw<NotSupportedException>();
        stream.Invoking(s => s.Write([], 0, 0)).Should().Throw<NotSupportedException>();
        stream.Invoking(s => s.Flush()).Should().NotThrow();
    }
}