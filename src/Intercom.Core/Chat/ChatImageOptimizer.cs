using Windows.Graphics.Imaging;

namespace Intercom.Chat;

public enum ChatImageFormat { Jpeg, Png }

public sealed record OptimizedChatImage(byte[] Bytes, int Width, int Height, ChatImageFormat Format);

public static class ChatImageOptimizer
{
    public const int MaximumEdge = 2560;
    public const int MinimumEdge = 1024;
    public const int MaxTransferBytes = 10 * 1024 * 1024;

    /// <exception cref="ChatImageUnreadableException">The image is damaged, or chat does not accept its format.</exception>
    public static async Task<OptimizedChatImage> OptimizeAsync(Stream source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        var decoder = await ChatImageCodec.OpenAsync(buffer.ToArray(), cancellationToken).ConfigureAwait(false);
        var pixels = await ChatImageCodec.DecodeAsync(decoder, MaximumEdge, cancellationToken).ConfigureAwait(false);

        var format = decoder.DecoderInformation.CodecId == BitmapDecoder.PngDecoderId || HasTransparencyOrLooksGraphical(pixels)
            ? ChatImageFormat.Png
            : ChatImageFormat.Jpeg;
        while (true)
        {
            var bytes = await ChatImageCodec.EncodeAsync(pixels, format, cancellationToken).ConfigureAwait(false);
            if (bytes.Length <= MaxTransferBytes)
                return new OptimizedChatImage(bytes, pixels.Width, pixels.Height, format);

            var longest = Math.Max(pixels.Width, pixels.Height);
            if (longest <= MinimumEdge) throw new ChatImageTooLargeException(MaxTransferBytes);
            pixels = await ChatImageCodec.DecodeAsync(decoder, Math.Max(MinimumEdge, (int)(longest * 0.8)), cancellationToken).ConfigureAwait(false);
        }
    }

    static bool HasTransparencyOrLooksGraphical(ChatImagePixels pixels)
    {
        var colors = new HashSet<int>();
        var stepX = Math.Max(1, pixels.Width / 64);
        var stepY = Math.Max(1, pixels.Height / 64);
        for (var y = 0; y < pixels.Height; y += stepY)
        {
            for (var x = 0; x < pixels.Width; x += stepX)
            {
                var pixel = pixels.Bgra.AsSpan((y * pixels.Width + x) * 4, 4);
                if (pixel[3] < byte.MaxValue) return true;
                colors.Add(BitConverter.ToInt32(pixel));
            }
        }
        return colors.Count <= 256;
    }
}

public sealed class ChatImageTooLargeException(int maximumBytes)
    : Exception($"The image is too large. The limit is {maximumBytes / (1024 * 1024)} MiB.");
