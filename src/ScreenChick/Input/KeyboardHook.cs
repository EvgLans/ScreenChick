using System.ComponentModel;
using System.Runtime.InteropServices;
using ScreenChick.Native;

namespace ScreenChick.Input;

/// <summary>
/// Global keyboard hook on its own thread, so a busy UI thread can never add typing lag
/// or get the hook silently dropped by Windows for being slow. The mouse is hooked too,
/// but only while there are shots that a right click could paste.
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    private readonly KeyRouter _router;
    private readonly RightClickRouter _rightClicks;
    private readonly Action<KeyAction> _onAction;
    private readonly NativeMethods.LowLevelKeyboardProc _keyboardProc;
    private readonly NativeMethods.LowLevelKeyboardProc _mouseProc;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private uint _threadId;
    private int _installError;
    private nint _mouseHook;
    private bool _watchRightClicks;

    public KeyboardHook(KeyRouter router, RightClickRouter rightClicks, Action<KeyAction> onAction)
    {
        _router = router;
        _rightClicks = rightClicks;
        _onAction = onAction;
        _keyboardProc = OnKey;
        _mouseProc = OnMouse;
        _thread = new Thread(Run) { IsBackground = true, Name = "KeyboardHook" };
        _thread.Start();
        _started.Wait();
        if (_installError != 0) throw new Win32Exception(_installError);
    }

    /// <summary>Set from the UI thread. A hook belongs to the thread that installs it, so the request is passed on.</summary>
    public bool WatchRightClicks
    {
        get => _watchRightClicks;
        set
        {
            if (_watchRightClicks == value) return;
            _watchRightClicks = value;
            NativeMethods.PostThreadMessage(_threadId, NativeMethods.WM_APP, value ? 1 : 0, 0);
        }
    }

    private void Run()
    {
        _threadId = NativeMethods.GetCurrentThreadId();
        var hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL, _keyboardProc, NativeMethods.GetModuleHandle(null), 0);
        if (hook == 0) _installError = Marshal.GetLastWin32Error();
        _started.Set();
        if (hook == 0) return;

        while (NativeMethods.GetMessage(out var message, 0, 0, 0) > 0)
            if (message.hwnd == 0 && message.message == NativeMethods.WM_APP) SetMouseHook(message.wParam != 0);

        SetMouseHook(false);
        NativeMethods.UnhookWindowsHookEx(hook);
    }

    private void SetMouseHook(bool on)
    {
        if (on && _mouseHook == 0)
        {
            _mouseHook = NativeMethods.SetWindowsHookEx(
                NativeMethods.WH_MOUSE_LL, _mouseProc, NativeMethods.GetModuleHandle(null), 0);
        }
        else if (!on && _mouseHook != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = 0;
        }
    }

    private nint OnKey(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
            var isDown = wParam is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN;
            if (Report(_router.Process(new KeyInput(
                info.vkCode, isDown, CurrentMods(), info.dwExtraInfo == InputInjector.OwnInputTag)))) return 1;
        }
        return NativeMethods.CallNextHookEx(0, code, wParam, lParam);
    }

    private nint OnMouse(int code, nint wParam, nint lParam)
    {
        // Mouse movement passes through here as well, so everything else leaves at once.
        if (code >= 0 && wParam is NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_RBUTTONUP)
        {
            var info = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
            if (Report(_rightClicks.Process(
                wParam == NativeMethods.WM_RBUTTONDOWN, info.pt.X, info.pt.Y,
                info.dwExtraInfo == InputInjector.OwnInputTag))) return 1;
        }
        return NativeMethods.CallNextHookEx(0, code, wParam, lParam);
    }

    private bool Report(KeyResult result)
    {
        if (result.Action != KeyAction.None) _onAction(result.Action);
        return result.Swallow;
    }

    private static KeyMods CurrentMods()
    {
        var mods = KeyMods.None;
        if (IsDown(NativeMethods.VK_CONTROL)) mods |= KeyMods.Ctrl;
        if (IsDown(NativeMethods.VK_SHIFT)) mods |= KeyMods.Shift;
        if (IsDown(NativeMethods.VK_MENU)) mods |= KeyMods.Alt;
        if (IsDown(NativeMethods.VK_LWIN) || IsDown(NativeMethods.VK_RWIN)) mods |= KeyMods.Win;
        return mods;
    }

    private static bool IsDown(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    public void Dispose()
    {
        NativeMethods.PostThreadMessage(_threadId, NativeMethods.WM_QUIT, 0, 0);
        _thread.Join(500);
    }
}
