namespace TerminalJumpy;

sealed class Toast : Form
{
    const int VisibleMilliseconds = 1500;
    const int ScreenMargin = 16;

    Toast(string message)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        // No TopMost property: WinForms applies it with SetWindowPos without SWP_NOACTIVATE, which takes the focus.
        // WS_EX_TOPMOST in CreateParams keeps the toast on top instead.
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(40, 40, 40);
        Padding = new Padding(12, 8, 12, 8);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Controls.Add(new Label
        {
            Text = message,
            ForeColor = Color.White,
            AutoSize = true,
            Font = new Font("Segoe UI", 10f),
        });
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WsExTopmost = 0x00000008;
            const int WsExToolWindow = 0x00000080;
            const int WsExNoActivate = 0x08000000;
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExTopmost | WsExToolWindow | WsExNoActivate;
            return parameters;
        }
    }

    public static void Display(Rectangle? terminalBounds, string message)
    {
        var toast = new Toast(message);
        var area = terminalBounds ?? Screen.PrimaryScreen!.WorkingArea;
        toast.CreateControl();
        var size = toast.PreferredSize;
        toast.Location = new Point(area.Right - size.Width - ScreenMargin, area.Bottom - size.Height - ScreenMargin);
        toast.Show();

        var timer = new System.Windows.Forms.Timer { Interval = VisibleMilliseconds };
        timer.Tick += (_, _) =>
        {
            timer.Dispose();
            toast.Close();
        };
        timer.Start();
    }
}
