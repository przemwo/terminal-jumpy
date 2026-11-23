namespace TerminalJumpy;

public enum CursorMoves { RightThenLeft, ShiftLeft }

public static class MarkCursorPlan
{
    public static CursorMoves For(int column, int columnCount) =>
        column >= columnCount - 1 ? CursorMoves.ShiftLeft : CursorMoves.RightThenLeft;

    public static string FirstTextElement(string wordText) =>
        char.IsHighSurrogate(wordText[0]) && wordText.Length > 1 ? wordText[..2] : wordText[..1];
}
