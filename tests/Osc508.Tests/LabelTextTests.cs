using System.Linq;
using Xunit;

namespace Osc508.Tests;

public class LabelTextTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("  a \n\t b  ", "a b")]
    [InlineData("\u001b[1;31mred\u001b[0m text", "red text")]
    [InlineData("\u001b]8;;https://example.com\u001b\\link\u001b]8;;\a", "link")]
    [InlineData("\u001b(Bx", "x")]
    [InlineData("\u001b]never ends", "never ends")]
    [InlineData("│ a ──── b │", "a b")]
    [InlineData("█████░░ 50%", "50%")]
    [InlineData("⠋ Loading ⠙⠥ x", "Loading ⠙⠥ x")]
    [InlineData("a\u00a0\u3000b\ac", "a b c")]
    [InlineData("● on ✓", "● on ✓")]
    public void MakesTextOneLine(string text, string line) => Assert.Equal(line, LabelText.OneLine(text));

    [Fact]
    public void SplitsLongText()
    {
        Splits("");
        Splits(" kept  ", " kept  ");
        Splits(R("word ", 300), R("word ", 204) + "word", R("word ", 95));
        Splits(R("a", 600) + "\n" + R("b b", 200), R("a", 600), R("b b", 200));
        Splits("a\n" + R("bb ", 400), "a\n" + R("bb ", 340) + "bb", R("bb ", 59));
        Splits("a" + R("\n", 2000), "a");
        Splits(R("é", 1000), R("é", 512), R("é", 488));
        Splits("x" + R("é", 600), "x" + R("é", 511), R("é", 89));
        Splits(R("😀", 300), R("😀", 256), R("😀", 44));
    }

    [Fact]
    public void CountsCaretInCodePoints() => Assert.Equal(new Selection(2, 2), Selection.Caret("a😀b", 3));

    private static void Splits(string text, params string[] parts) => Assert.Equal(parts, LabelText.Split(text));

    private static string R(string text, int count) => string.Concat(Enumerable.Repeat(text, count));
}
