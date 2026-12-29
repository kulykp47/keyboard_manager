using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BackgroundEngine.Native;
using BackgroundEngine.Services;
using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Ipc;
using KeyboardManager.Core.Models;

namespace BackgroundEngine;

/// <summary>
/// Pure Win32 hidden message window, system tray icon (Shell_NotifyIconW), and WH_KEYBOARD_LL host.
/// Zero WPF/WinForms dependencies; runs comfortably under 10-15 MB RAM as a NativeAOT binary.
/// </summary>
internal sealed unsafe class TrayApplication : IDisposable
{
    private const string WindowClassName = "KeyboardManager_BackgroundEngine_MsgWnd";
    private const uint TrayIconId = 1;

    private const uint MenuIdOpenSettings = 1001;
    private const uint MenuIdTogglePause = 1002;
    private const uint MenuIdExit = 1003;

    private static TrayApplication? _instance;

    private readonly Win32InputDispatcher _dispatcher;
    private readonly RemapEngine _engine;
    private readonly ConfigMonitorService _configMonitor;
    private readonly EngineIpcServer _ipcServer;

    private IntPtr _hwnd;
    private IntPtr _hookHandle;
    private IntPtr _trayIconHandle;
    private bool _ownsTrayIconHandle;
    private bool _trayAdded;
    private uint _taskbarCreatedMsg;

    private volatile bool _isRussian;
    private bool _disposed;

    public TrayApplication()
    {
        _dispatcher = new Win32InputDispatcher();
        _engine = new RemapEngine(_dispatcher);
        _configMonitor = new ConfigMonitorService();
        _ipcServer = new EngineIpcServer(
            _engine,
            () => _hookHandle != IntPtr.Zero,
            () => _configMonitor.ReloadNow(),
            SetGlobalDisableFromExternal,
            RequestExit);

        _engine.GlobalDisableChanged += OnEngineGlobalDisableChanged;
        _configMonitor.ConfigReloaded += ApplyConfig;
    }

    public int Run()
    {
        _instance = this;
        try
        {
            var initialConfig = _configMonitor.LoadInitialAndStartWatching();
            ApplyConfig(initialConfig);

            if (!CreateHiddenMessageWindow())
            {
                return 1;
            }

            InstallKeyboardHook();
            AddTrayIcon();
            _ipcServer.Start();

            // Standard Win32 message loop driving both WH_KEYBOARD_LL and Shell_NotifyIconW events
            while (Win32Api.GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                Win32Api.TranslateMessage(ref msg);
                Win32Api.DispatchMessageW(ref msg);
            }

            return 0;
        }
        finally
        {
            Cleanup();
            _instance = null;
        }
    }

    private bool CreateHiddenMessageWindow()
    {
        IntPtr hInstance = Win32Api.GetModuleHandleW(null);
        _taskbarCreatedMsg = Win32Api.RegisterWindowMessageW("TaskbarCreated");

        fixed (char* classNamePtr = WindowClassName)
        {
            var wc = new Win32Api.WndClassExW
            {
                Size = (uint)sizeof(Win32Api.WndClassExW),
                WndProc = &StaticWndProc,
                Instance = hInstance,
                ClassName = classNamePtr
            };

            Win32Api.RegisterClassExW(ref wc);
        }

        // Top-level hidden window (not HWND_MESSAGE) so we receive TaskbarCreated broadcasts if Explorer restarts
        _hwnd = Win32Api.CreateWindowExW(
            0,
            WindowClassName,
            "KeyboardManager BackgroundEngine",
            0,
            0,
            0,
            0,
            0,
            IntPtr.Zero,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero);

        return _hwnd != IntPtr.Zero;
    }

    private void InstallKeyboardHook()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            return;
        }

        IntPtr hMod = Win32Api.GetModuleHandleW(null);
        _hookHandle = Win32Api.SetWindowsHookExW(Win32Api.WhKeyboardLl, &StaticKeyboardHookProc, hMod, 0);
    }

    private void UninstallKeyboardHook()
    {
        _engine.ReleaseAllHeldRemaps();
        if (_hookHandle != IntPtr.Zero)
        {
            Win32Api.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private void EnsureTrayIconLoaded()
    {
        if (_trayIconHandle != IntPtr.Zero)
        {
            return;
        }

        string? processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            IntPtr smallIcon = IntPtr.Zero;
            uint extracted = Win32Api.ExtractIconExW(processPath, 0, null, &smallIcon, 1);
            if (extracted > 0 && smallIcon != IntPtr.Zero)
            {
                _trayIconHandle = smallIcon;
                _ownsTrayIconHandle = true;
                return;
            }
        }

        _trayIconHandle = Win32Api.LoadIconW(IntPtr.Zero, Win32Api.IdiApplication);
        _ownsTrayIconHandle = false;
    }

    private void AddTrayIcon()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        EnsureTrayIconLoaded();

        var data = new Win32Api.NotifyIconDataW
        {
            Size = (uint)sizeof(Win32Api.NotifyIconDataW),
            Hwnd = _hwnd,
            Id = TrayIconId,
            Flags = Win32Api.NifMessage | Win32Api.NifIcon | Win32Api.NifTip,
            CallbackMessage = Win32Api.WmTrayIcon,
            Icon = _trayIconHandle
        };

        Win32Api.CopyTipText(ref data, BuildTrayTooltip());
        _trayAdded = Win32Api.Shell_NotifyIconW(Win32Api.NimAdd, ref data);
    }

    private void UpdateTrayTooltip()
    {
        if (!_trayAdded || _hwnd == IntPtr.Zero)
        {
            return;
        }

        var data = new Win32Api.NotifyIconDataW
        {
            Size = (uint)sizeof(Win32Api.NotifyIconDataW),
            Hwnd = _hwnd,
            Id = TrayIconId,
            Flags = Win32Api.NifTip
        };

        Win32Api.CopyTipText(ref data, BuildTrayTooltip());
        Win32Api.Shell_NotifyIconW(Win32Api.NimModify, ref data);
    }

    private void RemoveTrayIcon()
    {
        if (!_trayAdded || _hwnd == IntPtr.Zero)
        {
            return;
        }

        var data = new Win32Api.NotifyIconDataW
        {
            Size = (uint)sizeof(Win32Api.NotifyIconDataW),
            Hwnd = _hwnd,
            Id = TrayIconId
        };

        Win32Api.Shell_NotifyIconW(Win32Api.NimDelete, ref data);
        _trayAdded = false;
    }

    private string BuildTrayTooltip()
    {
        bool paused = _engine.IsGloballyDisabled;
        if (_isRussian)
        {
            return paused ? "Keyboard Manager (Пауза)" : "Keyboard Manager (Активен)";
        }

        return paused ? "Keyboard Manager (Paused)" : "Keyboard Manager (Active)";
    }

    private void ShowTrayContextMenu()
    {
        IntPtr menu = Win32Api.CreatePopupMenu();
        if (menu == IntPtr.Zero)
        {
            return;
        }

        try
        {
            string openLabel = _isRussian ? "Открыть настройки" : "Open Settings";
            string pauseLabel = _isRussian ? "Пауза" : "Pause";
            string exitLabel = _isRussian ? "Выход" : "Exit";

            Win32Api.AppendMenuW(menu, Win32Api.MfString, MenuIdOpenSettings, openLabel);
            Win32Api.SetMenuDefaultItem(menu, MenuIdOpenSettings, 0);

            uint pauseFlags = Win32Api.MfString | (_engine.IsGloballyDisabled ? Win32Api.MfChecked : 0);
            Win32Api.AppendMenuW(menu, pauseFlags, MenuIdTogglePause, pauseLabel);

            Win32Api.AppendMenuW(menu, Win32Api.MfSeparator, 0, null);
            Win32Api.AppendMenuW(menu, Win32Api.MfString, MenuIdExit, exitLabel);

            Win32Api.GetCursorPos(out var pt);
            // Required by Windows so clicking outside the popup menu dismisses it reliably
            Win32Api.SetForegroundWindow(_hwnd);

            uint selected = Win32Api.TrackPopupMenuEx(
                menu,
                Win32Api.TpmLeftAlign | Win32Api.TpmBottomAlign | Win32Api.TpmRightButton | Win32Api.TpmReturnCmd,
                pt.X,
                pt.Y,
                _hwnd,
                IntPtr.Zero);

            Win32Api.PostMessageW(_hwnd, Win32Api.WmNull, IntPtr.Zero, IntPtr.Zero);

            switch (selected)
            {
                case MenuIdOpenSettings:
                    OpenOrActivateSettingsUi();
                    break;

                case MenuIdTogglePause:
                    TogglePauseFromUser();
                    break;

                case MenuIdExit:
                    RequestExit();
                    break;
            }
        }
        finally
        {
            Win32Api.DestroyMenu(menu);
        }
    }

    private static void OpenOrActivateSettingsUi()
    {
        try
        {
            // If SettingsUI is already running, signal it to bring its window to the foreground
            if (EventWaitHandle.TryOpenExisting(EngineIpcProtocol.SettingsUiShowEventName, out var showEvent))
            {
                using (showEvent)
                {
                    showEvent.Set();
                    return;
                }
            }
        }
        catch
        {
            // Fall through to launching process
        }

        try
        {
            string? exePath = ResolveSettingsUiPath();
            if (exePath is null)
            {
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore launch failures
        }
    }

    private static string? ResolveSettingsUiPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string direct = Path.Combine(baseDir, EngineIpcProtocol.SettingsUiExeName);
        if (File.Exists(direct))
        {
            return direct;
        }

        // Development fallback when running from bin/<Config>/net10.0-windows/
        try
        {
            var dir = new DirectoryInfo(baseDir);
            for (int depth = 0; depth < 5 && dir is not null; depth++)
            {
                string devCandidate = Path.Combine(dir.FullName, "SettingsUI", "bin", "Release", "net10.0-windows", EngineIpcProtocol.SettingsUiExeName);
                if (File.Exists(devCandidate))
                {
                    return devCandidate;
                }

                devCandidate = Path.Combine(dir.FullName, "SettingsUI", "bin", "Debug", "net10.0-windows", EngineIpcProtocol.SettingsUiExeName);
                if (File.Exists(devCandidate))
                {
                    return devCandidate;
                }

                dir = dir.Parent;
            }
        }
        catch
        {
            // Ignore directory walk errors
        }

        return null;
    }

    private void TogglePauseFromUser()
    {
        bool next = !_engine.IsGloballyDisabled;
        _engine.SetGlobalDisable(next);
    }

    private void SetGlobalDisableFromExternal(bool disabled)
    {
        _engine.SetGlobalDisable(disabled);
    }

    private void OnEngineGlobalDisableChanged(bool disabled)
    {
        _configMonitor.PersistGlobalDisable(disabled);
        PostTrayRefresh();
    }

    private void ApplyConfig(AppConfig config)
    {
        _isRussian = config.Language switch
        {
            AppLanguagePreference.Russian => true,
            AppLanguagePreference.English => false,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase)
        };

        _engine.SetRules(config.Rules);
        if (_engine.IsGloballyDisabled != config.GlobalDisable)
        {
            // Update engine without re-saving config.json back on reload
            _engine.GlobalDisableChanged -= OnEngineGlobalDisableChanged;
            try
            {
                _engine.SetGlobalDisable(config.GlobalDisable);
            }
            finally
            {
                _engine.GlobalDisableChanged += OnEngineGlobalDisableChanged;
            }
        }

        PostTrayRefresh();
    }

    private void PostTrayRefresh()
    {
        if (_hwnd != IntPtr.Zero)
        {
            Win32Api.PostMessageW(_hwnd, Win32Api.WmRefreshTray, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private void RequestExit()
    {
        if (_hwnd != IntPtr.Zero)
        {
            Win32Api.PostMessageW(_hwnd, Win32Api.WmAppExit, IntPtr.Zero, IntPtr.Zero);
        }
        else
        {
            Win32Api.PostQuitMessage(0);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        var app = _instance;
        if (app is null)
        {
            return Win32Api.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        if (app._taskbarCreatedMsg != 0 && msg == app._taskbarCreatedMsg)
        {
            // Explorer restarted -> restore tray icon automatically
            app._trayAdded = false;
            app.AddTrayIcon();
            return IntPtr.Zero;
        }

        switch (msg)
        {
            case Win32Api.WmTrayIcon:
                int mouseMsg = (int)(lParam.ToInt64() & 0xFFFF);
                if (mouseMsg is Win32Api.WmRButtonUp or Win32Api.WmContextMenu)
                {
                    app.ShowTrayContextMenu();
                }
                else if (mouseMsg == Win32Api.WmLButtonDblClk)
                {
                    OpenOrActivateSettingsUi();
                }
                return IntPtr.Zero;

            case Win32Api.WmRefreshTray:
                app.UpdateTrayTooltip();
                return IntPtr.Zero;

            case Win32Api.WmClose:
            case Win32Api.WmAppExit:
                Win32Api.DestroyWindow(hwnd);
                return IntPtr.Zero;

            case Win32Api.WmDestroy:
                app.UninstallKeyboardHook();
                app.RemoveTrayIcon();
                app._hwnd = IntPtr.Zero;
                Win32Api.PostQuitMessage(0);
                return IntPtr.Zero;
        }

        return Win32Api.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static IntPtr StaticKeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        var app = _instance;
        if (app is not null && nCode >= 0 && lParam != IntPtr.Zero)
        {
            int message = wParam.ToInt32();
            bool isDown = message is Win32Api.WmKeyDown or Win32Api.WmSysKeyDown;
            bool isUp = message is Win32Api.WmKeyUp or Win32Api.WmSysKeyUp;

            if (isDown || isUp)
            {
                var data = *(Win32Api.KbdLlHookStruct*)lParam;
                bool isExtended = (data.Flags & Win32Api.LlkhfExtended) != 0;
                bool isOwnInjected =
                    (data.Flags & Win32Api.LlkhfInjected) != 0 &&
                    data.ExtraInfo == Win32Api.KeyboardManagerExtraInfo;

                var rawEvent = new RawKeyEvent(
                    data.VkCode,
                    data.ScanCode,
                    isExtended,
                    isDown,
                    isOwnInjected);

                if (app._engine.ProcessHookEvent(rawEvent))
                {
                    return new IntPtr(1);
                }
            }
        }

        return Win32Api.CallNextHookEx(app?._hookHandle ?? IntPtr.Zero, nCode, wParam, lParam);
    }

    private void Cleanup()
    {
        UninstallKeyboardHook();
        RemoveTrayIcon();

        if (_trayIconHandle != IntPtr.Zero && _ownsTrayIconHandle)
        {
            Win32Api.DestroyIcon(_trayIconHandle);
            _trayIconHandle = IntPtr.Zero;
            _ownsTrayIconHandle = false;
        }

        if (_hwnd != IntPtr.Zero)
        {
            Win32Api.DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _engine.GlobalDisableChanged -= OnEngineGlobalDisableChanged;
        _configMonitor.ConfigReloaded -= ApplyConfig;
        Cleanup();
        _ipcServer.Dispose();
        _configMonitor.Dispose();
        _dispatcher.Dispose();
    }
}
