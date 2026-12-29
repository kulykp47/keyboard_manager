using System.Threading.Channels;
using BackgroundEngine.Native;
using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Models;

namespace BackgroundEngine.Services;

/// <summary>
/// Executes SendInput keystrokes and Win32 window/system commands sequentially on a dedicated background worker
/// so the WH_KEYBOARD_LL hook callback never blocks and preserves strict FIFO key ordering.
/// </summary>
internal sealed unsafe class Win32InputDispatcher : IKeyActionDispatcher, IDisposable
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

    public Win32InputDispatcher()
    {
        _workerThread = new Thread(ProcessQueue)
        {
            Name = "BackgroundEngine.InputDispatcher",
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
        Win32Api.SendInput(1, &input, sizeof(Win32Api.NativeInput));
    }

    private static void SendKeyTap(KeyCode key)
    {
        Win32Api.NativeInput* batch = stackalloc Win32Api.NativeInput[2];
        batch[0] = CreateKeyboardInput(key, isKeyUp: false);
        batch[1] = CreateKeyboardInput(key, isKeyUp: true);
        Win32Api.SendInput(2, batch, sizeof(Win32Api.NativeInput));
    }

    private static void SendKeyChord(KeyCode k1, KeyCode k2)
    {
        Win32Api.NativeInput* batch = stackalloc Win32Api.NativeInput[4];
        batch[0] = CreateKeyboardInput(k1, isKeyUp: false);
        batch[1] = CreateKeyboardInput(k2, isKeyUp: false);
        batch[2] = CreateKeyboardInput(k2, isKeyUp: true);
        batch[3] = CreateKeyboardInput(k1, isKeyUp: true);
        Win32Api.SendInput(4, batch, sizeof(Win32Api.NativeInput));
    }

    private static void SendKeyChord(KeyCode k1, KeyCode k2, KeyCode k3)
    {
        Win32Api.NativeInput* batch = stackalloc Win32Api.NativeInput[6];
        batch[0] = CreateKeyboardInput(k1, isKeyUp: false);
        batch[1] = CreateKeyboardInput(k2, isKeyUp: false);
        batch[2] = CreateKeyboardInput(k3, isKeyUp: false);
        batch[3] = CreateKeyboardInput(k3, isKeyUp: true);
        batch[4] = CreateKeyboardInput(k2, isKeyUp: true);
        batch[5] = CreateKeyboardInput(k1, isKeyUp: true);
        Win32Api.SendInput(6, batch, sizeof(Win32Api.NativeInput));
    }

    private static Win32Api.NativeInput CreateKeyboardInput(KeyCode key, bool isKeyUp)
    {
        var (vk, isExtended) = KeyCatalog.ToWin32Key(key);
        ushort scanCode = (ushort)(Win32Api.MapVirtualKeyW(vk, Win32Api.MapVkToVsc) & 0xFF);

        uint flags = 0;
        if (isExtended)
        {
            flags |= Win32Api.KeyEventFExtendedKey;
        }

        if (isKeyUp)
        {
            flags |= Win32Api.KeyEventFKeyUp;
        }

        return new Win32Api.NativeInput
        {
            Type = Win32Api.InputKeyboard,
            Payload = new Win32Api.InputPayload
            {
                Keyboard = new Win32Api.KeyboardInputData
                {
                    VirtualKey = vk,
                    ScanCode = scanCode,
                    Flags = flags,
                    Time = 0,
                    ExtraInfo = Win32Api.KeyboardManagerExtraInfo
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
                SendSysCommandToForegroundWindow(Win32Api.ScMinimize);
                break;

            case CommandAction.MaximizeOrRestoreWindow:
                ToggleMaximizeForegroundWindow();
                break;

            case CommandAction.CloseWindow:
                SendSysCommandToForegroundWindow(Win32Api.ScClose);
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
                Win32Api.LockWorkStation();
                break;
        }
    }

    private static void SwitchInputLanguage()
    {
        IntPtr foreground = Win32Api.GetForegroundWindow();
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
            SendKeyChord(KeyCode.LWin, KeyCode.Space);
            return;
        }

        uint threadId = Win32Api.GetWindowThreadProcessId(foreground, out _);
        IntPtr targetWindow = foreground;

        var guiInfo = new Win32Api.GuiThreadInfoData
        {
            Size = (uint)sizeof(Win32Api.GuiThreadInfoData)
        };
        if (threadId != 0 && Win32Api.GetGUIThreadInfo(threadId, ref guiInfo) && guiInfo.FocusWindow != IntPtr.Zero)
        {
            targetWindow = guiInfo.FocusWindow;
        }

        IntPtr nextLayout = ResolveNextKeyboardLayout(threadId);
        if (nextLayout != IntPtr.Zero)
        {
            Win32Api.PostMessageW(targetWindow, Win32Api.WmInputLangChangeRequest, IntPtr.Zero, nextLayout);
        }
        else
        {
            Win32Api.PostMessageW(
                targetWindow,
                Win32Api.WmInputLangChangeRequest,
                new IntPtr(Win32Api.InputLangChangeForward),
                IntPtr.Zero);
        }
    }

    private static IntPtr ResolveNextKeyboardLayout(uint threadId)
    {
        int count = Win32Api.GetKeyboardLayoutList(0, null);
        if (count < 2 || count > 64)
        {
            return IntPtr.Zero;
        }

        IntPtr* layouts = stackalloc IntPtr[count];
        int fetched = Win32Api.GetKeyboardLayoutList(count, layouts);
        if (fetched < 2)
        {
            return IntPtr.Zero;
        }

        IntPtr current = Win32Api.GetKeyboardLayout(threadId);
        int idx = -1;
        for (int i = 0; i < fetched; i++)
        {
            if (layouts[i] == current)
            {
                idx = i;
                break;
            }
        }

        int nextIdx = idx >= 0 ? (idx + 1) % fetched : 0;
        return layouts[nextIdx];
    }

    private static IntPtr GetOperableForegroundRootWindow()
    {
        IntPtr foreground = Win32Api.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr root = Win32Api.GetAncestor(foreground, Win32Api.GaRoot);
        if (root == IntPtr.Zero)
        {
            root = foreground;
        }

        string className = GetWindowClassName(root);
        return ProtectedShellClasses.Contains(className) ? IntPtr.Zero : root;
    }

    private static void SendSysCommandToForegroundWindow(int sysCommand)
    {
        IntPtr root = GetOperableForegroundRootWindow();
        if (root != IntPtr.Zero)
        {
            Win32Api.PostMessageW(root, Win32Api.WmSysCommand, new IntPtr(sysCommand), IntPtr.Zero);
        }
    }

    private static void ToggleMaximizeForegroundWindow()
    {
        IntPtr root = GetOperableForegroundRootWindow();
        if (root == IntPtr.Zero)
        {
            return;
        }

        int command = Win32Api.IsZoomed(root) ? Win32Api.ScRestore : Win32Api.ScMaximize;
        Win32Api.PostMessageW(root, Win32Api.WmSysCommand, new IntPtr(command), IntPtr.Zero);
    }

    private static void ToggleAlwaysOnTopForegroundWindow()
    {
        IntPtr root = GetOperableForegroundRootWindow();
        if (root == IntPtr.Zero)
        {
            return;
        }

        long exStyle = Win32Api.GetWindowLongSafe(root, Win32Api.GwlExStyle).ToInt64();
        bool isTopMost = (exStyle & Win32Api.WsExTopMost) != 0;
        IntPtr insertAfter = isTopMost ? Win32Api.HwndNoTopMost : Win32Api.HwndTopMost;

        Win32Api.SetWindowPos(
            root,
            insertAfter,
            0,
            0,
            0,
            0,
            Win32Api.SwpNoMove | Win32Api.SwpNoSize | Win32Api.SwpNoActivate);
    }

    private static string GetWindowClassName(IntPtr hwnd)
    {
        char* buffer = stackalloc char[256];
        int length = Win32Api.GetClassNameW(hwnd, buffer, 256);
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
