using System.Runtime.InteropServices;
using Intercom.Chat;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace Intercom.App.Chat;

/// <summary>Shows one chat image in front of its owner window. The image has
/// its original size in pixels, or is smaller so that it fits on the display.</summary>
public sealed class ChatImageViewerWindow : Window
{
    const int GwlpHwndParent = -8;
    const double PixelsPerInchAtFullScale = 96;
    const double PaddingInDips = 12;
    const int MinimumClientWidth = 240;
    const int MinimumClientHeight = 120;

    readonly OptimizedChatImage _image;
    readonly nint _owner;
    readonly Image _control = new() { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    public ChatImageViewerWindow(OptimizedChatImage image, nint owner)
    {
        _image = image;
        _owner = owner;
        Title = "Shared image";
        var escape = new KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape };
        escape.Invoked += (_, args) => { args.Handled = true; Close(); };
        Content = new Grid
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Black),
            KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden,
            KeyboardAccelerators = { escape },
            Children = { _control },
        };
    }

    public void ShowModal()
    {
        var window = WindowNative.GetWindowHandle(this);
        SetWindowLongPtr(window, GwlpHwndParent, _owner);
        AppWindow.SetPresenter(OverlappedPresenter.CreateForDialog());
        // OverlappedPresenter.IsModal did not block the owner in tests with Windows App SDK 2.7.
        EnableWindow(_owner, false);
        Closed += (_, _) => EnableWindow(_owner, true);

        var ownerId = Win32Interop.GetWindowIdFromWindow(_owner);
        var workArea = DisplayArea.GetFromWindowId(ownerId, DisplayAreaFallback.Primary).WorkArea;
        // On the display of the owner first, because displays can have different scales.
        AppWindow.Move(new PointInt32(workArea.X, workArea.Y));
        FitTo(workArea, GetDpiForWindow(window) / PixelsPerInchAtFullScale);

        _ = ChatImageBitmap.ShowFullSizeAsync(_control, _image);
        Activate();
    }

    void FitTo(RectInt32 workArea, double displayScale)
    {
        var padding = 2 * PaddingInDips * displayScale;
        var frameWidth = AppWindow.Size.Width - AppWindow.ClientSize.Width;
        var frameHeight = AppWindow.Size.Height - AppWindow.ClientSize.Height;
        var (width, height) = ChatImageLayout.Fit(_image.Width, _image.Height,
            workArea.Width - frameWidth - padding, workArea.Height - frameHeight - padding);
        _control.Width = width / displayScale;
        _control.Height = height / displayScale;
        AppWindow.ResizeClient(new SizeInt32(
            Math.Max(MinimumClientWidth, (int)Math.Round(width + padding)),
            Math.Max(MinimumClientHeight, (int)Math.Round(height + padding))));
        AppWindow.Move(new PointInt32(
            workArea.X + (workArea.Width - AppWindow.Size.Width) / 2,
            workArea.Y + (workArea.Height - AppWindow.Size.Height) / 2));
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool EnableWindow(nint window, [MarshalAs(UnmanagedType.Bool)] bool enable);

    [DllImport("user32.dll")]
    static extern uint GetDpiForWindow(nint window);
}
