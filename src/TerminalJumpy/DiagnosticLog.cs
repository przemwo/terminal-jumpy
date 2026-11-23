namespace TerminalJumpy;

// Off unless the app starts with --log <file>: the tool promises no files by default.
static class DiagnosticLog
{
    static string? path;

    public static void TurnOn(string logPath) => path = logPath;

    public static void Write(string message)
    {
        if (path is null) return;
        System.IO.File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
    }
}
