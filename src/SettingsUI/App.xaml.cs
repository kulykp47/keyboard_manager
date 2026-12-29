using System.Windows;
using KeyboardManager.Core.Ipc;
using KeyboardManager.ViewModels;

namespace KeyboardManager;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private CancellationTokenSource? _activationCts;
    private AppCoordinator? _coordinator;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, EngineIpcProtocol.SettingsUiMutexName, out bool createdNew);
        if (!createdNew)
        {
            // Bring already-running SettingsUI window to foreground and exit immediately
            try
            {
                if (EventWaitHandle.TryOpenExisting(EngineIpcProtocol.SettingsUiShowEventName, out var existingEvent))
                {
                    using (existingEvent)
                    {
                        existingEvent.Set();
                    }
                }
            }
            catch
            {
                // Ignore
            }

            Shutdown(0);
            return;
        }

        _showWindowEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            EngineIpcProtocol.SettingsUiShowEventName);
        _activationCts = new CancellationTokenSource();
        StartActivationListener(_showWindowEvent, _activationCts.Token);

        _coordinator = new AppCoordinator();
        _coordinator.Initialize();

        var mainWindow = new MainWindow(_coordinator);
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private void StartActivationListener(EventWaitHandle waitEvent, CancellationToken ct)
    {
        Task.Run(() =>
        {
            WaitHandle[] handles = [waitEvent, ct.WaitHandle];
            while (!ct.IsCancellationRequested)
            {
                int signaled = WaitHandle.WaitAny(handles);
                if (signaled != 0)
                {
                    break;
                }

                Dispatcher.BeginInvoke(() =>
                {
                    var win = MainWindow;
                    if (win is null)
                    {
                        return;
                    }

                    if (win.WindowState == WindowState.Minimized)
                    {
                        win.WindowState = WindowState.Normal;
                    }

                    win.Show();
                    win.Activate();
                    win.Topmost = true;
                    win.Topmost = false;
                    win.Focus();
                });
            }
        }, ct);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activationCts?.Cancel();
        _coordinator?.Dispose();
        _showWindowEvent?.Dispose();
        _activationCts?.Dispose();
        _singleInstanceMutex?.Dispose();

        base.OnExit(e);
    }
}
