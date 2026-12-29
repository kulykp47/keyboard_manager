using System.Globalization;

namespace KeyboardManager.Core.Ipc;

/// <summary>
/// Shared file paths and lightweight line-based Named Pipe protocol between BackgroundEngine and SettingsUI.
/// Zero reflection, 100% NativeAOT-safe.
/// </summary>
public static class EngineIpcProtocol
{
    public const string PipeName = "KeyboardManager.BackgroundEngine.Ipc.v1";
    public const string EngineMutexName = "Local\\KeyboardManager.BackgroundEngine.SingleInstance";
    public const string SettingsUiMutexName = "Local\\KeyboardManager.SettingsUI.SingleInstance";
    public const string SettingsUiShowEventName = "Local\\KeyboardManager.SettingsUI.ShowWindow";

    public const string BackgroundEngineExeName = "BackgroundEngine.exe";
    public const string SettingsUiExeName = "SettingsUI.exe";

    public const string CmdPing = "PING";
    public const string CmdStatus = "STATUS";
    public const string CmdReload = "RELOAD";
    public const string CmdTempPauseOn = "TEMP_PAUSE 1";
    public const string CmdTempPauseOff = "TEMP_PAUSE 0";
    public const string CmdSetPauseOn = "SET_PAUSE 1";
    public const string CmdSetPauseOff = "SET_PAUSE 0";
    public const string CmdShutdown = "SHUTDOWN";

    public static string GetConfigDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KeyboardManager");

    public static string GetConfigFilePath() =>
        Path.Combine(GetConfigDirectory(), "config.json");

    public static string FormatStatusResponse(bool paused, bool tempPaused, bool hookActive, int activeRules) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"STATUS paused={(paused ? 1 : 0)} tempPaused={(tempPaused ? 1 : 0)} hook={(hookActive ? 1 : 0)} activeRules={activeRules}");

    public static bool TryParseStatusResponse(string? line, out EngineStatusSnapshot status)
    {
        status = default;
        if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("STATUS ", StringComparison.Ordinal))
        {
            return false;
        }

        bool paused = false;
        bool tempPaused = false;
        bool hookActive = false;
        int activeRules = 0;

        foreach (string token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int eq = token.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            string key = token[..eq];
            string val = token[(eq + 1)..];
            switch (key)
            {
                case "paused":
                    paused = val == "1";
                    break;
                case "tempPaused":
                    tempPaused = val == "1";
                    break;
                case "hook":
                    hookActive = val == "1";
                    break;
                case "activeRules":
                    _ = int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out activeRules);
                    break;
            }
        }

        status = new EngineStatusSnapshot(paused, tempPaused, hookActive, activeRules);
        return true;
    }
}

public readonly record struct EngineStatusSnapshot(
    bool IsGloballyDisabled,
    bool IsTemporarilyPaused,
    bool IsHookActive,
    int ActiveRuleCount);
