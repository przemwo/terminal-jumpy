using TerminalJumpy;
using Xunit;

namespace TerminalJumpy.Tests;

public class JumpLabelsTests
{
    static IReadOnlyList<ScreenRow> Screen(params string[] lines) =>
        lines.Select((text, line) => new ScreenRow(line, text)).ToList();

    public class when_finding_words_on_the_screen
    {
        [Fact]
        public void given_words_separated_by_spaces__then_each_word_is_found_where_it_stands()
        {
            var words = JumpLabels.FindWords(Screen("  Ran shell command"));

            Assert.Equal(
                [new JumpWord(0, 2, 5, "Ran"), new JumpWord(0, 6, 11, "shell"), new JumpWord(0, 12, 19, "command")],
                words);
        }

        [Fact]
        public void given_frame_spinner_and_bullet_characters__then_they_are_not_words()
        {
            var words = JumpLabels.FindWords(Screen("● ─── │ ✻ -> agents"));

            Assert.Equal([new JumpWord(0, 13, 19, "agents")], words);
        }
    }

    public class when_labelling_words
    {
        [Fact]
        public void given_several_words__then_labels_follow_the_home_row_letters()
        {
            var labeled = JumpLabels.LabelWords(JumpLabels.FindWords(Screen("one two three")));

            Assert.Equal(["aa", "as", "ad"], labeled.Select(word => word.Label));
        }

        [Fact]
        public void given_more_words_than_two_letters_can_name__then_the_extra_words_get_no_label()
        {
            var crowdedScreen = Screen(string.Join(" ", Enumerable.Repeat("w", JumpLabels.MaxLabels + 5)));

            var labeled = JumpLabels.LabelWords(JumpLabels.FindWords(crowdedScreen));

            Assert.Equal(676, labeled.Count);
        }
    }

    public class when_typing_label_letters
    {
        static readonly IReadOnlyList<JumpWord> Words = JumpLabels.FindWords(Screen("one two three"));

        [Fact]
        public void given_both_letters_of_a_label__then_that_word_is_picked()
        {
            var (afterFirst, _) = JumpState.Start(Words).TypeLetter('a');
            var (_, picked) = afterFirst.TypeLetter('s');

            Assert.Equal("two", picked?.Text);
        }

        [Fact]
        public void given_only_the_first_letter_of_a_label__then_no_word_is_picked_yet()
        {
            var (state, picked) = JumpState.Start(Words).TypeLetter('a');

            Assert.Equal("a", state.Typed);
            Assert.Null(picked);
        }

        [Fact]
        public void given_a_capital_letter__then_it_counts_as_the_same_small_letter()
        {
            var (afterFirst, _) = JumpState.Start(Words).TypeLetter('A');
            var (_, picked) = afterFirst.TypeLetter('D');

            Assert.Equal("three", picked?.Text);
        }

        [Fact]
        public void given_a_letter_no_label_starts_with__then_the_letter_is_ignored()
        {
            var (state, picked) = JumpState.Start(Words).TypeLetter('z');

            Assert.Equal("", state.Typed);
            Assert.Null(picked);
        }

        [Fact]
        public void given_a_second_letter_that_no_label_continues_with__then_the_first_letter_stays_typed()
        {
            var (afterFirst, _) = JumpState.Start(Words).TypeLetter('a');
            var (state, picked) = afterFirst.TypeLetter('z');

            Assert.Equal("a", state.Typed);
            Assert.Null(picked);
        }
    }

    public class when_pressing_backspace
    {
        static readonly IReadOnlyList<JumpWord> Words = JumpLabels.FindWords(Screen("one two three"));

        [Fact]
        public void given_one_letter_typed__then_the_letter_is_undone()
        {
            var (afterFirst, _) = JumpState.Start(Words).TypeLetter('a');

            Assert.Equal("", afterFirst.EraseLetter().Typed);
        }

        [Fact]
        public void given_no_letter_typed__then_nothing_changes()
        {
            var start = JumpState.Start(Words);

            Assert.Equal(start, start.EraseLetter());
        }
    }

    public class when_placing_a_word_on_screen_cells
    {
        [Fact]
        public void given_an_emoji_before_the_word__then_the_word_starts_one_cell_further_than_its_characters_suggest()
        {
            var row = "🙂 ok";

            Assert.Equal(3, CellColumns.ColumnOf(row, row.IndexOf("ok", StringComparison.Ordinal)));
        }

        [Fact]
        public void given_rows_padded_to_the_terminal_width__then_the_column_count_is_that_width()
        {
            var rows = Screen("ab   ", "     ", "abcde");

            Assert.Equal(5, CellColumns.ColumnCountOf(rows));
        }
    }

    public class when_aiming_at_the_first_cell_of_a_word
    {
        static readonly TerminalScreen Terminal = new(
            IntPtr.Zero, new System.Drawing.Rectangle(0, 0, 400, 100), OriginX: 100, OriginY: 50,
            CellWidth: 10, CellHeight: 20, ColumnCount: 40, Control: null!, Rows: Screen("ab cd", "  ef"));

        [Fact]
        public void given_a_word_in_the_middle_of_a_row__then_the_point_is_the_center_of_its_first_cell()
        {
            var word = new JumpWord(0, 3, 5, "cd");

            Assert.Equal(new System.Windows.Point(135, 60), Terminal.CenterOfFirstCell(word));
        }

        [Fact]
        public void given_a_word_on_a_later_row__then_the_point_is_one_row_height_lower_per_row()
        {
            var word = new JumpWord(1, 2, 4, "ef");

            Assert.Equal(new System.Windows.Point(125, 80), Terminal.CenterOfFirstCell(word));
        }
    }

    public class when_choosing_how_to_clear_the_selection_in_mark_mode
    {
        [Fact]
        public void given_a_word_in_the_middle_of_a_row__then_the_cursor_steps_right_and_back_left()
        {
            Assert.Equal(CursorMoves.RightThenLeft, MarkCursorPlan.For(column: 5, columnCount: 80));
        }

        [Fact]
        public void given_a_word_at_the_first_column__then_the_cursor_steps_right_and_back_left()
        {
            Assert.Equal(CursorMoves.RightThenLeft, MarkCursorPlan.For(column: 0, columnCount: 80));
        }

        [Fact]
        public void given_a_word_in_the_last_column__then_the_selection_shrinks_with_shift_and_left()
        {
            Assert.Equal(CursorMoves.ShiftLeft, MarkCursorPlan.For(column: 79, columnCount: 80));
        }
    }

    public class when_taking_the_first_character_of_a_word
    {
        [Fact]
        public void given_a_plain_word__then_it_is_the_first_letter()
        {
            Assert.Equal("c", MarkCursorPlan.FirstTextElement("charlie"));
        }

        [Fact]
        public void given_a_word_starting_with_an_emoji__then_both_halves_of_the_emoji_are_taken()
        {
            Assert.Equal("🙂", MarkCursorPlan.FirstTextElement("🙂ok"));
        }
    }
}
