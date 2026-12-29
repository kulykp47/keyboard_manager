using System.Runtime.InteropServices;
using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Models;
using KeyboardManager.Native;

namespace KeyboardManager.Services;

/// <summary>
/// Lightweight UI-only WH_KEYBOARD_LL observer active strictly while SettingsUI is open.
/// Does zero remapping or SendInput (all remapping runs in BackgroundEngine);
/// only feeds physical key events to the Tester tab and swallows keys during KeyCaptureDialog.
/// </summary>
public sealed class UiKeyboardObserverHook : IDisposable
{
    private readonly Win32Native.LowLevelKeyboardProc _callback;
    private IntPtr _hookHandle;
    private volatile bool _isCaptureMode;
    private bool _disposed;

    public UiKeyboardObserverHook()
    {
        _callback = HookCallback;
    }

    public event Action<ObservedKeyEvent>? PhysicalKeyObserved;
    public event Action<KeyCode>? KeyCaptured;

    public bool IsInstalled => _hookHandle != IntPtr.Zero;

    public bool Install()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_hookHandle != IntPtr.Zero)
        {
            return true;
        }

        IntPtr hMod = Win32Native.GetModuleHandle(null);
        _hookHandle = Win32Native.SetWindowsHookEx(Win32Native.WhKeyboardLl, _callback, hMod, 0);
        return _hookHandle != IntPtr.Zero;
    }

    public void SetCaptureMode(bool enabled)
    {
        _isCaptureMode = enabled;
    }

    public void Uninstall()
    {
        _isCaptureMode = false;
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
            bool isDown = message is Win32Native.WmKeyDown or Win32Native.WmSysKeyDown;
            bool isUp = message is Win32Native.WmKeyUp or Win32Native.WmSysKeyUp;

            if (isDown || isUp)
            {
                var data = Marshal.PtrToStructure<Win32Native.KbdLlHookStruct>(lParam);
                bool isOwnInjected =
                    (data.Flags & Win32Native.LlkhfInjected) != 0 &&
                    data.ExtraInfo == Win32Native.KeyboardManagerExtraInfo;

                if (!isOwnInjected)
                {
                    bool isExtended = (data.Flags & Win32Native.LlkhfExtended) != 0;
                    var key = KeyCatalog.FromHookEvent(data.VkCode, data.ScanCode, isExtended);
                    if (key != KeyCode.None)
                    {
                        if (_isCaptureMode)
                        {
                            if (isDown || key == KeyCode.PrintScreen)
                            {
                                KeyCaptured?.Invoke(key);
                            }

                            return new IntPtr(1);
                        }

                        PhysicalKeyObserved?.Invoke(new ObservedKeyEvent(
                            key,
                            data.VkCode,
                            data.ScanCode,
                            isExtended,
                            isDown,
                            AppliedRule: null));
                    }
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
    }
}
