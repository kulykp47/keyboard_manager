using System.Globalization;

namespace KeyboardManager.Core.Models;

/// <summary>
/// Converts between Win32 low-level hook fields, SendInput virtual-key/extended flags,
/// and human-readable localized key names.
/// </summary>
public static class KeyCatalog
{
    public static readonly KeyCode[] VirtualFunctionKeys =
    [
        KeyCode.F13, KeyCode.F14, KeyCode.F15, KeyCode.F16,
        KeyCode.F17, KeyCode.F18, KeyCode.F19, KeyCode.F20,
        KeyCode.F21, KeyCode.F22, KeyCode.F23, KeyCode.F24
    ];

    public static bool IsVirtualFunctionKey(KeyCode key) =>
        key >= KeyCode.F13 && key <= KeyCode.F24;

    /// <summary>
    /// Resolves a raw WH_KEYBOARD_LL hook event to a canonical <see cref="KeyCode"/>,
    /// accurately distinguishing Numpad Enter, left/right modifiers, and NumLock-off numpad keys.
    /// </summary>
    public static KeyCode FromHookEvent(uint vkCode, uint scanCode, bool isExtended)
    {
        if (vkCode == 0)
        {
            return KeyCode.None;
        }

        // Distinguish Main Enter vs Numpad Enter via extended flag
        if (vkCode == 0x0D)
        {
            return isExtended ? KeyCode.NumpadEnter : KeyCode.Enter;
        }

        // Fallback disambiguation if generic modifier VK is ever reported
        if (vkCode == 0x10)
        {
            return scanCode == 0x36 ? KeyCode.RShift : KeyCode.LShift;
        }

        if (vkCode == 0x11)
        {
            return isExtended ? KeyCode.RCtrl : KeyCode.LCtrl;
        }

        if (vkCode == 0x12)
        {
            return isExtended ? KeyCode.RAlt : KeyCode.LAlt;
        }

        // When NumLock is OFF, physical numpad digits report non-extended nav VKs.
        // Dedicated navigation cluster keys always have LLKHF_EXTENDED set.
        if (!isExtended)
        {
            switch (vkCode)
            {
                case 0x2D: return KeyCode.NumPad0; // VK_INSERT (non-extended) -> Numpad 0
                case 0x23: return KeyCode.NumPad1; // VK_END
                case 0x28: return KeyCode.NumPad2; // VK_DOWN
                case 0x22: return KeyCode.NumPad3; // VK_NEXT (PageDown)
                case 0x25: return KeyCode.NumPad4; // VK_LEFT
                case 0x0C: return KeyCode.NumPad5; // VK_CLEAR
                case 0x27: return KeyCode.NumPad6; // VK_RIGHT
                case 0x24: return KeyCode.NumPad7; // VK_HOME
                case 0x26: return KeyCode.NumPad8; // VK_UP
                case 0x21: return KeyCode.NumPad9; // VK_PRIOR (PageUp)
                case 0x2E: return KeyCode.Decimal; // VK_DELETE (non-extended) -> Numpad .
            }
        }

        return (KeyCode)vkCode;
    }

    /// <summary>
    /// Converts a <see cref="KeyCode"/> into the Win32 virtual key code and KEYEVENTF_EXTENDEDKEY flag for SendInput.
    /// </summary>
    public static (ushort VkCode, bool IsExtended) ToWin32Key(KeyCode key)
    {
        if (key == KeyCode.NumpadEnter)
        {
            return (0x0D, true);
        }

        ushort vk = (ushort)((int)key & 0xFF);
        bool isExtended = key is
            KeyCode.RCtrl or
            KeyCode.RAlt or
            KeyCode.LWin or
            KeyCode.RWin or
            KeyCode.Apps or
            KeyCode.Insert or
            KeyCode.Delete or
            KeyCode.Home or
            KeyCode.End or
            KeyCode.PageUp or
            KeyCode.PageDown or
            KeyCode.Left or
            KeyCode.Right or
            KeyCode.Up or
            KeyCode.Down or
            KeyCode.Divide or
            KeyCode.PrintScreen or
            KeyCode.NumLock;

        return (vk, isExtended);
    }

    public static string GetHexCode(KeyCode key)
    {
        var (vk, isExt) = ToWin32Key(key);
        return isExt ? $"0x{vk:X2} (Ext)" : $"0x{vk:X2}";
    }

    public static string GetDisplayName(KeyCode key, bool russian)
    {
        if (key == KeyCode.None)
        {
            return russian ? "Не выбрано" : "Not selected";
        }

        return key switch
        {
            KeyCode.Backspace => "Backspace",
            KeyCode.Tab => "Tab",
            KeyCode.Enter => "Enter",
            KeyCode.NumpadEnter => "Num Enter",
            KeyCode.Pause => "Pause / Break",
            KeyCode.CapsLock => "Caps Lock",
            KeyCode.Escape => "Esc",
            KeyCode.Space => russian ? "Пробел (Space)" : "Space",
            KeyCode.PageUp => "Page Up",
            KeyCode.PageDown => "Page Down",
            KeyCode.End => "End",
            KeyCode.Home => "Home",
            KeyCode.Left => russian ? "Стрелка влево (←)" : "Left Arrow (←)",
            KeyCode.Up => russian ? "Стрелка вверх (↑)" : "Up Arrow (↑)",
            KeyCode.Right => russian ? "Стрелка вправо (→)" : "Right Arrow (→)",
            KeyCode.Down => russian ? "Стрелка вниз (↓)" : "Down Arrow (↓)",
            KeyCode.PrintScreen => "Print Screen",
            KeyCode.Insert => "Insert",
            KeyCode.Delete => "Delete",

            >= KeyCode.D0 and <= KeyCode.D9 => ((char)('0' + (key - KeyCode.D0))).ToString(),
            >= KeyCode.A and <= KeyCode.Z => ((char)('A' + (key - KeyCode.A))).ToString(),

            KeyCode.LWin => russian ? "Левый Win" : "Left Win",
            KeyCode.RWin => russian ? "Правый Win" : "Right Win",
            KeyCode.Apps => russian ? "Меню (Apps)" : "Menu (Apps)",

            >= KeyCode.NumPad0 and <= KeyCode.NumPad9 => $"Num {(int)(key - KeyCode.NumPad0)}",
            KeyCode.Multiply => "Num *",
            KeyCode.Add => "Num +",
            KeyCode.Subtract => "Num -",
            KeyCode.Decimal => "Num .",
            KeyCode.Divide => "Num /",

            >= KeyCode.F1 and <= KeyCode.F24 => $"F{(int)(key - KeyCode.F1) + 1}",

            KeyCode.NumLock => "Num Lock",
            KeyCode.ScrollLock => "Scroll Lock",

            KeyCode.LShift => russian ? "Левый Shift" : "Left Shift",
            KeyCode.RShift => russian ? "Правый Shift" : "Right Shift",
            KeyCode.LCtrl => russian ? "Левый Ctrl" : "Left Ctrl",
            KeyCode.RCtrl => russian ? "Правый Ctrl" : "Right Ctrl",
            KeyCode.LAlt => russian ? "Левый Alt" : "Left Alt",
            KeyCode.RAlt => russian ? "Правый Alt" : "Right Alt",

            KeyCode.VolumeMute => russian ? "Без звука" : "Volume Mute",
            KeyCode.VolumeDown => russian ? "Громкость -" : "Volume Down",
            KeyCode.VolumeUp => russian ? "Громкость +" : "Volume Up",
            KeyCode.MediaNextTrack => russian ? "Следующий трек" : "Next Track",
            KeyCode.MediaPrevTrack => russian ? "Предыдущий трек" : "Previous Track",
            KeyCode.MediaStop => russian ? "Стоп (медиа)" : "Media Stop",
            KeyCode.MediaPlayPause => russian ? "Пуск / Пауза" : "Play / Pause",

            KeyCode.BrowserBack => russian ? "Браузер: Назад" : "Browser Back",
            KeyCode.BrowserForward => russian ? "Браузер: Вперёд" : "Browser Forward",
            KeyCode.BrowserRefresh => russian ? "Браузер: Обновить" : "Browser Refresh",
            KeyCode.BrowserStop => russian ? "Браузер: Стоп" : "Browser Stop",
            KeyCode.BrowserSearch => russian ? "Браузер: Поиск" : "Browser Search",
            KeyCode.BrowserFavorites => russian ? "Браузер: Избранное" : "Browser Favorites",
            KeyCode.BrowserHome => russian ? "Браузер: Домой" : "Browser Home",

            KeyCode.OemSemicolon => "; :",
            KeyCode.OemPlus => "= +",
            KeyCode.OemComma => ", <",
            KeyCode.OemMinus => "- _",
            KeyCode.OemPeriod => ". >",
            KeyCode.OemSlash => "/ ?",
            KeyCode.OemTilde => "` ~",
            KeyCode.OemOpenBrackets => "[ {",
            KeyCode.OemPipe => "\\ |",
            KeyCode.OemCloseBrackets => "] }",
            KeyCode.OemQuotes => "' \"",
            KeyCode.Oem102 => "\\ | (ISO)",

            _ => string.Format(CultureInfo.InvariantCulture, "VK 0x{0:X2}", (int)key & 0xFF)
        };
    }
}
