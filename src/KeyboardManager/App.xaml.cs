using System.Windows;
using KeyboardManager.ViewModels;

namespace KeyboardManager;

public partial class App : Application
{
    private AppCoordinator? _coordinator;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _coordinator = new AppCoordinator();
        _coordinator.Initialize();

        var mainWindow = new MainWindow(_coordinator);
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _coordinator?.Dispose();
        base.OnExit(e);
    }
}
