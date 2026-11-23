using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TerminalJumpy;

static class NativeMethods
{
    public const int WmHotkey = 0x0312;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModNoRepeat = 0x4000;
    public const uint VkReturn = 0x0D;

    const uint EventSystemForeground = 0x0003;
    const uint WinEventOutOfContext = 0x0000;

    public delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint thread, uint time);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(IntPtr window, int id);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc callback, uint processId, uint threadId, uint flags);

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr hook);

    public static IntPtr WatchForegroundChanges(WinEventProc callback) =>
        SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, callback, 0, 0, WinEventOutOfContext);

    public static uint ProcessIdOf(IntPtr window)
    {
        GetWindowThreadProcessId(window, out var processId);
        return processId;
    }

    public static bool IsWindowsTerminal(IntPtr window)
    {
        if (window == IntPtr.Zero) return false;
        try
        {
            using var process = Process.GetProcessById((int)ProcessIdOf(window));
            return process.ProcessName.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
