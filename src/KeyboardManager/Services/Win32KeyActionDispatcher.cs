using System.Runtime.InteropServices;
using System.Threading.Channels;
using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Models;
using KeyboardManager.Native;

namespace KeyboardManager.Services;

/// <summary>
/// Executes SendInput keystrokes and Win32 window/system commands sequentially on a dedicated background worker
/// so the WH_KEYBOARD_LL hook callback never blocks and preserves strict FIFO key ordering.
/// </summary>
public sealed class Win32KeyActionDispatcher : IKeyActionDispatcher, IDisposable
{
    private static readonly HashSet<string> ProtectedShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "TaskListThumbnailWnd"
    };

    private readonly Channel<Action> _actionChannel = Channel.CreateUnbounded<Action>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    private readonly Thread _workerThread;
    private bool _disposed;

    public Win32KeyActionDispatcher()
    {
        _workerThread = new Thread(ProcessQueue)
        {
            Name = "KeyboardManager.InputDispatcher",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        };
        _workerThread.Start();
    }

    public void DispatchKeyDown(KeyCode key)
    {
        if (_disposed || key == KeyCode.None)
        {
            return;
        }

        _actionChannel.Writer.TryWrite(() => SendSingleKey(key, isKeyUp: false));
    }

    public void DispatchKeyUp(KeyCode key)
    {
        if (_disposed || key == KeyCode.None)
        {
            return;
        }

        _actionChannel.Writer.TryWrite(() => SendSingleKey(key, isKeyUp: true));
    }

    public void DispatchCommand(CommandAction command)
    {
        if (_disposed || command == CommandAction.None)
        {
            return;
        }

        _actionChannel.Writer.TryWrite(() => ExecuteCommand(command));
    }

    private void ProcessQueue()
    {
        var reader = _actionChannel.Reader;
        try
        {
            while (reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
            {
                while (reader.TryRead(out var work))
                {
                    try
                    {
                        work();
                    }
                    catch
                    {
                        // Never allow a transient Win32 call error to terminate the worker loop
                    }
                }
            }
        }
        catch
        {
            // Shutdown
        }
    }

    private static void SendSingleKey(KeyCode key, bool isKeyUp)
    {
        var input = CreateKeyboardInput(key, isKeyUp);
        var batch = new[] { input };
        Win32Native.SendInput((uint)batch.Length, batch, Marshal.SizeOf<Win32Native.NativeInput>());
    }

    private static void SendKeyTap(KeyCode key)
    {
        var batch = new[]
        {
            CreateKeyboardInput(key, isKeyUp: false),
            CreateKeyboardInput(key, isKeyUp: true)
        };
        Win32Native.SendInput((uint)batch.Length, batch, Marshal.SizeOf<Win32Native.NativeInput>());
    }

    private static void SendKeyChord(params KeyCode[] keys)
    {
        if (keys.Length == 0)
        {
            return;
        }

        var batch = new Win32Native.NativeInput[keys.Length * 2];
        int index = 0;

        for (int i = 0; i < keys.Length; i++)
        {
            batch[index++] = CreateKeyboardInput(keys[i], isKeyUp: false);
        }

        for (int i = keys.Length - 1; i >= 0; i--)
        {
            batch[index++] = CreateKeyboardInput(keys[i], isKeyUp: true);
        }

        Win32Native.SendInput((uint)batch.Length, batch, Marshal.SizeOf<Win32Native.NativeInput>());
    }

    private static Win32Native.NativeInput CreateKeyboardInput(KeyCode key, bool isKeyUp)
    {
        var (vk, isExtended) = KeyCatalog.ToWin32Key(key);
        ushort scanCode = (ushort)(Win32Native.MapVirtualKey(vk, Win32Native.MapVkToVsc) & 0xFF);

        uint flags = 0;
        if (isExtended)
        {
            flags |= Win32Native.KeyEventFExtendedKey;
        }

        if (isKeyUp)
        {
            flags |= Win32Native.KeyEventFKeyUp;
        }

        return new Win32Native.NativeInput
        {
            Type = Win32Native.InputKeyboard,
            Payload = new Win32Native.InputPayload
            {
                Keyboard = new Win32Native.KeyboardInputData
                {
                    VirtualKey = vk,
                    ScanCode = scanCode,
                    Flags = flags,
                    Time = 0,
                    ExtraInfo = Win32Native.KeyboardManagerExtraInfo
                }
            }
        };
    }

    private static void ExecuteCommand(CommandAction command)
    {
        switch (command)
        {
            case CommandAction.SwitchLanguage:
                SwitchInputLanguage();
                break;

            case CommandAction.MinimizeWindow:
                SendSysCommandToForegroundWindow(Win32Native.ScMinimize);
                break;

            case CommandAction.MaximizeOrRestoreWindow:
                ToggleMaximizeForegroundWindow();
                break;

            case CommandAction.CloseWindow:
                SendSysCommandToForegroundWindow(Win32Native.ScClose);
                break;

            case CommandAction.ToggleAlwaysOnTop:
                ToggleAlwaysOnTopForegroundWindow();
                break;

            case CommandAction.Copy:
                SendKeyChord(KeyCode.LCtrl, KeyCode.C);
                break;

            case CommandAction.Paste:
                SendKeyChord(KeyCode.LCtrl, KeyCode.V);
                break;

            case CommandAction.Cut:
                SendKeyChord(KeyCode.LCtrl, KeyCode.X);
                break;

            case CommandAction.SelectAll:
                SendKeyChord(KeyCode.LCtrl, KeyCode.A);
                break;

            case CommandAction.Undo:
                SendKeyChord(KeyCode.LCtrl, KeyCode.Z);
                break;

            case CommandAction.Redo:
                SendKeyChord(KeyCode.LCtrl, KeyCode.Y);
                break;

            case CommandAction.MediaPlayPause:
                SendKeyTap(KeyCode.MediaPlayPause);
                break;

            case CommandAction.MediaNextTrack:
                SendKeyTap(KeyCode.MediaNextTrack);
                break;

            case CommandAction.MediaPrevTrack:
                SendKeyTap(KeyCode.MediaPrevTrack);
                break;

            case CommandAction.VolumeUp:
                SendKeyTap(KeyCode.VolumeUp);
                break;

            case CommandAction.VolumeDown:
                SendKeyTap(KeyCode.VolumeDown);
                break;

            case CommandAction.VolumeMute:
                SendKeyTap(KeyCode.VolumeMute);
                break;

            case CommandAction.Screenshot:
                SendKeyChord(KeyCode.LWin, KeyCode.LShift, KeyCode.S);
                break;

            case CommandAction.ShowDesktop:
                SendKeyChord(KeyCode.LWin, KeyCode.D);
                break;

            case CommandAction.LockWorkstation:
                Win32Native.LockWorkStation();
                break;
        }
    }

    private static void SwitchInputLanguage()
    {
        IntPtr foreground = Win32Native.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            SendKeyChord(KeyCode.LWin, KeyCode.Space);
            return;
        }

        string className = GetWindowClassName(foreground);
        if (string.Equals(className, "ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(className, "Windows.UI.Core.CoreWindow", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(className, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase))
        {
            // UWP / Modern Shell windows handle Win+Space system-wide via TextInputHost
            SendKeyChord(KeyCode.LWin, KeyCode.Space);
            return;
        }

        uint threadId = Win32Native.GetWindowThreadProcessId(foreground, out _);
        IntPtr targetWindow = foreground;

        var guiInfo = new Win32Native.GuiThreadInfoData
        {
            Size = (uint)Marshal.SizeOf<Win32Native.GuiThreadInfoData>()
        };
        if (threadId != 0 && Win32Native.GetGUIThreadInfo(threadId, ref guiInfo) && guiInfo.FocusWindow != IntPtr.Zero)
        {
            targetWindow = guiInfo.FocusWindow;
        }

        IntPtr nextLayout = ResolveNextKeyboardLayout(threadId);
        if (nextLayout != IntPtr.Zero)
        {
            Win32Native.PostMessage(targetWindow, Win32Native.WmInputLangChangeRequest, IntPtr.Zero, nextLayout);
        }
        else
        {
            Win32Native.PostMessage(
                targetWindow,
                Win32Native.WmInputLangChangeRequest,
                new IntPtr(Win32Native.InputLangChangeForward),
                IntPtr.Zero);
        }
    }

    private static IntPtr ResolveNextKeyboardLayout(uint threadId)
    {
        int count = Win32Native.GetKeyboardLayoutList(0, null);
        if (count < 2)
        {
            return IntPtr.Zero;
        }

        var layouts = new IntPtr[count];
        int fetched = Win32Native.GetKeyboardLayoutList(count, layouts);
        if (fetched < 2)
        {
            return IntPtr.Zero;
        }

        IntPtr current = Win32Native.GetKeyboardLayout(threadId);
        int idx = Array.IndexOf(layouts, current, 0, fetched);
        int nextIdx = idx >= 0 ? (idx + 1) % fetched : 0;
        return layouts[nextIdx];
    }

    private static IntPtr GetOperableForegroundRootWindow()
    {
        IntPtr foreground = Win32Native.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr root = Win32Native.GetAncestor(foreground, Win32Native.GaRoot);
        if (root == IntPtr.Zero)
        {
            root = foreground;
        }

        string className = GetWindowClassName(root);
        if (ProtectedShellClasses.Contains(className))
        {
            return IntPtr.Zero;
        }

        return root;
    }

    private static void SendSysCommandToForegroundWindow(int sysCommand)
    {
        IntPtr root = GetOperableForegroundRootWindow();
        if (root == IntPtr.Zero)
        {
            return;
        }

        Win32Native.PostMessage(root, Win32Native.WmSysCommand, new IntPtr(sysCommand), IntPtr.Zero);
    }

    private static void ToggleMaximizeForegroundWindow()
    {
        IntPtr root = GetOperableForegroundRootWindow();
        if (root == IntPtr.Zero)
        {
            return;
        }

        int command = Win32Native.IsZoomed(root) ? Win32Native.ScRestore : Win32Native.ScMaximize;
        Win32Native.PostMessage(root, Win32Native.WmSysCommand, new IntPtr(command), IntPtr.Zero);
    }

    private static void ToggleAlwaysOnTopForegroundWindow()
    {
        IntPtr root = GetOperableForegroundRootWindow();
        if (root == IntPtr.Zero)
        {
            return;
        }

        long exStyle = Win32Native.GetWindowLongSafe(root, Win32Native.GwlExStyle).ToInt64();
        bool isTopMost = (exStyle & Win32Native.WsExTopMost) != 0;
        IntPtr insertAfter = isTopMost ? Win32Native.HwndNoTopMost : Win32Native.HwndTopMost;

        Win32Native.SetWindowPos(
            root,
            insertAfter,
            0,
            0,
            0,
            0,
            Win32Native.SwpNoMove | Win32Native.SwpNoSize | Win32Native.SwpNoActivate);
    }

    private static string GetWindowClassName(IntPtr hwnd)
    {
        var buffer = new char[256];
        int length = Win32Native.GetClassName(hwnd, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : string.Empty;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _actionChannel.Writer.TryComplete();
        _workerThread.Join(TimeSpan.FromMilliseconds(300));
    }
}
