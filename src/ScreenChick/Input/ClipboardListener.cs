using System.Windows.Interop;
using ScreenChick.Native;

namespace ScreenChick.Input;

/// <summary>Tells when the clipboard changes. It never looks at what is in there.</summary>
internal sealed class ClipboardListener : IDisposable
{
    private readonly HwndSource _window;
    private readonly Action _changed;

    public ClipboardListener(Action changed)
    {
        _changed = changed;
        _window = new HwndSource(new HwndSourceParameters("ScreenChick clipboard") { ParentWindow = NativeMethods.HWND_MESSAGE, WindowStyle = 0 });
        _window.AddHook(OnMessage);
        NativeMethods.AddClipboardFormatListener(_window.Handle);
    }

    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.WM_CLIPBOARDUPDATE) _changed();
        return 0;
    }

    public void Dispose()
    {
        NativeMethods.RemoveClipboardFormatListener(_window.Handle);
        _window.Dispose();
    }
}
