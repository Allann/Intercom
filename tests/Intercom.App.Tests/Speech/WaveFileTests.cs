using System.Buffers.Binary;
using System.Text;
using Intercom.Speech;
using Xunit;

namespace Intercom.App.Tests.Speech;

public class WaveFileTests
{
    [Fact]
    public void Create_WritesHeaderAndLimitsSamples()
    {
        var file = WaveFile.Create([0f, 0.5f, 2f, -2f], 24_000);

        Assert.Equal("RIFF", Encoding.ASCII.GetString(file, 0, 4));
        Assert.Equal("WAVEfmt ", Encoding.ASCII.GetString(file, 8, 8));
        Assert.Equal(file.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4)));
        Assert.Equal(24_000, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(24)));
        Assert.Equal(8, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(40)));
        Assert.Equal([0, 16383, 32767, -32767],
            Enumerable.Range(0, 4).Select(index => (int)BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(44 + 2 * index))));
    }
}
