using KeyboardManager.Core.Models;

namespace KeyboardManager.Core.Keyboard;

public sealed record VirtualKeyDefinition(
    KeyCode Key,
    string PrimaryLabel,
    string? SecondaryLabel,
    string? RussianLabel,
    double X,
    double Y,
    double Width = 1.0,
    double Height = 1.0,
    bool IsCompactText = false);

/// <summary>
/// Full-size 104-key ANSI desktop keyboard geometry in standard keycap units (1u = square key).
/// Total bounding box: 23.0u wide x 6.35u tall.
/// </summary>
public static class KeyboardLayoutModel
{
    public const double TotalUnitsWidth = 23.0;
    public const double TotalUnitsHeight = 6.35;

    public static IReadOnlyList<VirtualKeyDefinition> Standard104 { get; } = BuildStandard104();

    private static IReadOnlyList<VirtualKeyDefinition> BuildStandard104()
    {
        const double row0 = 0.0;
        const double row1 = 1.35;
        const double row2 = 2.35;
        const double row3 = 3.35;
        const double row4 = 4.35;
        const double row5 = 5.35;

        const double navX = 15.5;
        const double numX = 19.0;

        return
        [
            // ==================== Row 0: Function Row ====================
            new(KeyCode.Escape, "Esc", null, null, 0.0, row0, 1.0, 1.0, true),

            new(KeyCode.F1, "F1", null, null, 2.0, row0, 1.0, 1.0, true),
            new(KeyCode.F2, "F2", null, null, 3.0, row0, 1.0, 1.0, true),
            new(KeyCode.F3, "F3", null, null, 4.0, row0, 1.0, 1.0, true),
            new(KeyCode.F4, "F4", null, null, 5.0, row0, 1.0, 1.0, true),

            new(KeyCode.F5, "F5", null, null, 6.5, row0, 1.0, 1.0, true),
            new(KeyCode.F6, "F6", null, null, 7.5, row0, 1.0, 1.0, true),
            new(KeyCode.F7, "F7", null, null, 8.5, row0, 1.0, 1.0, true),
            new(KeyCode.F8, "F8", null, null, 9.5, row0, 1.0, 1.0, true),

            new(KeyCode.F9, "F9", null, null, 11.0, row0, 1.0, 1.0, true),
            new(KeyCode.F10, "F10", null, null, 12.0, row0, 1.0, 1.0, true),
            new(KeyCode.F11, "F11", null, null, 13.0, row0, 1.0, 1.0, true),
            new(KeyCode.F12, "F12", null, null, 14.0, row0, 1.0, 1.0, true),

            // ==================== Row 1: Number Row ====================
            new(KeyCode.OemTilde, "`", "~", "Ё", 0.0, row1),
            new(KeyCode.D1, "1", "!", null, 1.0, row1),
            new(KeyCode.D2, "2", "@", null, 2.0, row1),
            new(KeyCode.D3, "3", "#", null, 3.0, row1),
            new(KeyCode.D4, "4", "$", null, 4.0, row1),
            new(KeyCode.D5, "5", "%", null, 5.0, row1),
            new(KeyCode.D6, "6", "^", null, 6.0, row1),
            new(KeyCode.D7, "7", "&", null, 7.0, row1),
            new(KeyCode.D8, "8", "*", null, 8.0, row1),
            new(KeyCode.D9, "9", "(", null, 9.0, row1),
            new(KeyCode.D0, "0", ")", null, 10.0, row1),
            new(KeyCode.OemMinus, "-", "_", null, 11.0, row1),
            new(KeyCode.OemPlus, "=", "+", null, 12.0, row1),
            new(KeyCode.Backspace, "Backspace", null, null, 13.0, row1, 2.0, 1.0, true),

            // ==================== Row 2: QWERTY Row ====================
            new(KeyCode.Tab, "Tab", null, null, 0.0, row2, 1.5, 1.0, true),
            new(KeyCode.Q, "Q", null, "Й", 1.5, row2),
            new(KeyCode.W, "W", null, "Ц", 2.5, row2),
            new(KeyCode.E, "E", null, "У", 3.5, row2),
            new(KeyCode.R, "R", null, "К", 4.5, row2),
            new(KeyCode.T, "T", null, "Е", 5.5, row2),
            new(KeyCode.Y, "Y", null, "Н", 6.5, row2),
            new(KeyCode.U, "U", null, "Г", 7.5, row2),
            new(KeyCode.I, "I", null, "Ш", 8.5, row2),
            new(KeyCode.O, "O", null, "Щ", 9.5, row2),
            new(KeyCode.P, "P", null, "З", 10.5, row2),
            new(KeyCode.OemOpenBrackets, "[", "{", "Х", 11.5, row2),
            new(KeyCode.OemCloseBrackets, "]", "}", "Ъ", 12.5, row2),
            new(KeyCode.OemPipe, "\\", "|", null, 13.5, row2, 1.5, 1.0),

            // ==================== Row 3: Home Row ====================
            new(KeyCode.CapsLock, "Caps Lock", null, null, 0.0, row3, 1.75, 1.0, true),
            new(KeyCode.A, "A", null, "Ф", 1.75, row3),
            new(KeyCode.S, "S", null, "Ы", 2.75, row3),
            new(KeyCode.D, "D", null, "В", 3.75, row3),
            new(KeyCode.F, "F", null, "А", 4.75, row3),
            new(KeyCode.G, "G", null, "П", 5.75, row3),
            new(KeyCode.H, "H", null, "Р", 6.75, row3),
            new(KeyCode.J, "J", null, "О", 7.75, row3),
            new(KeyCode.K, "K", null, "Л", 8.75, row3),
            new(KeyCode.L, "L", null, "Д", 9.75, row3),
            new(KeyCode.OemSemicolon, ";", ":", "Ж", 10.75, row3),
            new(KeyCode.OemQuotes, "'", "\"", "Э", 11.75, row3),
            new(KeyCode.Enter, "Enter", null, null, 12.75, row3, 2.25, 1.0, true),

            // ==================== Row 4: Shift Row ====================
            new(KeyCode.LShift, "Shift", null, null, 0.0, row4, 2.25, 1.0, true),
            new(KeyCode.Z, "Z", null, "Я", 2.25, row4),
            new(KeyCode.X, "X", null, "Ч", 3.25, row4),
            new(KeyCode.C, "C", null, "С", 4.25, row4),
            new(KeyCode.V, "V", null, "М", 5.25, row4),
            new(KeyCode.B, "B", null, "И", 6.25, row4),
            new(KeyCode.N, "N", null, "Т", 7.25, row4),
            new(KeyCode.M, "M", null, "Ь", 8.25, row4),
            new(KeyCode.OemComma, ",", "<", "Б", 9.25, row4),
            new(KeyCode.OemPeriod, ".", ">", "Ю", 10.25, row4),
            new(KeyCode.OemSlash, "/", "?", ".", 11.25, row4),
            new(KeyCode.RShift, "Shift", null, null, 12.25, row4, 2.75, 1.0, true),

            // ==================== Row 5: Bottom Row ====================
            new(KeyCode.LCtrl, "Ctrl", null, null, 0.0, row5, 1.25, 1.0, true),
            new(KeyCode.LWin, "Win", null, null, 1.25, row5, 1.25, 1.0, true),
            new(KeyCode.LAlt, "Alt", null, null, 2.5, row5, 1.25, 1.0, true),
            new(KeyCode.Space, "Space", null, null, 3.75, row5, 6.25, 1.0, true),
            new(KeyCode.RAlt, "Alt", null, null, 10.0, row5, 1.25, 1.0, true),
            new(KeyCode.RWin, "Win", null, null, 11.25, row5, 1.25, 1.0, true),
            new(KeyCode.Apps, "Menu", null, null, 12.5, row5, 1.25, 1.0, true),
            new(KeyCode.RCtrl, "Ctrl", null, null, 13.75, row5, 1.25, 1.0, true),

            // ==================== Navigation Cluster ====================
            new(KeyCode.PrintScreen, "PrtSc", null, null, navX + 0.0, row0, 1.0, 1.0, true),
            new(KeyCode.ScrollLock, "ScrLk", null, null, navX + 1.0, row0, 1.0, 1.0, true),
            new(KeyCode.Pause, "Pause", null, null, navX + 2.0, row0, 1.0, 1.0, true),

            new(KeyCode.Insert, "Ins", null, null, navX + 0.0, row1, 1.0, 1.0, true),
            new(KeyCode.Home, "Home", null, null, navX + 1.0, row1, 1.0, 1.0, true),
            new(KeyCode.PageUp, "PgUp", null, null, navX + 2.0, row1, 1.0, 1.0, true),

            new(KeyCode.Delete, "Del", null, null, navX + 0.0, row2, 1.0, 1.0, true),
            new(KeyCode.End, "End", null, null, navX + 1.0, row2, 1.0, 1.0, true),
            new(KeyCode.PageDown, "PgDn", null, null, navX + 2.0, row2, 1.0, 1.0, true),

            new(KeyCode.Up, "↑", null, null, navX + 1.0, row4),
            new(KeyCode.Left, "←", null, null, navX + 0.0, row5),
            new(KeyCode.Down, "↓", null, null, navX + 1.0, row5),
            new(KeyCode.Right, "→", null, null, navX + 2.0, row5),

            // ==================== Numpad Cluster ====================
            new(KeyCode.NumLock, "Num", null, null, numX + 0.0, row1, 1.0, 1.0, true),
            new(KeyCode.Divide, "/", null, null, numX + 1.0, row1),
            new(KeyCode.Multiply, "*", null, null, numX + 2.0, row1),
            new(KeyCode.Subtract, "-", null, null, numX + 3.0, row1),

            new(KeyCode.NumPad7, "7", "Home", null, numX + 0.0, row2),
            new(KeyCode.NumPad8, "8", "↑", null, numX + 1.0, row2),
            new(KeyCode.NumPad9, "9", "PgUp", null, numX + 2.0, row2),
            new(KeyCode.Add, "+", null, null, numX + 3.0, row2, 1.0, 2.0),

            new(KeyCode.NumPad4, "4", "←", null, numX + 0.0, row3),
            new(KeyCode.NumPad5, "5", null, null, numX + 1.0, row3),
            new(KeyCode.NumPad6, "6", "→", null, numX + 2.0, row3),

            new(KeyCode.NumPad1, "1", "End", null, numX + 0.0, row4),
            new(KeyCode.NumPad2, "2", "↓", null, numX + 1.0, row4),
            new(KeyCode.NumPad3, "3", "PgDn", null, numX + 2.0, row4),
            new(KeyCode.NumpadEnter, "Enter", null, null, numX + 3.0, row4, 1.0, 2.0, true),

            new(KeyCode.NumPad0, "0", "Ins", null, numX + 0.0, row5, 2.0, 1.0),
            new(KeyCode.Decimal, ".", "Del", null, numX + 2.0, row5),
        ];
    }
}
