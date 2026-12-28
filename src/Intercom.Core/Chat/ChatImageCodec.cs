using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Intercom.Chat;

/// <summary>Image pixels as BGRA, 8 bits per channel, premultiplied alpha.</summary>
internal sealed record ChatImagePixels(byte[] Bgra, int Width, int Height);

/// <summary>Reads and writes images with the codecs that are part of Windows.
/// The decoder is selected here from the first bytes of the file. Windows must
/// not select it, because then each codec installed on the PC (TIFF, RAW, ...)
/// would be open to files that other people made.</summary>
internal static class ChatImageCodec
{
    const float JpegQuality = 0.8f;

    static readonly (Guid DecoderId, int Offset, byte[] Signature)[] Formats =
    [
        (BitmapDecoder.JpegDecoderId, 0, [0xFF, 0xD8, 0xFF]),
        (BitmapDecoder.PngDecoderId, 0, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        (BitmapDecoder.GifDecoderId, 0, "GIF8"u8.ToArray()),
        (BitmapDecoder.WebpDecoderId, 8, "WEBP"u8.ToArray()),
        (BitmapDecoder.BmpDecoderId, 0, "BM"u8.ToArray()),
    ];

    /// <summary>Opens an attachment in one of the formats that chat accepts.</summary>
    /// <exception cref="ChatImageUnreadableException">The image cannot be read.</exception>
    public static async Task<BitmapDecoder> OpenAsync(byte[] bytes, CancellationToken cancellationToken)
    {
        var decoderId = Formats.FirstOrDefault(format => bytes.AsSpan(Math.Min(format.Offset, bytes.Length)).StartsWith(format.Signature)).DecoderId;
        if (decoderId == Guid.Empty)
            throw new ChatImageUnreadableException("Use a JPEG, PNG, GIF, WebP or BMP image.");
        try
        {
            return await BitmapDecoder.CreateAsync(decoderId, new MemoryStream(bytes, writable: false).AsRandomAccessStream())
                .AsTask(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The WebP codec is a Microsoft Store component that a PC can lack.
            throw new ChatImageUnreadableException(decoderId == BitmapDecoder.WebpDecoderId
                ? "This PC cannot open this WebP image. Use JPEG or PNG."
                : "The image is damaged.", ex);
        }
    }

    /// <summary>Decodes the first frame, upright and in sRGB, reduced so that
    /// its longest edge is not more than <paramref name="maximumEdge"/>.</summary>
    /// <exception cref="ChatImageUnreadableException">The image cannot be read.</exception>
    public static async Task<ChatImagePixels> DecodeAsync(BitmapDecoder decoder, int maximumEdge, CancellationToken cancellationToken)
    {
        var scale = Math.Min(1, maximumEdge / (double)Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        var width = Scale(decoder.PixelWidth, scale);
        var height = Scale(decoder.PixelHeight, scale);
        // Windows scales before it rotates.
        var transform = new BitmapTransform
        {
            ScaledWidth = width, ScaledHeight = height, InterpolationMode = BitmapInterpolationMode.Fant,
        };
        try
        {
            var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb)
                .AsTask(cancellationToken).ConfigureAwait(false);
            var turned = decoder.OrientedPixelWidth != decoder.PixelWidth;
            return new ChatImagePixels(pixels.DetachPixelData(), (int)(turned ? height : width), (int)(turned ? width : height));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ChatImageUnreadableException("The image is damaged.", ex);
        }
    }

    /// <summary>Writes the pixels only. No metadata of the source is kept.</summary>
    public static async Task<byte[]> EncodeAsync(ChatImagePixels pixels, ChatImageFormat format, CancellationToken cancellationToken)
    {
        using var output = new InMemoryRandomAccessStream();
        var png = format == ChatImageFormat.Png;
        var options = new BitmapPropertySet();
        if (!png) options.Add("ImageQuality", new BitmapTypedValue(JpegQuality, PropertyType.Single));
        var encoder = await BitmapEncoder.CreateAsync(png ? BitmapEncoder.PngEncoderId : BitmapEncoder.JpegEncoderId, output, options)
            .AsTask(cancellationToken).ConfigureAwait(false);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, png ? BitmapAlphaMode.Premultiplied : BitmapAlphaMode.Ignore,
            (uint)pixels.Width, (uint)pixels.Height, 96, 96, pixels.Bgra);
        await encoder.FlushAsync().AsTask(cancellationToken).ConfigureAwait(false);

        var bytes = new byte[output.Size];
        await output.GetInputStreamAt(0).ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None)
            .AsTask(cancellationToken).ConfigureAwait(false);
        return bytes;
    }

    /// <summary>True if the bytes from a peer are an image in the declared
    /// format and size. Only the image header is read.</summary>
    public static async Task<bool> MatchesAsync(byte[] bytes, ChatImageFormat format, int width, int height)
    {
        try
        {
            var decoder = await OpenAsync(bytes, CancellationToken.None).ConfigureAwait(false);
            var expected = format == ChatImageFormat.Png ? BitmapDecoder.PngDecoderId : BitmapDecoder.JpegDecoderId;
            return decoder.DecoderInformation.CodecId == expected && decoder.PixelWidth == width && decoder.PixelHeight == height;
        }
        catch (ChatImageUnreadableException)
        {
            return false;
        }
    }

    static uint Scale(uint length, double scale) => Math.Max(1, (uint)Math.Round(length * scale));
}

public sealed class ChatImageUnreadableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
