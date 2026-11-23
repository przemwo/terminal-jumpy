using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TerminalJumpy;

sealed class JumpOverlay : Form
{
    static readonly Color SeeThrough = Color.FromArgb(1, 0, 1);
    static readonly Color LabelBackground = Color.FromArgb(255, 214, 0);
    const double PeekOpacity = 0.2;

    readonly TerminalScreen screen;
    readonly Font labelFont;
    JumpState state;

    const double LabelTextScale = 0.65;
    const double LabelLift = 0.2;
    const int LabelPadding = 2;
    readonly Size labelLetterSize;

    public JumpWord? PickedWord { get; private set; }

    public JumpOverlay(TerminalScreen screen, IReadOnlyList<JumpWord> words)
    {
        this.screen = screen;
        state = JumpState.Start(words);
        labelFont = new Font("Consolas", (float)(screen.CellHeight * LabelTextScale), FontStyle.Bold, GraphicsUnit.Pixel);
        labelLetterSize = TextRenderer.MeasureText("W", labelFont, Size.Empty, TextFormatFlags.NoPadding);

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = screen.Bounds;
        BackColor = SeeThrough;
        TransparencyKey = SeeThrough;
        DoubleBuffered = true;
    }

    public void Cancel() => Close();

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!isClosing) Close();
    }

    // Closing hands the focus back to the terminal, which deactivates this form while it is still closing.
    bool isClosing;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        isClosing = true;
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        var hasModifiers = (keyData & (Keys.Control | Keys.Alt)) != 0;

        if (key == Keys.Escape) { Close(); return true; }
        if (key == Keys.Space) { Opacity = PeekOpacity; return true; }
        if (key == Keys.Back) { state = state.EraseLetter(); Invalidate(); return true; }
        if (!hasModifiers && key is >= Keys.A and <= Keys.Z)
        {
            TypeLetter((char)('a' + (key - Keys.A)));
            return true;
        }
        return true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode == Keys.Space) Opacity = 1;
    }

    void TypeLetter(char letter)
    {
        if (!JumpLabels.IsJumpLetter(letter)) return;
        var (next, picked) = state.TypeLetter(letter);
        state = next;
        if (picked is not null)
        {
            PickedWord = picked;
            Close();
            return;
        }
        Invalidate();
    }

    RectangleF LocalCells(JumpWord word, int startIndex, int endIndex)
    {
        var cells = screen.CellsOf(word.Line, screen.Rows[word.Line].Text, startIndex, endIndex);
        cells.Offset(-Bounds.X, -Bounds.Y);
        return cells;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        // Anti-aliased edges would blend with the see-through color and leave a coloured fringe.
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;

        foreach (var labeled in state.LabeledWords)
        {
            if (!labeled.Label.StartsWith(state.Typed, StringComparison.Ordinal)) continue;
            var cells = LocalCells(labeled.Word, labeled.Word.StartIndex, labeled.Word.StartIndex);
            var box = new Rectangle(
                (int)cells.X,
                (int)(cells.Y - screen.CellHeight * LabelLift),
                labelLetterSize.Width * 2 + LabelPadding * 2,
                labelLetterSize.Height);
            using var background = new SolidBrush(LabelBackground);
            graphics.FillRectangle(background, box);
            var typed = labeled.Label[..state.Typed.Length].ToUpperInvariant();
            var remaining = labeled.Label[state.Typed.Length..].ToUpperInvariant();
            var textStart = new Point(box.X + LabelPadding, box.Y);
            TextRenderer.DrawText(graphics, typed, labelFont, textStart, Color.Gray, TextFormatFlags.NoPadding);
            var afterTyped = textStart with { X = textStart.X + labelLetterSize.Width * typed.Length };
            TextRenderer.DrawText(graphics, remaining, labelFont, afterTyped, Color.Black, TextFormatFlags.NoPadding);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) labelFont.Dispose();
        base.Dispose(disposing);
    }
}
