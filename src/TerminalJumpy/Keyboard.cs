using System.Runtime.InteropServices;

namespace TerminalJumpy;

public readonly record struct Key(ushort VirtualKey, bool IsExtended = false)
{
    public static readonly Key Ctrl = new(0x11);
    public static readonly Key Shift = new(0x10);
    public static readonly Key M = new('M');
    public static readonly Key Left = new(0x25, true);
    public static readonly Key Right = new(0x27, true);
    public static readonly Key Escape = new(0x1B);
}

static class Keyboard
{
    const uint InputKeyboard = 1;
    const uint KeyUpFlag = 0x0002;
    const uint ExtendedFlag = 0x0001;

    static readonly ushort[] ModifierKeys = [0x10, 0x11, 0x12, 0x5B, 0x5C];

    [StructLayout(LayoutKind.Sequential)]
    struct KeyboardInput
    {
        public ushort VirtualKey, ScanCode;
        public uint Flags, Time;
        public IntPtr ExtraInfo;
    }

    // The union holds a MOUSEINPUT too, so the struct must be 40 bytes on x64 or SendInput rejects it.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public KeyboardInput Keyboard;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int virtualKey);

    public static bool AreAllKeysReleased()
    {
        foreach (var modifier in ModifierKeys)
            if (IsDown(modifier)) return false;
        for (int letter = 'A'; letter <= 'Z'; letter++)
            if (IsDown(letter)) return false;
        return !IsDown(0x0D) && !IsDown(0x20) && !IsDown(0x08);
    }

    static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    public static bool SendChord(params Key[] keys)
    {
        var inputs = keys.Select(key => Make(key, isUp: false))
            .Concat(keys.Reverse().Select(key => Make(key, isUp: true)))
            .ToArray();
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    }

    static Input Make(Key key, bool isUp) => new()
    {
        Type = InputKeyboard,
        Keyboard = new KeyboardInput
        {
            VirtualKey = key.VirtualKey,
            Flags = (key.IsExtended ? ExtendedFlag : 0) | (isUp ? KeyUpFlag : 0),
        },
    };
}
