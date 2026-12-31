using System.Text;
using System.Text.RegularExpressions;

namespace Osc508;

/// <summary>Gets text that a program shows ready for a label or an announcement.</summary>
public static class LabelText
{
    private static readonly Regex Escapes = new(
        @"\x1b(?:\[[0-?]*[ -/]*[@-~]|[\]PX^_][^\x07\x1b]*(?:\x07|\x1b\\)|[ -/]*[0-~])",
        RegexOptions.CultureInvariant);

    /// <summary>Makes text one line, for a label. It takes out what only means something to the eye: colors and other
    /// escape sequences, box drawing and blocks, a braille pattern on its own, which is a frame of a spinner, and the
    /// spaces and line breaks that line things up.</summary>
    /// <param name="text">The text.</param>
    public static string OneLine(string text)
    {
        var plain = text.Contains('\x1b') ? Escapes.Replace(text, "") : text;
        var line = new StringBuilder(plain.Length);
        for (var at = 0; at < plain.Length; at++)
        {
            var start = at;
            while (at < plain.Length && !IsGap(plain[at]))
                at++;
            if (at == start || (at == start + 1 && plain[start] is >= '\u2800' and <= '\u28ff'))
                continue;
            if (line.Length > 0)
                line.Append(' ');
            line.Append(plain, start, at - start);
        }
        return line.ToString();
    }

    private static bool IsGap(char c) =>
        char.IsWhiteSpace(c) || char.IsControl(c) || c is >= '\u2500' and <= '\u259f';

    /// <summary>Splits text into parts that each fit into one label or one announcement, which are cut off otherwise.
    /// It splits at line ends or spaces if it can, and drops the spaces there. Empty text has no parts.</summary>
    /// <param name="text">The text.</param>
    public static IReadOnlyList<string> Split(string text)
    {
        var parts = new List<string>();
        var start = 0;
        while (start < text.Length)
        {
            // Where the part has to end, and how far a line end has to be to split there.
            var end = start;
            var half = -1;
            var bytes = 0;
            foreach (var rune in text.AsSpan(start).EnumerateRunes())
            {
                if (half < 0 && bytes >= Wired.MaxText / 2)
                    half = end;
                bytes += rune.Utf8SequenceLength;
                if (bytes > Wired.MaxText)
                    break;
                end += rune.Utf16SequenceLength;
            }
            if (end == text.Length)
            {
                parts.Add(text[start..]);
                break;
            }
            var cut = end;
            if (!IsSpace(text[end]))
            {
                var line = text.LastIndexOf('\n', end - 1);
                var space = end - 1;
                while (space >= start && !IsSpace(text[space]))
                    space--;
                if (line >= half)
                    cut = line;
                else if (space >= start)
                    cut = space;
            }
            var last = cut;
            while (last > start && IsSpace(text[last - 1]))
                last--;
            if (last > start)
                parts.Add(text[start..last]);
            start = cut;
            while (start < text.Length && IsSpace(text[start]))
                start++;
        }
        return parts;
    }

    private static bool IsSpace(char c) => c is ' ' or (>= '\t' and <= '\r');
}
