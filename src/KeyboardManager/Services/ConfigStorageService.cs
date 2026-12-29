using System.IO;
using System.Text;
using KeyboardManager.Core.Models;

namespace KeyboardManager.Services;

/// <summary>
/// Persists application configuration in %APPDATA%\KeyboardManager\config.json
/// and handles JSON import/export files.
/// </summary>
public sealed class ConfigStorageService
{
    public string ConfigDirectory { get; }
    public string ConfigFilePath { get; }

    public ConfigStorageService()
    {
        ConfigDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "KeyboardManager");
        ConfigFilePath = Path.Combine(ConfigDirectory, "config.json");
    }

    public AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigFilePath))
            {
                return AppConfig.CreateDefault();
            }

            string json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
            return ConfigSerializer.TryDeserialize(json, out var config, out _) && config is not null
                ? config
                : AppConfig.CreateDefault();
        }
        catch
        {
            return AppConfig.CreateDefault();
        }
    }

    public void Save(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        Directory.CreateDirectory(ConfigDirectory);
        string json = ConfigSerializer.Serialize(config);

        // Atomic write via temp file to prevent corrupting config on sudden shutdown
        string tempPath = ConfigFilePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, ConfigFilePath, overwrite: true);
    }

    public void ExportToFile(string filePath, AppConfig config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(config);

        string json = ConfigSerializer.Serialize(config);
        File.WriteAllText(filePath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public bool TryImportFromFile(string filePath, out AppConfig? config, out string? errorMessage)
    {
        config = null;
        errorMessage = null;

        try
        {
            if (!File.Exists(filePath))
            {
                errorMessage = "File not found.";
                return false;
            }

            string json = File.ReadAllText(filePath, Encoding.UTF8);
            return ConfigSerializer.TryDeserialize(json, out config, out errorMessage);
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }
}
