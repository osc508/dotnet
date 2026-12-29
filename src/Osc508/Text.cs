using System.Text;

namespace Osc508;

/// <summary>The rules on text (§12.1), and offsets into it (§7.8).</summary>
internal static class Text
{
    private const string Ellipsis = "…";

    /// <summary>Replaces each control character with a space, so offsets into the text still hold, and cuts the text to
    /// a number of bytes without splitting a character. Half a surrogate pair isn't a character, so it's replaced too.
    /// </summary>
    public static string Clean(string text, int limit, bool lines = false)
    {
        StringBuilder? changed = null;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsSurrogatePair(text, i))
                i++;
            else if (char.IsSurrogate(c))
                (changed ??= new StringBuilder(text))[i] = '\ufffd';
            else if (IsControl(c, lines))
                (changed ??= new StringBuilder(text))[i] = ' ';
        }
        var clean = changed?.ToString() ?? text;
        // No UTF-16 unit takes more than 3 bytes.
        if (clean.Length * 3L <= limit || Encoding.UTF8.GetByteCount(clean) <= limit)
            return clean;
        var room = limit - Encoding.UTF8.GetByteCount(Ellipsis);
        var end = 0;
        foreach (var rune in clean.EnumerateRunes())
        {
            room -= rune.Utf8SequenceLength;
            if (room < 0)
                break;
            end += rune.Utf16SequenceLength;
        }
        return string.Concat(clean.AsSpan(0, end), Ellipsis);
    }

    /// <summary>Text for the program to put in an element, without control characters that nobody could have typed into
    /// it.</summary>
    public static string Typed(string text, bool lines)
    {
        var typed = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (!IsControl(c, lines))
                typed.Append(c);
        }
        return typed.ToString();
    }

    private static bool IsControl(char c, bool lines) => char.IsControl(c) && !(lines && c is '\n' or '\t');

    /// <summary>How many code points come before an index into a string.</summary>
    public static int CodePoints(string text, int index)
    {
        var count = 0;
        for (var at = 0; at < Math.Min(index, text.Length); count++)
            at += char.IsSurrogatePair(text, at) ? 2 : 1;
        return count;
    }

    /// <summary>The index into a string that has a number of code points before it.</summary>
    public static int Index(string text, int codePoints)
    {
        var at = 0;
        for (var count = 0; count < codePoints && at < text.Length; count++)
            at += char.IsSurrogatePair(text, at) ? 2 : 1;
        return at;
    }
}
