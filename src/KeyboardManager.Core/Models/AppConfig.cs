using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeyboardManager.Core.Models;

public enum AppThemePreference
{
    System = 0,
    Light = 1,
    Dark = 2
}

public enum AppLanguagePreference
{
    System = 0,
    Russian = 1,
    English = 2
}

public sealed class AppConfig
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public AppThemePreference Theme { get; set; } = AppThemePreference.System;
    public AppLanguagePreference Language { get; set; } = AppLanguagePreference.System;
    public bool GlobalDisable { get; set; } = false;
    public List<RemapRule> Rules { get; set; } = [];

    public static AppConfig CreateDefault() => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        Theme = AppThemePreference.System,
        Language = AppLanguagePreference.System,
        GlobalDisable = false,
        Rules = []
    };

    public AppConfig Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Theme = Theme,
        Language = Language,
        GlobalDisable = GlobalDisable,
        Rules = Rules.Select(r => r.Clone()).ToList()
    };
}

/// <summary>
/// Source-generated System.Text.Json context for 100% NativeAOT compatibility without runtime reflection.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppConfig))]
[JsonSerializable(typeof(RemapRule))]
[JsonSerializable(typeof(List<RemapRule>))]
public partial class AppConfigJsonContext : JsonSerializerContext
{
}

public static class ConfigSerializer
{
    private static readonly AppConfigJsonContext RelaxedContext = new(new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });

    public static string Serialize(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return JsonSerializer.Serialize(config, RelaxedContext.AppConfig);
    }

    public static bool TryDeserialize(string json, out AppConfig? config, out string? errorMessage)
    {
        config = null;
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            errorMessage = "Empty configuration content.";
            return false;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig);
            if (parsed is null)
            {
                errorMessage = "Configuration JSON resolved to null.";
                return false;
            }

            if (parsed.SchemaVersion <= 0 || parsed.SchemaVersion > AppConfig.CurrentSchemaVersion)
            {
                errorMessage = $"Unsupported configuration schema version: {parsed.SchemaVersion}.";
                return false;
            }

            if (!Enum.IsDefined(parsed.Theme))
            {
                parsed.Theme = AppThemePreference.System;
            }

            if (!Enum.IsDefined(parsed.Language))
            {
                parsed.Language = AppLanguagePreference.System;
            }

            parsed.Rules ??= [];
            var seenIds = new HashSet<Guid>();
            var cleanedRules = new List<RemapRule>(parsed.Rules.Count);
            foreach (var rule in parsed.Rules)
            {
                if (rule is null)
                {
                    continue;
                }

                if (rule.Id == Guid.Empty || !seenIds.Add(rule.Id))
                {
                    rule.Id = Guid.NewGuid();
                    seenIds.Add(rule.Id);
                }

                if (!Enum.IsDefined(rule.TargetType))
                {
                    rule.TargetType = RemapTargetType.None;
                }

                if (!Enum.IsDefined(rule.Command))
                {
                    rule.Command = CommandAction.None;
                }

                cleanedRules.Add(rule);
            }

            parsed.Rules = cleanedRules;
            config = parsed;
            return true;
        }
        catch (JsonException ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }
}
