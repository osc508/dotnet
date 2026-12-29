using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Osc508;

/// <summary>What the terminal can take (§5.1). The defaults are what every terminal has to accept.</summary>
internal sealed record Capabilities : ITerminalEvent
{
    /// <summary>The largest single escape sequence, in bytes.</summary>
    public int Chunk { get; init; } = 4 * 1024;

    /// <summary>The largest message, in bytes of JSON.</summary>
    public int Message { get; init; } = 256 * 1024;

    public int Nodes { get; init; } = 2000;

    /// <summary>What the terminal wants back in every sequence, to tell the program from text that is only printed
    /// (§6.2). Never log it. Terminals from before draft 0.3.25 have none.</summary>
    public string? Key { get; init; }
}

/// <param name="Resync">The terminal rejected an update, rather than a consumer starting to want trees (§5).</param>
internal sealed record Demand(bool Resync) : ITerminalEvent;

internal sealed record Idle : ITerminalEvent;

/// <param name="Node">The id of the element to act on.</param>
/// <param name="Request">What to do, without the element's key.</param>
internal sealed record NodeAction(uint Node, ActionRequest Request) : ITerminalEvent;

/// <summary>One of the terminal's messages.</summary>
internal interface ITerminalEvent;

/// <summary>The protocol's escape sequences.</summary>
internal static partial class Wire
{
    /// <summary>Asks whether the terminal supports the protocol (§6.1).</summary>
    public const string Query = "\x1b[?2508$p";

    /// <summary>A question every terminal answers, so that no answer to the one before it means no (§6.1), and its
    /// answer to this one comes last (§6.6).</summary>
    public const string Fence = "\x1b[c";

    public const string Disable = "\x1b[?2508l";

    private const string Own = "\x1b]508;";

    /// <summary>Starts a session. The action modes are reset by the first, so they come after it (§6.2).</summary>
    public static string Enable(bool actions, bool textActions) =>
        "\x1b[?2508h" + (actions ? "\x1b[?2509h" : "") + (textActions ? "\x1b[?2510h" : "");

    /// <summary>Says that there's no tree right now (§4).</summary>
    public static string Clear(string? key) => $"{Own}{WithKey("t=clear", key)}\x1b\\";

    /// <summary>A sequence's parameters with the session key, if there is one (§6.2).</summary>
    private static string WithKey(string parameters, string? key) => key is null ? parameters : $"{parameters}:k={key}";

    /// <summary>A message as escape sequences no longer than the terminal takes (§3.3), each with the session key.
    /// <paramref name="group"/> is different for each message.</summary>
    public static List<string> ToSequences(string parameters, string payload, int group, Capabilities limits)
    {
        parameters = WithKey(parameters, limits.Key);
        var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=');

        string Wrap(string extra, string piece) => $"{Own}{parameters}{extra};{piece}\x1b\\";

        var whole = Wrap("", data);
        if (whole.Length <= limits.Chunk)
            return [whole];
        var room = limits.Chunk - Wrap(Invariant($":i={group}:n=99999:m=1"), "").Length;
        var sequences = new List<string>();
        for (var at = 0; at < data.Length; at += room)
        {
            var more = at + room < data.Length;
            var extra = Invariant($":i={group}:n={sequences.Count}") + (more ? ":m=1" : "");
            sequences.Add(Wrap(extra, more ? data.Substring(at, room) : data[at..]));
        }
        return sequences;
    }

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    [GeneratedRegex(@"\A\x1b\[\?2508;([0-9]{1,9})\$y\z", RegexOptions.CultureInvariant)]
    private static partial Regex ModeReportPattern();

    [GeneratedRegex(@"\A\x1b\[\?[0-9;]*c\z", RegexOptions.CultureInvariant)]
    private static partial Regex DeviceAttributesPattern();

    [GeneratedRegex(@"\A\x1b\[\?508;([0-9;]*)y\z", RegexOptions.CultureInvariant)]
    private static partial Regex MessagePattern();

    /// <summary>Reads a report on DEC private mode 2508: 1 and 2 mean the terminal speaks the protocol (§5).</summary>
    public static int? ModeReport(string sequence)
    {
        var match = ModeReportPattern().Match(sequence);
        return match.Success ? int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture) : null;
    }

    public static bool IsDeviceAttributes(string sequence) => DeviceAttributesPattern().IsMatch(sequence);

    /// <summary>Whether a sequence is the protocol's, whatever revision it's from.</summary>
    public static bool IsOwn(string sequence) =>
        sequence.StartsWith(Own, StringComparison.Ordinal)
        || MessagePattern().IsMatch(sequence)
        || ModeReportPattern().IsMatch(sequence);

    /// <summary>Reads one of the terminal's messages (§5, §9.3). Null if it isn't one that this version knows.
    /// </summary>
    public static ITerminalEvent? Read(string sequence)
    {
        if (sequence.StartsWith(Own, StringComparison.Ordinal))
            return ReadTextAction(sequence);
        var match = MessagePattern().Match(sequence);
        if (!match.Success)
            return null;
        var numbers = Array.ConvertAll(match.Groups[1].Value.Split(';'), Number);
        var p = numbers.AsSpan(1);
        switch (numbers[0])
        {
            case 1 when p.Length >= 5:
                var least = new Capabilities();
                return new Capabilities
                {
                    Chunk = AtLeast(least.Chunk, p[1] * 1024),
                    Message = AtLeast(least.Message, p[2] * 1024),
                    Nodes = AtLeast(least.Nodes, p[3]),
                    Key = SessionKey(p[5..]),
                };
            case 2:
                return new Demand(p.Length > 0 && p[0] == 1);
            case 3:
                return new Idle();
            case 4 when p.Length >= 3:
                // Each half of the id is 16 bits, and no node has the id 0.
                if (p[0] > 0xffff || p[1] > 0xffff || p[0] + p[1] == 0)
                    return null;
                if (p[2] is < 1 or > (int)ActionName.Custom)
                    return null;
                var node = (uint)(p[0] * 65536 + p[1]);
                var name = (ActionName)p[2];
                if (name != ActionName.Custom)
                    return new NodeAction(node, new ActionRequest("", name));
                if (p.Length < 4 || p[3] is < 1 or > 65535)
                    return null;
                return new NodeAction(node, new ActionRequest("", name) { CustomId = (int)p[3] });
            default:
                return null;
        }
    }

    /// <summary>An empty parameter is 0 (§5), and no number that means anything is longer than 10 digits.</summary>
    private static long Number(string digits) =>
        digits.Length == 0 ? 0 : long.Parse(digits.AsSpan(0, Math.Min(digits.Length, 12)), CultureInfo.InvariantCulture);

    private static int AtLeast(int least, long value) => (int)Math.Clamp(value, least, int.MaxValue);

    /// <summary>The key at the start of <paramref name="numbers"/>, if all of it is there and in range (§6.2).</summary>
    private static string? SessionKey(ReadOnlySpan<long> numbers)
    {
        if (numbers.Length < 3)
            return null;
        foreach (var number in numbers[..3])
        {
            if (number is < 1 or > 65535)
                return null;
        }
        return Invariant($"{numbers[0]}.{numbers[1]}.{numbers[2]}");
    }

    /// <summary>Reads a text action. It has to come in one piece, as every known terminal sends it.</summary>
    private static NodeAction? ReadTextAction(string sequence)
    {
        var end = sequence.EndsWith('\a') ? 1 : 2;
        var parts = sequence[Own.Length..^end].Split(';', 2);
        var pairs = new Dictionary<string, string>();
        foreach (var pair in parts[0].Split(':'))
        {
            if (pair.Split('=', 2) is [var name, var value])
                pairs[name] = value;
        }
        if (pairs.GetValueOrDefault("t") != "action")
            return null;
        var id = pairs.GetValueOrDefault("node", "");
        if (id.Length > 10 || !uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var node)
            || node == 0)
            return null;
        // Only the first chunk and the last at once is all of them (§3.3).
        if (pairs.GetValueOrDefault("n", "0") != "0" || pairs.GetValueOrDefault("m") == "1")
            return null;
        if (ReadRequest(pairs.GetValueOrDefault("do"), parts.Length > 1 ? parts[1] : "") is not { } request)
            return null;
        return new NodeAction(node, request);
    }

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static ActionRequest? ReadRequest(string? name, string payload)
    {
        try
        {
            payload = payload.TrimEnd('=');
            // .NET skips white space in base64, which nobody sends.
            if (payload.Any(char.IsWhiteSpace))
                return null;
            var bytes = Convert.FromBase64String(payload.PadRight((payload.Length + 3) / 4 * 4, '='));
            using var document = JsonDocument.Parse(StrictUtf8.GetString(bytes));
            var data = document.RootElement;
            if (data.ValueKind != JsonValueKind.Object)
                return null;
            switch (name)
            {
                case "set_value":
                    if (data.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.String)
                        return new ActionRequest("", ActionName.SetValue) { Value = value.GetString() };
                    return Finite(data, "num") is { } num
                        ? new ActionRequest("", ActionName.SetValue) { Num = num }
                        : null;
                case "set_selection":
                    return Offset(data, "anchor") is { } anchor && Offset(data, "focus") is { } focus
                        ? new ActionRequest("", ActionName.SetSelection) { Selection = new Selection(anchor, focus) }
                        : null;
                default:
                    return null;
            }
        }
        // Not base64, not UTF-8, not JSON, or half a surrogate pair, which isn't text.
        catch (Exception error) when (error is FormatException or ArgumentException or JsonException
            or InvalidOperationException)
        {
            return null;
        }
    }

    private static double? Finite(JsonElement data, string name) =>
        data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetDouble(out var number) && double.IsFinite(number)
            ? number
            : null;

    /// <summary>A whole number from 0, however it's written: 2.0 is one, and 1.5 isn't (§8.6).</summary>
    private static int? Offset(JsonElement data, string name) =>
        Finite(data, name) is { } number && number >= 0 && number % 1 == 0 ? (int)Math.Min(number, int.MaxValue) : null;
}
