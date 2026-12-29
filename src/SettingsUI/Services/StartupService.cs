using System.IO;
using System.Runtime.InteropServices;

namespace KeyboardManager.Services;

/// <summary>
/// Manages Windows autostart by creating/removing a standard shortcut (.lnk) pointing to BackgroundEngine.exe
/// in the user's Startup folder, without modifying the Windows Registry.
/// </summary>
public sealed class StartupService
{
    private const string ShortcutFileName = "KeyboardManager.lnk";

    private static string ShortcutPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), ShortcutFileName);

    public bool IsEnabled()
    {
        try
        {
            return File.Exists(ShortcutPath);
        }
        catch
        {
            return false;
        }
    }

    public bool SetEnabled(bool enable, out string? errorMessage)
    {
        errorMessage = null;

        try
        {
            string shortcutPath = ShortcutPath;
            if (!enable)
            {
                if (File.Exists(shortcutPath))
                {
                    File.Delete(shortcutPath);
                }

                return true;
            }

            string? targetExePath = EngineIpcClient.ResolveBackgroundEnginePath();
            if (string.IsNullOrWhiteSpace(targetExePath) || !File.Exists(targetExePath))
            {
                errorMessage = "BackgroundEngine.exe not found next to SettingsUI.exe.";
                return false;
            }

            string? startupDir = Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrWhiteSpace(startupDir))
            {
                Directory.CreateDirectory(startupDir);
            }

            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
            {
                errorMessage = "Windows Script Host Shell COM object is unavailable.";
                return false;
            }

            object? shellObj = Activator.CreateInstance(shellType);
            if (shellObj is null)
            {
                errorMessage = "Failed to initialize Windows Shell shortcut creator.";
                return false;
            }

            try
            {
                dynamic shell = shellObj;
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                try
                {
                    shortcut.TargetPath = targetExePath;
                    shortcut.WorkingDirectory = Path.GetDirectoryName(targetExePath) ?? AppContext.BaseDirectory;
                    shortcut.Description = "Keyboard Manager Background Engine";
                    shortcut.IconLocation = $"{targetExePath},0";
                    shortcut.Save();
                }
                finally
                {
                    if (Marshal.IsComObject(shortcut))
                    {
                        Marshal.FinalReleaseComObject(shortcut);
                    }
                }
            }
            finally
            {
                if (Marshal.IsComObject(shellObj))
                {
                    Marshal.FinalReleaseComObject(shellObj);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }
}
