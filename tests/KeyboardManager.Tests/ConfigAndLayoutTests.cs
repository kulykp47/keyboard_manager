using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using KeyboardManager.Core.Keyboard;
using KeyboardManager.Core.Models;
using Xunit;

namespace KeyboardManager.Tests;

public sealed class ConfigAndLayoutTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "KeyboardManager.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate KeyboardManager.sln root directory.");
    }

    [Fact]
    public void ConfigSerializer_RoundTripsAllRuleTypesAndSettings()
    {
        var original = new AppConfig
        {
            Theme = AppThemePreference.Light,
            Language = AppLanguagePreference.Russian,
            GlobalDisable = true,
            Rules =
            [
                new RemapRule { SourceKey = KeyCode.Tab, TargetType = RemapTargetType.Key, TargetKey = KeyCode.LShift },
                new RemapRule { SourceKey = KeyCode.CapsLock, TargetType = RemapTargetType.Disable },
                new RemapRule { SourceKey = KeyCode.ScrollLock, TargetType = RemapTargetType.Command, Command = CommandAction.SwitchLanguage },
                new RemapRule
                {
                    SourceKey = KeyCode.Pause,
                    TargetType = RemapTargetType.Command,
                    Command = CommandAction.VirtualFunctionKey,
                    TargetKey = KeyCode.F15
                }
            ]
        };

        string json = ConfigSerializer.Serialize(original);
        Assert.True(ConfigSerializer.TryDeserialize(json, out var restored, out var error), error);
        Assert.NotNull(restored);

        Assert.Equal(AppThemePreference.Light, restored.Theme);
        Assert.Equal(AppLanguagePreference.Russian, restored.Language);
        Assert.True(restored.GlobalDisable);
        Assert.Equal(4, restored.Rules.Count);
        Assert.Equal(KeyCode.LShift, restored.Rules[0].TargetKey);
        Assert.Equal(RemapTargetType.Disable, restored.Rules[1].TargetType);
        Assert.Equal(CommandAction.SwitchLanguage, restored.Rules[2].Command);
        Assert.Equal(KeyCode.F15, restored.Rules[3].TargetKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{invalid json")]
    [InlineData("null")]
    [InlineData("{\"schemaVersion\": 999}")]
    public void ConfigSerializer_RejectsMalformedOrUnsupportedConfig(string input)
    {
        Assert.False(ConfigSerializer.TryDeserialize(input, out var config, out var error));
        Assert.Null(config);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void KeyboardLayout_Standard104_Has104UniqueNonOverlappingKeysWithinBounds()
    {
        var keys = KeyboardLayoutModel.Standard104;
        Assert.Equal(104, keys.Count);
        Assert.Equal(104, keys.Select(k => k.Key).Distinct().Count());

        const double eps = 1e-6;
        foreach (var k in keys)
        {
            Assert.True(k.X >= -eps && k.Y >= -eps, $"Key {k.Key} has negative position.");
            Assert.True(k.X + k.Width <= KeyboardLayoutModel.TotalUnitsWidth + eps, $"Key {k.Key} exceeds width.");
            Assert.True(k.Y + k.Height <= KeyboardLayoutModel.TotalUnitsHeight + eps, $"Key {k.Key} exceeds height.");
        }

        for (int i = 0; i < keys.Count; i++)
        {
            for (int j = i + 1; j < keys.Count; j++)
            {
                var a = keys[i];
                var b = keys[j];
                bool overlapsX = a.X < b.X + b.Width - eps && b.X < a.X + a.Width - eps;
                bool overlapsY = a.Y < b.Y + b.Height - eps && b.Y < a.Y + a.Height - eps;
                Assert.False(overlapsX && overlapsY, $"Keys {a.Key} and {b.Key} overlap.");
            }
        }
    }

    [Fact]
    public void EngineIpcProtocol_StatusRoundTripsCorrectly()
    {
        string line = KeyboardManager.Core.Ipc.EngineIpcProtocol.FormatStatusResponse(
            paused: true,
            tempPaused: true,
            hookActive: true,
            activeRules: 7);

        Assert.True(KeyboardManager.Core.Ipc.EngineIpcProtocol.TryParseStatusResponse(line, out var parsed));
        Assert.True(parsed.IsGloballyDisabled);
        Assert.True(parsed.IsTemporarilyPaused);
        Assert.True(parsed.IsHookActive);
        Assert.Equal(7, parsed.ActiveRuleCount);
    }

    [Fact]
    public void LocalizationDictionaries_RuAndEnHaveIdenticalNonEmptyKeys()
    {
        string root = FindRepoRoot();
        string ruPath = Path.Combine(root, "src", "SettingsUI", "Resources", "Strings.ru.xaml");
        string enPath = Path.Combine(root, "src", "SettingsUI", "Resources", "Strings.en.xaml");

        var ruKeys = ReadStringDictionary(ruPath);
        var enKeys = ReadStringDictionary(enPath);

        Assert.Equal("Клавишу", ruKeys["Str_Remap_Word_Key"]);

        var missingInEn = ruKeys.Keys.Except(enKeys.Keys).ToList();
        var missingInRu = enKeys.Keys.Except(ruKeys.Keys).ToList();

        Assert.Empty(missingInEn);
        Assert.Empty(missingInRu);

        foreach (var kv in ruKeys)
        {
            Assert.False(string.IsNullOrWhiteSpace(kv.Value), $"Russian value empty for {kv.Key}");
        }

        foreach (var kv in enKeys)
        {
            Assert.False(string.IsNullOrWhiteSpace(kv.Value), $"English value empty for {kv.Key}");
        }

        // Ensure every CommandCatalog resource key exists in localization dictionaries
        foreach (var cmd in CommandCatalog.All)
        {
            Assert.True(ruKeys.ContainsKey(cmd.ResourceKeyTitle), $"Missing title key {cmd.ResourceKeyTitle}");
            Assert.True(ruKeys.ContainsKey(cmd.ResourceKeyDescription), $"Missing desc key {cmd.ResourceKeyDescription}");
        }
    }

    [Fact]
    public void WpfUiSymbols_AllReferencedIconsExistInSymbolRegularEnum()
    {
        string root = FindRepoRoot();
        string wpfUiDll = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".nuget", "packages", "wpf-ui", "4.2.0", "lib", "net10.0-windows7.0", "Wpf.Ui.dll");

        Assert.True(File.Exists(wpfUiDll), $"Expected Wpf.Ui.dll at {wpfUiDll}");

        var validSymbols = ReadEnumFieldNames(wpfUiDll, "Wpf.Ui.Controls", "SymbolRegular");
        Assert.NotEmpty(validSymbols);

        // 1) Check every CommandCatalog icon name
        var missingIcons = new List<string>();
        foreach (var cmd in CommandCatalog.All)
        {
            if (!validSymbols.Contains(cmd.IconName))
            {
                missingIcons.Add($"CommandCatalog.{cmd.Action} -> {cmd.IconName}");
            }
        }

        // 2) Check every XAML SymbolIcon reference across the SettingsUI WPF project
        string wpfDir = Path.Combine(root, "src", "SettingsUI");
        var symbolRegex = new Regex(@"(?:\{ui:SymbolIcon\s+([A-Za-z0-9_]+)\}|Symbol=""([A-Za-z0-9_]+)"")", RegexOptions.Compiled);
        foreach (string xamlFile in Directory.EnumerateFiles(wpfDir, "*.xaml", SearchOption.AllDirectories))
        {
            string content = File.ReadAllText(xamlFile);
            foreach (Match match in symbolRegex.Matches(content))
            {
                string sym = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                if (!validSymbols.Contains(sym))
                {
                    missingIcons.Add($"{Path.GetFileName(xamlFile)} -> {sym}");
                }
            }
        }

        Assert.True(missingIcons.Count == 0, "Invalid WPF-UI SymbolRegular icons:\n" + string.Join("\n", missingIcons));
    }

    private static Dictionary<string, string> ReadStringDictionary(string path)
    {
        var doc = XDocument.Load(path);
        XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var elem in doc.Root!.Elements())
        {
            var keyAttr = elem.Attribute(xNs + "Key");
            if (keyAttr is not null)
            {
                result[keyAttr.Value] = elem.Value;
            }
        }
        return result;
    }

    private static HashSet<string> ReadEnumFieldNames(string assemblyPath, string targetNamespace, string targetTypeName)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var peReader = new PEReader(stream);
        var mdReader = peReader.GetMetadataReader();

        foreach (var typeHandle in mdReader.TypeDefinitions)
        {
            var typeDef = mdReader.GetTypeDefinition(typeHandle);
            if (mdReader.GetString(typeDef.Namespace) == targetNamespace &&
                mdReader.GetString(typeDef.Name) == targetTypeName)
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var fieldHandle in typeDef.GetFields())
                {
                    var fieldDef = mdReader.GetFieldDefinition(fieldHandle);
                    names.Add(mdReader.GetString(fieldDef.Name));
                }
                return names;
            }
        }

        return [];
    }
}
