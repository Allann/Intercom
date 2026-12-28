using System.Text;
using Intercom.Chat;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Xunit;

namespace Intercom.App.Tests.Chat;

public sealed class ChatImageOptimizerTests
{
    [Fact]
    public async Task OptimizeAsync_ResizesAndPreservesTransparencyAsPng()
    {
        var source = await TestImages.EncodeAsync(BitmapEncoder.PngEncoderId, TestImages.Solid(3000, 1500, 20, 40, 60, 120), 3000, 1500);

        var result = await OptimizeAsync(source);

        Assert.Equal((ChatImageFormat.Png, 2560, 1280), (result.Format, result.Width, result.Height));
        var decoded = await TestImages.OpenAsync(result.Bytes);
        Assert.Equal((2560u, 1280u), (decoded.PixelWidth, decoded.PixelHeight));
        var pixel = await FirstPixelAsync(decoded);
        Assert.Equal(120, pixel[3]);
        Assert.InRange(pixel[2], 18, 22);
        Assert.InRange(pixel[1], 38, 42);
        Assert.InRange(pixel[0], 58, 62);
    }

    [Fact]
    public async Task OptimizeAsync_TurnsThePhotoUprightAndRemovesItsMetadata()
    {
        const string camera = "PRIVATE-CAMERA";
        var metadata = new BitmapPropertySet
        {
            { "System.Photo.Orientation", new BitmapTypedValue((ushort)6, PropertyType.UInt16) },
            { "System.Photo.CameraManufacturer", new BitmapTypedValue(camera, PropertyType.String) },
        };
        // The left half is red. After a turn to the right it is the top half.
        var pixels = TestImages.Noise(400, 200);
        for (var i = 0; i < pixels.Length; i += 4)
            if (i / 4 % 400 < 200) (pixels[i], pixels[i + 1], pixels[i + 2]) = (0, 0, 255);
        var source = await TestImages.EncodeAsync(BitmapEncoder.JpegEncoderId, pixels, 400, 200, metadata);
        Assert.Contains(camera, Encoding.Latin1.GetString(source));

        var result = await OptimizeAsync(source);

        Assert.Equal((ChatImageFormat.Jpeg, 200, 400), (result.Format, result.Width, result.Height));
        Assert.DoesNotContain(camera, Encoding.Latin1.GetString(result.Bytes));
        var decoded = await TestImages.OpenAsync(result.Bytes);
        Assert.Equal((200u, 400u), (decoded.OrientedPixelWidth, decoded.OrientedPixelHeight));
        var pixel = await FirstPixelAsync(decoded);
        Assert.True(pixel[2] > 200 && pixel[1] < 50 && pixel[0] < 50, "The top left pixel must be red.");
    }

    [Fact]
    public async Task OptimizeAsync_ReducesAnImageThatIsOverTheTransferLimit()
    {
        var source = await TestImages.EncodeAsync(BitmapEncoder.PngEncoderId, TestImages.Noise(2560, 1600), 2560, 1600);
        Assert.True(source.Length > ChatImageOptimizer.MaxTransferBytes);

        var result = await OptimizeAsync(source);

        Assert.InRange(result.Bytes.Length, 1, ChatImageOptimizer.MaxTransferBytes);
        Assert.InRange(result.Width, ChatImageOptimizer.MinimumEdge, 2559);
        Assert.Equal(1.6, result.Width / (double)result.Height, 2);
    }

    [Fact]
    public async Task OptimizeAsync_RefusesTiff()
    {
        var source = await TestImages.EncodeAsync(BitmapEncoder.TiffEncoderId, TestImages.Solid(16, 16, 20, 40, 60), 16, 16);

        await Assert.ThrowsAsync<ChatImageUnreadableException>(() => OptimizeAsync(source));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(20)]
    [InlineData(60)]
    public async Task OptimizeAsync_RefusesAPngWithoutPixels(int length)
    {
        var source = await TestImages.EncodeAsync(BitmapEncoder.PngEncoderId, TestImages.Noise(64, 64), 64, 64);

        await Assert.ThrowsAsync<ChatImageUnreadableException>(() => OptimizeAsync(source[..length]));
    }

    [Fact]
    public async Task OptimizeAsync_KeepsTheReadablePartOfACutOffPng()
    {
        var source = await TestImages.EncodeAsync(BitmapEncoder.PngEncoderId, TestImages.Noise(64, 64), 64, 64);

        var result = await OptimizeAsync(source[..(source.Length / 2)]);

        Assert.Equal((64, 64), (result.Width, result.Height));
    }

    [Fact]
    public async Task OptimizeAsync_ExplainsAWebpImageThatCannotOpen()
    {
        var error = await Assert.ThrowsAsync<ChatImageUnreadableException>(() => OptimizeAsync(TestImages.Webp[..16]));

        Assert.Contains("WebP", error.Message);
    }

    [Fact]
    public async Task OptimizeAsync_AcceptsTheOtherAttachmentFormats()
    {
        var pixels = TestImages.Solid(16, 16, 20, 40, 60);
        byte[][] sources =
        [
            await TestImages.EncodeAsync(BitmapEncoder.BmpEncoderId, pixels, 16, 16),
            await TestImages.EncodeAsync(BitmapEncoder.GifEncoderId, pixels, 16, 16),
            TestImages.Webp,
        ];

        foreach (var source in sources)
        {
            var result = await OptimizeAsync(source);
            Assert.Equal((16, 16), (result.Width, result.Height));
        }
    }

    [Fact]
    public async Task OptimizeAsync_OpaquePhotographUsesJpeg()
    {
        var source = await TestImages.EncodeAsync(BitmapEncoder.JpegEncoderId, TestImages.Noise(128, 128), 128, 128);

        var result = await OptimizeAsync(source);

        Assert.Equal((ChatImageFormat.Jpeg, 128, 128), (result.Format, result.Width, result.Height));
        Assert.Equal([0xFF, 0xD8], result.Bytes[..2]);
    }

    [Theory]
    [InlineData(ChatImageFormat.Png, 32, 16, true)]
    [InlineData(ChatImageFormat.Jpeg, 32, 16, false)]
    [InlineData(ChatImageFormat.Png, 16, 16, false)]
    [InlineData(ChatImageFormat.Png, 32, 32, false)]
    public async Task MatchesAsync_ComparesFormatAndSize(ChatImageFormat format, int width, int height, bool expected)
    {
        var png = await TestImages.EncodeAsync(BitmapEncoder.PngEncoderId, TestImages.Noise(32, 16), 32, 16);

        Assert.Equal(expected, await ChatImageCodec.MatchesAsync(png, format, width, height));
    }

    static async Task<OptimizedChatImage> OptimizeAsync(byte[] source)
    {
        await using var input = new MemoryStream(source);
        return await ChatImageOptimizer.OptimizeAsync(input, CancellationToken.None);
    }

    static async Task<byte[]> FirstPixelAsync(BitmapDecoder decoder)
    {
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        return data.DetachPixelData()[..4];
    }
}
