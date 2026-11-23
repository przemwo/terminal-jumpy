namespace TerminalJumpy;

public sealed record ScreenRow(int Line, string Text);

// EndIndex is exclusive. Indexes point into ScreenRow.Text, not into screen columns.
public sealed record JumpWord(int Line, int StartIndex, int EndIndex, string Text);

public sealed record LabeledWord(string Label, JumpWord Word);

public static class JumpLabels
{
    const string LabelLetters = "asdfghjklqwertyuiopzxcvbnm";

    public static readonly int MaxLabels = LabelLetters.Length * LabelLetters.Length;

    // Frames, spinners, bullets and punctuation (─ │ ● ✻ - : >) have no letter or digit; labelling them only adds noise.
    static bool IsWordText(string text) => text.Any(char.IsLetterOrDigit);

    public static IReadOnlyList<JumpWord> FindWords(IReadOnlyList<ScreenRow> rows)
    {
        var words = new List<JumpWord>();
        foreach (var row in rows)
        {
            var index = 0;
            while (index < row.Text.Length)
            {
                if (char.IsWhiteSpace(row.Text[index])) { index++; continue; }
                var start = index;
                while (index < row.Text.Length && !char.IsWhiteSpace(row.Text[index])) index++;
                var text = row.Text[start..index];
                if (IsWordText(text)) words.Add(new JumpWord(row.Line, start, index, text));
            }
        }
        return words;
    }

    public static string LabelFor(int index) =>
        $"{LabelLetters[index / LabelLetters.Length]}{LabelLetters[index % LabelLetters.Length]}";

    // Words past MaxLabels get no label: two letters cannot name them.
    public static IReadOnlyList<LabeledWord> LabelWords(IReadOnlyList<JumpWord> words) =>
        words.Take(MaxLabels).Select((word, index) => new LabeledWord(LabelFor(index), word)).ToList();

    public static bool IsJumpLetter(char key) => LabelLetters.Contains(char.ToLowerInvariant(key));
}

public sealed record JumpState(IReadOnlyList<LabeledWord> LabeledWords, string Typed)
{
    public static JumpState Start(IReadOnlyList<JumpWord> words) => new(JumpLabels.LabelWords(words), "");

    public (JumpState State, JumpWord? PickedWord) TypeLetter(char letter)
    {
        var typed = Typed + char.ToLowerInvariant(letter);
        var matches = LabeledWords.Where(labeled => labeled.Label.StartsWith(typed, StringComparison.Ordinal)).ToList();
        if (matches.Count == 0) return (this, null);
        if (typed.Length < 2) return (this with { Typed = typed }, null);
        return (this with { Typed = "" }, matches[0].Word);
    }

    public JumpState EraseLetter() => Typed != "" ? this with { Typed = Typed[..^1] } : this;
}
