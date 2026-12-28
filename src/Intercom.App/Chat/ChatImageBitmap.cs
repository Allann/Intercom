using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Intercom.Chat;
using Intercom.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Intercom.App.Chat;

/// <summary>Makes chat images ready for XAML controls. Use it on the UI thread.</summary>
internal static class ChatImageBitmap
{
    public const int ThumbnailMaxWidth = 240;
    public const int ThumbnailMaxHeight = 180;

    // The chat is drawn again for each part of a transfer. Without this cache,
    // each redraw decodes all images again, until the PC has no free memory.
    static readonly ConditionalWeakTable<OptimizedChatImage, Task<BitmapImage>> Thumbnails = [];

    public static Task ShowThumbnailAsync(Image control, OptimizedChatImage image) =>
        ShowAsync(control, Thumbnails.GetValue(image, CreateThumbnailAsync));

    public static Task ShowFullSizeAsync(Image control, OptimizedChatImage image) =>
        ShowAsync(control, LoadAsync(new BitmapImage(), image.Bytes));

    public static Task<BitmapImage> CreateThumbnailAsync(OptimizedChatImage image)
    {
        var bitmap = new BitmapImage { DecodePixelType = DecodePixelType.Logical };
        // Only one side is set, so that the proportions do not change.
        var isWide = image.Width * ThumbnailMaxHeight > image.Height * ThumbnailMaxWidth;
        if (isWide) bitmap.DecodePixelWidth = Math.Min(image.Width, ThumbnailMaxWidth);
        else bitmap.DecodePixelHeight = Math.Min(image.Height, ThumbnailMaxHeight);
        return LoadAsync(bitmap, image.Bytes);
    }

    static async Task<BitmapImage> LoadAsync(BitmapImage bitmap, byte[] bytes)
    {
        // Do not use a DataWriter here: it closes the stream when it is disposed.
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(bytes.AsBuffer());
        stream.Seek(0);
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    /// <summary>An image from a peer can be damaged after its header, so a
    /// failure is logged and not thrown.</summary>
    static async Task ShowAsync(Image control, Task<BitmapImage> bitmap)
    {
        try { control.Source = await bitmap; }
        catch (Exception ex) { DiagnosticLog.Current.Error("chat.image-show-failed", "A chat image could not be shown.", ex); }
    }
}
