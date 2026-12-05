namespace TerminalJumpy;

sealed class TerminalJumpyContext : ApplicationContext
{
    const int HotkeyId = 1;

    readonly HotkeyWindow hotkeyWindow = new();
    readonly NotifyIcon trayIcon;
    readonly NativeMethods.WinEventProc foregroundChanged;
    readonly IntPtr foregroundHook;
    readonly System.Windows.Forms.Timer foregroundRecheck = new() { Interval = 100 };
    readonly RegisteredWaitHandle startedAgainWait;
    bool isHotkeyRegistered;
    JumpOverlay? overlay;

    public TerminalJumpyContext(EventWaitHandle startedAgain)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        trayIcon = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "Terminal Jumpy: Ctrl+Shift+Enter in Windows Terminal",
            ContextMenuStrip = menu,
            Visible = true,
        };

        hotkeyWindow.HotkeyPressed += OnHotkey;
        // The Alt+Tab switcher reports itself in front just after the window you switched to, so the event's window can be stale; ask Windows now and once more a moment later.
        foregroundRecheck.Tick += (_, _) =>
        {
            foregroundRecheck.Stop();
            UpdateHotkey(NativeMethods.GetForegroundWindow());
        };
        // Kept in a field: the native hook calls this delegate, so the garbage collector must not free it.
        foregroundChanged = (_, _, _, _, _, _, _) =>
        {
            UpdateHotkey(NativeMethods.GetForegroundWindow());
            foregroundRecheck.Stop();
            foregroundRecheck.Start();
        };
        foregroundHook = NativeMethods.WatchForegroundChanges(foregroundChanged);
        UpdateHotkey(NativeMethods.GetForegroundWindow());

        // Creating the menu installed the WinForms context, so the toast can be posted back to this thread.
        var uiThread = SynchronizationContext.Current!;
        startedAgainWait = ThreadPool.RegisterWaitForSingleObject(startedAgain,
            (_, _) => uiThread.Post(_ => Toast.Display(null, "Terminal Jumpy is already running"), null),
            null, Timeout.Infinite, executeOnlyOnce: false);
        Toast.Display(null, "Terminal Jumpy is running. Press Ctrl+Shift+Enter in Windows Terminal.");
    }

    static Icon LoadAppIcon()
    {
        using var stream = typeof(TerminalJumpyContext).Assembly.GetManifestResourceStream("terminal-jumpy.ico")!;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    // The hotkey exists only while Windows Terminal or one of our windows is in front, so other apps keep Ctrl+Shift+Enter.
    void UpdateHotkey(IntPtr foreground)
    {
        var isTerminal = NativeMethods.IsWindowsTerminal(foreground);
        var isOurs = NativeMethods.ProcessIdOf(foreground) == Environment.ProcessId;
        var shouldOwnHotkey = isTerminal || isOurs;
        DiagnosticLog.Write($"foreground {foreground} terminal={isTerminal} ours={isOurs} registered={isHotkeyRegistered}");
        if (shouldOwnHotkey && !isHotkeyRegistered)
        {
            isHotkeyRegistered = NativeMethods.RegisterHotKey(hotkeyWindow.Handle, HotkeyId,
                NativeMethods.ModControl | NativeMethods.ModShift | NativeMethods.ModNoRepeat, NativeMethods.VkReturn);
            DiagnosticLog.Write($"  register -> {isHotkeyRegistered} (error {System.Runtime.InteropServices.Marshal.GetLastWin32Error()})");
            if (!isHotkeyRegistered)
                trayIcon.ShowBalloonTip(3000, "Terminal Jumpy", "Ctrl+Shift+Enter is taken by another app.", ToolTipIcon.Warning);
        }
        else if (!shouldOwnHotkey && isHotkeyRegistered)
        {
            NativeMethods.UnregisterHotKey(hotkeyWindow.Handle, HotkeyId);
            isHotkeyRegistered = false;
            DiagnosticLog.Write("  unregistered");
        }
    }

    void OnHotkey()
    {
        DiagnosticLog.Write($"hotkey, overlay open={overlay is not null}");
        if (overlay is not null)
        {
            overlay.Cancel();
            return;
        }

        var terminalWindow = NativeMethods.GetForegroundWindow();
        if (!NativeMethods.IsWindowsTerminal(terminalWindow))
        {
            DiagnosticLog.Write($"  foreground {terminalWindow} is not Windows Terminal");
            return;
        }

        TerminalScreen screen;
        try
        {
            screen = TerminalReader.Read(terminalWindow);
            DiagnosticLog.Write($"  read {screen.Rows.Count} rows, bounds {screen.Bounds}");
        }
        catch (Exception error)
        {
            DiagnosticLog.Write($"  read failed: {error}");
            Toast.Display(null, $"Cannot read the terminal: {error.Message}");
            return;
        }

        var words = JumpLabels.FindWords(screen.Rows);
        if (words.Count == 0)
        {
            Toast.Display(screen.Bounds, "No words to label");
            return;
        }

        overlay = new JumpOverlay(screen, words);
        overlay.FormClosed += (_, _) =>
        {
            var pickedWord = overlay.PickedWord;
            overlay = null;
            if (pickedWord is null)
            {
                var isBack = NativeMethods.SetForegroundWindow(screen.Window);
                DiagnosticLog.Write($"overlay cancelled, terminal back in front={isBack}");
                return;
            }
            var jumped = MarkJump.TryJump(screen, pickedWord, out var failure);
            DiagnosticLog.Write($"jump to '{pickedWord.Text}' -> {(jumped ? "ok" : failure)}");
            if (!jumped) Toast.Display(screen.Bounds, failure);
        };
        overlay.Show();
        overlay.Activate();
    }

    protected override void ExitThreadCore()
    {
        if (isHotkeyRegistered) NativeMethods.UnregisterHotKey(hotkeyWindow.Handle, HotkeyId);
        NativeMethods.UnhookWinEvent(foregroundHook);
        foregroundRecheck.Dispose();
        startedAgainWait.Unregister(null);
        hotkeyWindow.DestroyHandle();
        trayIcon.Visible = false;
        trayIcon.Dispose();
        base.ExitThreadCore();
    }

    sealed class HotkeyWindow : NativeWindow
    {
        public event Action? HotkeyPressed;

        public HotkeyWindow() => CreateHandle(new CreateParams());

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmHotkey) HotkeyPressed?.Invoke();
            base.WndProc(ref message);
        }
    }
}
