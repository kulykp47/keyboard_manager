using KeyboardManager.Core.Ipc;

namespace BackgroundEngine;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        using var singleInstance = new Mutex(initiallyOwned: true, EngineIpcProtocol.EngineMutexName, out bool createdNew);
        if (!createdNew)
        {
            // BackgroundEngine is already running in the tray
            return 0;
        }

        using var app = new TrayApplication();
        return app.Run();
    }
}
