using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace TerminalJumpy;

static class MarkJump
{
    const int StepMilliseconds = 20;
    const int WaitMilliseconds = 1500;
    const int ModeSwitchMilliseconds = 120;

    public static bool TryJump(TerminalScreen screen, JumpWord word, out string failure)
    {
        failure = "";
        if (!WaitUntil(() => NativeMethods.GetForegroundWindow() == screen.Window, () => NativeMethods.SetForegroundWindow(screen.Window)))
            return Fail("Windows Terminal did not come to the front", out failure);
        if (!WaitUntil(Keyboard.AreAllKeysReleased))
            return Fail("Release all keys first", out failure);

        // The UI Automation selection comes first on purpose: Ctrl+Shift+M toggles mark mode, and in the tested cases
        // (already in mark mode, with or without a selection) Select() takes the terminal out of mark mode,
        // so the toggle then always enters it.
        if (!TrySelectFirstCharacter(screen, word, out failure)) return false;

        if (NativeMethods.GetForegroundWindow() != screen.Window) return Fail("Windows Terminal lost the focus", out failure);
        var plan = MarkCursorPlan.For(screen.ColumnOf(word), screen.ColumnCount);
        if (!Keyboard.SendChord(Key.Ctrl, Key.Shift, Key.M)) return Fail("Could not send keys", out failure);
        Thread.Sleep(ModeSwitchMilliseconds);
        if (NativeMethods.GetForegroundWindow() != screen.Window) return Fail("Windows Terminal lost the focus", out failure);
        var sent = plan switch
        {
            CursorMoves.RightThenLeft => Keyboard.SendChord(Key.Right) && Keyboard.SendChord(Key.Left),
            _ => Keyboard.SendChord(Key.Shift, Key.Left),
        };
        return sent || Fail("Could not send keys", out failure);
    }

    public static bool TrySelectFirstCharacter(TerminalScreen screen, JumpWord word, out string failure)
    {
        failure = "";
        try
        {
            var pattern = (TextPattern)screen.Control.GetCurrentPattern(TextPattern.Pattern);
            var range = pattern.RangeFromPoint(screen.CenterOfFirstCell(word));
            range.ExpandToEnclosingUnit(TextUnit.Character);
            if (range.GetText(-1).TrimEnd((char)13, (char)10) != MarkCursorPlan.FirstTextElement(word.Text))
                return Fail("The text moved; press the hotkey again", out failure);
            range.Select();
            return true;
        }
        catch (Exception error) when (error is ElementNotAvailableException or InvalidOperationException)
        {
            return Fail($"Cannot select in the terminal: {error.Message}", out failure);
        }
    }

    static bool Fail(string reason, out string failure)
    {
        failure = reason;
        return false;
    }

    static bool WaitUntil(Func<bool> condition, Action? retry = null)
    {
        for (var waited = 0; waited <= WaitMilliseconds; waited += StepMilliseconds)
        {
            if (condition()) return true;
            retry?.Invoke();
            Thread.Sleep(StepMilliseconds);
        }
        return false;
    }
}
