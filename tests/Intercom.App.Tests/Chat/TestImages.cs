using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Intercom.App.Tests.Chat;

/// <summary>Makes image files for tests with the Windows codecs.</summary>
static class TestImages
{
    /// <summary>16 x 16. Windows can read WebP, but it cannot write it.</summary>
    public static byte[] Webp => Convert.FromBase64String(
        "UklGRjgAAABXRUJQVlA4ICwAAABwAgCdASoQABAALmk0mk0kJCQkBABoSgCdAFAAAP740AqstRDkfGLDwygAAA==");

    public static byte[] Solid(int width, int height, byte red, byte green, byte blue, byte alpha = 255)
    {
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (blue, green, red, alpha);
        return pixels;
    }

    public static byte[] Noise(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        new Random(42).NextBytes(pixels);
        for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        return pixels;
    }

    public static async Task<byte[]> EncodeAsync(
        Guid encoderId, byte[] straightBgra, int width, int height, BitmapPropertySet? metadata = null)
    {
        using var output = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(encoderId, output);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, (uint)width, (uint)height, 96, 96, straightBgra);
        if (metadata is not null) await encoder.BitmapProperties.SetPropertiesAsync(metadata);
        await encoder.FlushAsync();
        var bytes = new byte[output.Size];
        await output.GetInputStreamAt(0).ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
        return bytes;
    }

    public static async Task<BitmapDecoder> OpenAsync(byte[] bytes) =>
        await BitmapDecoder.CreateAsync(new MemoryStream(bytes).AsRandomAccessStream());
}
