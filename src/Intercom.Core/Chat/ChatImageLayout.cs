namespace Intercom.Chat;

public static class ChatImageLayout
{
    /// <summary>The size at which to show an image: its own size, or smaller
    /// so that it fits. It is never made larger, and its shape stays the same.</summary>
    public static (double Width, double Height) Fit(double imageWidth, double imageHeight, double maximumWidth, double maximumHeight)
    {
        var scale = Math.Min(1, Math.Min(maximumWidth / imageWidth, maximumHeight / imageHeight));
        return (Math.Max(1, imageWidth * scale), Math.Max(1, imageHeight * scale));
    }
}
