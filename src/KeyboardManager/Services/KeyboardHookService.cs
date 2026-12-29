using System.ComponentModel;
using System.Runtime.InteropServices;
using KeyboardManager.Core.Engine;
using KeyboardManager.Native;

namespace KeyboardManager.Services;

/// <summary>
/// Manages the global Windows WH_KEYBOARD_LL hook and connects it to <see cref="RemapEngine"/>.
/// Must be installed on a thread running a Win32 message loop (such as the WPF UI thread).
/// </summary>
public sealed class KeyboardHookService : IDisposable
{
    private readonly Win32KeyActionDispatcher _dispatcher;
    private readonly Win32Native.LowLevelKeyboardProc _hookCallback;
    private IntPtr _hookHandle = IntPtr.Zero;
    private bool _disposed;

    public KeyboardHookService()
    {
        _dispatcher = new Win32KeyActionDispatcher();
        Engine = new RemapEngine(_dispatcher);

        // Keep strong field reference so GC never collects the unmanaged callback delegate
        _hookCallback = HookCallback;
    }

    public RemapEngine Engine { get; }

    public bool IsHookInstalled => _hookHandle != IntPtr.Zero;

    public int LastHookError { get; private set; }

    public bool Install()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_hookHandle != IntPtr.Zero)
        {
            return true;
        }

        IntPtr moduleHandle = Win32Native.GetModuleHandle(null);
        _hookHandle = Win32Native.SetWindowsHookEx(
            Win32Native.WhKeyboardLl,
            _hookCallback,
            moduleHandle,
            0);

        if (_hookHandle == IntPtr.Zero)
        {
            LastHookError = Marshal.GetLastWin32Error();
            return false;
        }

        LastHookError = 0;
        return true;
    }

    public void Uninstall()
    {
        Engine.ReleaseAllHeldRemaps();

        if (_hookHandle != IntPtr.Zero)
        {
            Win32Native.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && lParam != IntPtr.Zero)
        {
            int message = wParam.ToInt32();
            bool isDown = message == Win32Native.WmKeyDown || message == Win32Native.WmSysKeyDown;
            bool isUp = message == Win32Native.WmKeyUp || message == Win32Native.WmSysKeyUp;

            if (isDown || isUp)
            {
                var data = Marshal.PtrToStructure<Win32Native.KbdLlHookStruct>(lParam);
                bool isExtended = (data.Flags & Win32Native.LlkhfExtended) != 0;
                bool isOwnInjected =
                    (data.Flags & Win32Native.LlkhfInjected) != 0 &&
                    data.ExtraInfo == Win32Native.KeyboardManagerExtraInfo;

                var rawEvent = new RawKeyEvent(
                    data.VkCode,
                    data.ScanCode,
                    isExtended,
                    isDown,
                    isOwnInjected);

                if (Engine.ProcessHookEvent(rawEvent))
                {
                    return new IntPtr(1);
                }
            }
        }

        return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Uninstall();
        _dispatcher.Dispose();
    }
}
