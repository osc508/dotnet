using System.Text;

namespace Osc508;

/// <summary>Writes one JSON object. .NET's own writer escapes emoji and other characters outside the basic plane, which
/// takes three times the room, and messages have a limit.</summary>
internal sealed class Json
{
    private readonly StringBuilder _text = new("{");

    public Json Raw(string name, string? json)
    {
        if (json is null)
            return this;
        if (_text.Length > 1)
            _text.Append(',');
        _text.Append('"').Append(name).Append("\":").Append(json);
        return this;
    }

    public Json Add(string name, string? value) => Raw(name, value is null ? null : Quote(value));

    public Json Add(string name, long? value) => Raw(name, value is { } number ? Names.Of(number) : null);

    public Json Add(string name, double? value) => Raw(name, value is { } number ? Names.Of(number) : null);

    public Json Add(string name, bool? value) => Raw(name, value is { } flag ? flag ? "true" : "false" : null);

    /// <summary>Adds a field only if it's true.</summary>
    public Json Flag(string name, bool value) => Raw(name, value ? "true" : null);

    /// <summary>Adds a field only if it has items.</summary>
    public Json List(string name, IReadOnlyCollection<string> items) =>
        Raw(name, items.Count > 0 ? $"[{string.Join(',', items)}]" : null);

    public override string ToString() => _text + "}";

    /// <summary>Text has been through <see cref="Text.Clean"/>, which leaves few characters to escape.</summary>
    public static string Quote(string clean)
    {
        var quoted = new StringBuilder(clean.Length + 2).Append('"');
        foreach (var c in clean)
        {
            _ = c switch
            {
                '"' or '\\' => quoted.Append('\\').Append(c),
                '\n' => quoted.Append("\\n"),
                '\t' => quoted.Append("\\t"),
                _ => quoted.Append(c),
            };
        }
        return quoted.Append('"').ToString();
    }
}
