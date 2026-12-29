namespace KeyboardManager.Core.Models;

public enum RemapTargetType
{
    None = 0,
    Key = 1,
    Disable = 2,
    Command = 3
}

public enum CommandAction
{
    None = 0,

    // Input & virtual keys
    SwitchLanguage = 1,
    VirtualFunctionKey = 2,

    // Window management
    MinimizeWindow = 10,
    MaximizeOrRestoreWindow = 11,
    CloseWindow = 12,
    ToggleAlwaysOnTop = 13,

    // Clipboard & editing
    Copy = 20,
    Paste = 21,
    Cut = 22,
    SelectAll = 23,
    Undo = 24,
    Redo = 25,

    // Media & system
    MediaPlayPause = 30,
    MediaNextTrack = 31,
    MediaPrevTrack = 32,
    VolumeUp = 33,
    VolumeDown = 34,
    VolumeMute = 35,
    Screenshot = 36,
    ShowDesktop = 37,
    LockWorkstation = 38
}

public enum CommandCategory
{
    InputAndKeys,
    WindowManagement,
    ClipboardAndEditing,
    MediaAndSystem
}

public sealed record CommandDefinition(
    CommandAction Action,
    CommandCategory Category,
    string ResourceKeyTitle,
    string ResourceKeyDescription,
    bool AllowAutoRepeat,
    string IconName);

public static class CommandCatalog
{
    public static IReadOnlyList<CommandDefinition> All { get; } =
    [
        new(CommandAction.SwitchLanguage, CommandCategory.InputAndKeys, "Cmd_SwitchLanguage", "CmdDesc_SwitchLanguage", false, "Globe24"),
        new(CommandAction.VirtualFunctionKey, CommandCategory.InputAndKeys, "Cmd_VirtualFunctionKey", "CmdDesc_VirtualFunctionKey", true, "Keyboard24"),

        new(CommandAction.MinimizeWindow, CommandCategory.WindowManagement, "Cmd_MinimizeWindow", "CmdDesc_MinimizeWindow", false, "SubtractSquare24"),
        new(CommandAction.MaximizeOrRestoreWindow, CommandCategory.WindowManagement, "Cmd_MaximizeOrRestoreWindow", "CmdDesc_MaximizeOrRestoreWindow", false, "Maximize24"),
        new(CommandAction.CloseWindow, CommandCategory.WindowManagement, "Cmd_CloseWindow", "CmdDesc_CloseWindow", false, "DismissSquare24"),
        new(CommandAction.ToggleAlwaysOnTop, CommandCategory.WindowManagement, "Cmd_ToggleAlwaysOnTop", "CmdDesc_ToggleAlwaysOnTop", false, "Pin24"),

        new(CommandAction.Copy, CommandCategory.ClipboardAndEditing, "Cmd_Copy", "CmdDesc_Copy", false, "Copy24"),
        new(CommandAction.Paste, CommandCategory.ClipboardAndEditing, "Cmd_Paste", "CmdDesc_Paste", false, "ClipboardPaste24"),
        new(CommandAction.Cut, CommandCategory.ClipboardAndEditing, "Cmd_Cut", "CmdDesc_Cut", false, "Cut24"),
        new(CommandAction.SelectAll, CommandCategory.ClipboardAndEditing, "Cmd_SelectAll", "CmdDesc_SelectAll", false, "SelectAllOn24"),
        new(CommandAction.Undo, CommandCategory.ClipboardAndEditing, "Cmd_Undo", "CmdDesc_Undo", true, "ArrowUndo24"),
        new(CommandAction.Redo, CommandCategory.ClipboardAndEditing, "Cmd_Redo", "CmdDesc_Redo", true, "ArrowRedo24"),

        new(CommandAction.MediaPlayPause, CommandCategory.MediaAndSystem, "Cmd_MediaPlayPause", "CmdDesc_MediaPlayPause", false, "Play24"),
        new(CommandAction.MediaNextTrack, CommandCategory.MediaAndSystem, "Cmd_MediaNextTrack", "CmdDesc_MediaNextTrack", false, "Next24"),
        new(CommandAction.MediaPrevTrack, CommandCategory.MediaAndSystem, "Cmd_MediaPrevTrack", "CmdDesc_MediaPrevTrack", false, "Previous24"),
        new(CommandAction.VolumeUp, CommandCategory.MediaAndSystem, "Cmd_VolumeUp", "CmdDesc_VolumeUp", true, "Speaker224"),
        new(CommandAction.VolumeDown, CommandCategory.MediaAndSystem, "Cmd_VolumeDown", "CmdDesc_VolumeDown", true, "Speaker124"),
        new(CommandAction.VolumeMute, CommandCategory.MediaAndSystem, "Cmd_VolumeMute", "CmdDesc_VolumeMute", false, "SpeakerMute24"),
        new(CommandAction.Screenshot, CommandCategory.MediaAndSystem, "Cmd_Screenshot", "CmdDesc_Screenshot", false, "Screenshot24"),
        new(CommandAction.ShowDesktop, CommandCategory.MediaAndSystem, "Cmd_ShowDesktop", "CmdDesc_ShowDesktop", false, "Desktop24"),
        new(CommandAction.LockWorkstation, CommandCategory.MediaAndSystem, "Cmd_LockWorkstation", "CmdDesc_LockWorkstation", false, "LockClosed24"),
    ];

    public static CommandDefinition? Find(CommandAction action) =>
        All.FirstOrDefault(c => c.Action == action);

    public static bool AllowsAutoRepeat(CommandAction action) =>
        Find(action)?.AllowAutoRepeat ?? false;

    public static string GetLocalizedTitle(CommandAction action, bool russian) => action switch
    {
        CommandAction.SwitchLanguage => russian ? "Смена языка ввода" : "Switch input language",
        CommandAction.VirtualFunctionKey => russian ? "Новая кнопка (F13–F24)" : "New virtual key (F13–F24)",
        CommandAction.MinimizeWindow => russian ? "Свернуть окно" : "Minimize window",
        CommandAction.MaximizeOrRestoreWindow => russian ? "Развернуть / восстановить окно" : "Maximize / restore window",
        CommandAction.CloseWindow => russian ? "Закрыть окно" : "Close window",
        CommandAction.ToggleAlwaysOnTop => russian ? "Поверх всех окон" : "Toggle always on top",
        CommandAction.Copy => russian ? "Копировать (Ctrl+C)" : "Copy (Ctrl+C)",
        CommandAction.Paste => russian ? "Вставить (Ctrl+V)" : "Paste (Ctrl+V)",
        CommandAction.Cut => russian ? "Вырезать (Ctrl+X)" : "Cut (Ctrl+X)",
        CommandAction.SelectAll => russian ? "Выделить всё (Ctrl+A)" : "Select all (Ctrl+A)",
        CommandAction.Undo => russian ? "Отменить (Ctrl+Z)" : "Undo (Ctrl+Z)",
        CommandAction.Redo => russian ? "Повторить (Ctrl+Y)" : "Redo (Ctrl+Y)",
        CommandAction.MediaPlayPause => russian ? "Воспроизведение / Пауза" : "Play / Pause",
        CommandAction.MediaNextTrack => russian ? "Следующий трек" : "Next track",
        CommandAction.MediaPrevTrack => russian ? "Предыдущий трек" : "Previous track",
        CommandAction.VolumeUp => russian ? "Громкость +" : "Volume up",
        CommandAction.VolumeDown => russian ? "Громкость −" : "Volume down",
        CommandAction.VolumeMute => russian ? "Выключить звук" : "Mute audio",
        CommandAction.Screenshot => russian ? "Снимок экрана (Win+Shift+S)" : "Screenshot (Win+Shift+S)",
        CommandAction.ShowDesktop => russian ? "Свернуть все окна (Win+D)" : "Show desktop (Win+D)",
        CommandAction.LockWorkstation => russian ? "Заблокировать ПК" : "Lock workstation",
        _ => russian ? "Не выбрано" : "Not selected"
    };
}

public sealed class RemapRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool IsEnabled { get; set; } = true;
    public KeyCode SourceKey { get; set; } = KeyCode.None;
    public RemapTargetType TargetType { get; set; } = RemapTargetType.None;
    public KeyCode TargetKey { get; set; } = KeyCode.None;
    public CommandAction Command { get; set; } = CommandAction.None;

    public bool IsConfigured =>
        SourceKey != KeyCode.None &&
        TargetType switch
        {
            RemapTargetType.Disable => true,
            RemapTargetType.Key => TargetKey != KeyCode.None,
            RemapTargetType.Command => Command != CommandAction.None &&
                                       (Command != CommandAction.VirtualFunctionKey || KeyCatalog.IsVirtualFunctionKey(TargetKey)),
            _ => false
        };

    public RemapRule Clone() => new()
    {
        Id = Id,
        IsEnabled = IsEnabled,
        SourceKey = SourceKey,
        TargetType = TargetType,
        TargetKey = TargetKey,
        Command = Command
    };

    public string GetTargetDisplayName(bool russian) => TargetType switch
    {
        RemapTargetType.None => russian ? "Не выбрано" : "Not selected",
        RemapTargetType.Disable => russian ? "Выключено" : "Disabled",
        RemapTargetType.Key => KeyCatalog.GetDisplayName(TargetKey, russian),
        RemapTargetType.Command when Command == CommandAction.VirtualFunctionKey =>
            russian
                ? $"Новая кнопка ({KeyCatalog.GetDisplayName(TargetKey, false)})"
                : $"New key ({KeyCatalog.GetDisplayName(TargetKey, false)})",
        RemapTargetType.Command => CommandCatalog.GetLocalizedTitle(Command, russian),
        _ => russian ? "Не выбрано" : "Not selected"
    };
}
