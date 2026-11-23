namespace TerminalJumpy;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is ["--selftest", var selfTestReport])
        {
            ApplicationConfiguration.Initialize();
            SelfTest.Run(selfTestReport);
            return;
        }

        if (args is ["--log", var logPath]) DiagnosticLog.TurnOn(logPath);

        using var startedAgain = new EventWaitHandle(false, EventResetMode.AutoReset, "TerminalJumpy.StartedAgain");
        using var singleInstance = new Mutex(true, "TerminalJumpy.SingleInstance", out var isFirstInstance);
        if (!isFirstInstance)
        {
            startedAgain.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            DiagnosticLog.Write($"unhandled: {e.Exception}");
            Toast.Display(null, $"Terminal Jumpy error: {e.Exception.Message}");
        };
        Application.Run(new TerminalJumpyContext(startedAgain));
    }
}
