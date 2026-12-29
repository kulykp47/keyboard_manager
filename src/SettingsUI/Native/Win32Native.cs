using System.Runtime.InteropServices;

namespace KeyboardManager.Native;

internal static class Win32Native
{
    public const int WhKeyboardLl = 13;

    public const int WmKeyDown = 0x0100;
    public const int WmKeyUp = 0x0101;
    public const int WmSysKeyDown = 0x0104;
    public const int WmSysKeyUp = 0x0105;

    public const uint LlkhfExtended = 0x01;
    public const uint LlkhfInjected = 0x10;

    /// <summary>
    /// Matches BackgroundEngine's KEYBDINPUT.dwExtraInfo marker so SettingsUI's keyboard tester
    /// ignores synthetic keystrokes injected by BackgroundEngine.
    /// </summary>
    public static readonly UIntPtr KeyboardManagerExtraInfo = new(0x4B4D4752UL);

    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc callback, IntPtr moduleHandle, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hookHandle, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? moduleName);
}
