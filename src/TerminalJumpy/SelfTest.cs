using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace TerminalJumpy;

static class SelfTest
{
    const string WindowTitle = "JumpyTest";
    const string TerminalWindowClass = "CASCADIA_HOSTING_WINDOW_CLASS";

    delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    public static void Run(string reportPath)
    {
        var report = new List<string>();
        var window = OpenTestWindow();
        if (window == IntPtr.Zero)
        {
            System.IO.File.WriteAllLines(reportPath, ["ABORT: test window not found"]);
            return;
        }
        try
        {
            testWindow = window;
            Thread.Sleep(3500);
            var screen = TerminalReader.Read(window);
            report.Add($"columns {screen.ColumnCount}, rows {screen.Rows.Count}, row lengths {string.Join(",", screen.Rows.Take(6).Select(row => row.Text.Length))}");
            report.AddRange(screen.Rows.Take(6).Select(row => "  |" + row.Text.TrimEnd()));
            var words = JumpLabels.FindWords(screen.Rows);
            var charlie = words.First(candidate => candidate.Text == "charlie");
            report.Add(Scenario(screen, charlie, "A already in mark mode, 2 chars selected", () => { Press(Key.Ctrl, Key.Shift, Key.M); Press(Key.Shift, Key.Right); Press(Key.Shift, Key.Right); }));
            report.Add(Scenario(screen, charlie, "B already in mark mode, nothing selected", () => Press(Key.Ctrl, Key.Shift, Key.M)));
            report.Add(Scenario(screen, charlie, "C UIA selection present, not in mark mode", () => MarkJump.TrySelectFirstCharacter(screen, words.First(candidate => candidate.Text == "bravo"), out _)));
            var alphaWord = words.First(candidate => candidate.Text == "alpha");
            report.Add(Scenario(screen, alphaWord, "D jump again right after a jump, then select a bit", () => { MarkJump.TryJump(screen, charlie, out _); Press(Key.Shift, Key.Right); Press(Key.Shift, Key.Right); }));
            report.Add(Scenario(screen, charlie, "E mark mode with 2 chars selected while another window has the focus", () =>
            {
                Press(Key.Ctrl, Key.Shift, Key.M); Press(Key.Shift, Key.Right); Press(Key.Shift, Key.Right);
                using var other = new Form { TopMost = true, Width = 200, Height = 100 };
                other.Show(); other.Activate(); Thread.Sleep(500); Application.DoEvents();
                report.Add($"    focus moved away: foreground is test window = {NativeMethods.GetForegroundWindow() == testWindow}; state: {Describe(screen)}");
                other.Close();
            }));
            foreach (var text in new[] { "alpha", "charlie", "Z", "echo", "foxtrot", "delta" })
            {
                var word = words.FirstOrDefault(candidate => candidate.Text == text);
                report.Add(word is null ? $"{text}: word not found" : CheckJump(screen, word));
            }
        }
        catch (Exception error)
        {
            report.Add("EXCEPTION " + error);
        }
        finally
        {
            Press(Key.Escape); Press(Key.Escape);
            PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
        }
        System.IO.File.WriteAllLines(reportPath, report);
    }

    static IntPtr testWindow;

    static string Describe(TerminalScreen screen)
    {
        var pattern = (TextPattern)screen.Control.GetCurrentPattern(TextPattern.Pattern);
        var ranges = pattern.GetSelection();
        return $"count={ranges.Length} text=[{string.Join("|", ranges.Select(range => range.GetText(-1).Replace("\r", "\r").Replace("\n", "\n")))}] rects=[{string.Join("|", ranges.Select(range => string.Join("/", range.GetBoundingRectangles().Select(rect => $"{rect.X:0},{rect.Y:0},{rect.Width:0}"))))}]";
    }

    static string Scenario(TerminalScreen screen, JumpWord word, string name, Action prepare)
    {
        Press(Key.Escape); Press(Key.Escape);
        prepare();
        Thread.Sleep(300);
        var before = Describe(screen);
        return $"[{name}] state before jump: {before}\n    " + CheckJump(screen, word, resetFirst: false);
    }
    static string CheckJump(TerminalScreen screen, JumpWord word, bool resetFirst = true)
    {
        if (resetFirst) { Press(Key.Escape); Press(Key.Escape); }
        var jumped = MarkJump.TryJump(screen, word, out var failure);
        if (!jumped) return $"{word.Text}: jump stopped: {failure}";
        Thread.Sleep(300);
        var pattern = (TextPattern)screen.Control.GetCurrentPattern(TextPattern.Pattern);
        var selectedAfterJump = pattern.GetSelection().Sum(range => range.GetText(-1).Length);
        if (NativeMethods.GetForegroundWindow() != screen.Window) return $"{word.Text}: not foreground for the check";
        Press(Key.Shift, Key.Right);
        Thread.Sleep(300);
        var selectedAfterShiftRight = string.Concat(pattern.GetSelection().Select(range => range.GetText(-1)));
        var firstCharacter = MarkCursorPlan.FirstTextElement(word.Text);
        var verdict = selectedAfterJump == 0 && selectedAfterShiftRight == firstCharacter ? "OK" : "FAIL";
        return $"{word.Text} (column {screen.ColumnOf(word)}, plan {MarkCursorPlan.For(screen.ColumnOf(word), screen.ColumnCount)}): {verdict}; selected after jump={selectedAfterJump}, after Shift+Right='{selectedAfterShiftRight}'";
    }

    static void Press(params Key[] keys)
    {
        for (var attempt = 0; attempt < 10 && NativeMethods.GetForegroundWindow() != testWindow; attempt++)
        {
            NativeMethods.SetForegroundWindow(testWindow);
            Thread.Sleep(100);
        }
        if (NativeMethods.GetForegroundWindow() != testWindow) throw new InvalidOperationException("ABORT: test window is not foreground");
        Keyboard.SendChord(keys);
        Thread.Sleep(250);
    }

    static IntPtr OpenTestWindow()
    {
        var before = TerminalWindows().ToHashSet();
        var script = "$w=$Host.UI.RawUI.WindowSize.Width; 'alpha bravo','charlie delta',(' '*($w-1)+'Z'),'echo foxtrot' | Write-Host";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        Process.Start(new ProcessStartInfo("wt.exe",
            $"-w new --title {WindowTitle} --suppressApplicationTitle powershell -NoExit -EncodedCommand {encoded}") { UseShellExecute = true });
        for (var attempt = 0; attempt < 100; attempt++)
        {
            Thread.Sleep(200);
            var found = TerminalWindows().FirstOrDefault(window => !before.Contains(window) && TextOf(window) == WindowTitle);
            if (found != IntPtr.Zero) return found;
        }
        return IntPtr.Zero;
    }

    static List<IntPtr> TerminalWindows()
    {
        var windows = new List<IntPtr>();
        EnumWindows((window, _) =>
        {
            var className = new StringBuilder(256);
            GetClassName(window, className, 256);
            if (className.ToString() == TerminalWindowClass) windows.Add(window);
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    static string TextOf(IntPtr window)
    {
        var text = new StringBuilder(256);
        GetWindowText(window, text, 256);
        return text.ToString();
    }
}
