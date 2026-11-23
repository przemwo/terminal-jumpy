using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace TerminalJumpy;

// Screen coordinates are physical pixels, as UI Automation reports them; the app is per-monitor DPI aware to match.
public sealed record TerminalScreen(
    IntPtr Window,
    System.Drawing.Rectangle Bounds,
    double OriginX,
    double OriginY,
    double CellWidth,
    double CellHeight,
    int ColumnCount,
    AutomationElement Control,
    IReadOnlyList<ScreenRow> Rows)
{
    public System.Drawing.RectangleF CellsOf(int line, string rowText, int startIndex, int endIndex)
    {
        var startColumn = CellColumns.ColumnOf(rowText, startIndex);
        var endColumn = CellColumns.ColumnOf(rowText, endIndex);
        return new System.Drawing.RectangleF(
            (float)(OriginX + startColumn * CellWidth),
            (float)(OriginY + line * CellHeight),
            (float)((endColumn - startColumn) * CellWidth),
            (float)CellHeight);
    }

    public System.Windows.Point CenterOfFirstCell(JumpWord word)
    {
        var cell = CellsOf(word.Line, Rows[word.Line].Text, word.StartIndex, word.StartIndex + 1);
        return new System.Windows.Point(cell.X + cell.Width / 2, cell.Y + cell.Height / 2);
    }

    public int ColumnOf(JumpWord word) => CellColumns.ColumnOf(Rows[word.Line].Text, word.StartIndex);
}

public static class CellColumns
{
    static int WidthOf(string text, int index)
    {
        var character = text[index];
        if (char.IsLowSurrogate(character)) return 0;
        if (char.IsHighSurrogate(character)) return 2;
        return character switch
        {
            >= 'ᄀ' and <= 'ᅟ' => 2,
            >= '⺀' and <= '꓏' => 2,
            >= '가' and <= '힣' => 2,
            >= '豈' and <= '﫿' => 2,
            >= '︰' and <= '﹏' => 2,
            >= '＀' and <= '｠' => 2,
            >= '￠' and <= '￦' => 2,
            _ => 1,
        };
    }

    // The terminal pads every row to its full width, so the widest row tells the real column count; the control bounds also include padding and the scrollbar.
    public static int ColumnCountOf(IReadOnlyList<ScreenRow> rows) =>
        rows.Count == 0 ? 0 : rows.Max(row => ColumnOf(row.Text, row.Text.Length));

    public static int ColumnOf(string text, int index)
    {
        var column = 0;
        for (var i = 0; i < index && i < text.Length; i++) column += WidthOf(text, i);
        return column;
    }
}

public static class TerminalReader
{
    public static TerminalScreen Read(IntPtr window)
    {
        var control = FindTermControl(window)
            ?? throw new InvalidOperationException("No terminal text found in this window.");
        var pattern = (TextPattern)control.GetCurrentPattern(TextPattern.Pattern);
        var visible = pattern.GetVisibleRanges().FirstOrDefault()
            ?? throw new InvalidOperationException("The terminal shows no text.");

        var lines = Regex.Split(visible.GetText(-1), "\r?\n");
        var rows = lines.Select((text, line) => new ScreenRow(line, text)).ToList();

        var firstCell = visible.Clone();
        firstCell.MoveEndpointByRange(TextPatternRangeEndpoint.End, firstCell, TextPatternRangeEndpoint.Start);
        firstCell.ExpandToEnclosingUnit(TextUnit.Character);
        var cellRects = firstCell.GetBoundingRectangles();
        if (cellRects.Length == 0 || double.IsInfinity(cellRects[0].X))
            throw new InvalidOperationException("The terminal text has no position on screen.");
        var cell = cellRects[0];

        var bounds = control.Current.BoundingRectangle;
        return new TerminalScreen(
            window,
            System.Drawing.Rectangle.Round(new System.Drawing.RectangleF((float)bounds.X, (float)bounds.Y, (float)bounds.Width, (float)bounds.Height)),
            cell.X,
            cell.Y,
            cell.Width,
            cell.Height,
            CellColumns.ColumnCountOf(rows),
            control,
            rows);
    }

    // The first TextPattern in the tree is a tab title, so only the TermControl class counts as a terminal.
    public static AutomationElement? FindTermControl(IntPtr window)
    {
        var root = AutomationElement.FromHandle(window);
        var focused = AutomationElement.FocusedElement;
        if (focused is not null && IsTermControl(focused) && IsInside(root, focused)) return focused;

        var hasText = new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty, true);
        return root.FindAll(TreeScope.Descendants, hasText)
            .Cast<AutomationElement>()
            .Where(IsTermControl)
            .Where(element => !element.Current.IsOffscreen && !element.Current.BoundingRectangle.IsEmpty)
            .OrderByDescending(element => element.Current.BoundingRectangle.Width * element.Current.BoundingRectangle.Height)
            .FirstOrDefault();
    }

    static bool IsTermControl(AutomationElement element) =>
        element.Current.ClassName == "TermControl"
        && (bool)element.GetCurrentPropertyValue(AutomationElement.IsTextPatternAvailableProperty);

    static bool IsInside(AutomationElement root, AutomationElement element) =>
        element.Current.ProcessId == root.Current.ProcessId;
}
