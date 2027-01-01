namespace Osc508;

/// <summary>A copy of an element that fits the limits (§13) and the rules on text (§12.1). Text that's too long is cut.
/// </summary>
internal sealed class Wired
{
    public const int MaxText = 1024;
    private const int MaxValue = 16 * 1024;
    private const int MaxCustomActions = 16;

    /// <summary>The most columns or rows a terminal can have.</summary>
    public const int MaxCells = 65535;

    public string Role { get; }
    public string? Label { get; }
    public string? Value { get; }
    public string? Description { get; }
    public string? Placeholder { get; }
    public string? Lang { get; }
    public List<ActionName> Actions { get; } = [];
    public List<CustomAction> CustomActions { get; } = [];
    public bool? Selected { get; }
    public Checked? Checked { get; }
    public bool? Expanded { get; }
    public bool? Pressed { get; }
    public string? HasPopup { get; }
    public string? Orientation { get; }

    /// <summary>The names of the states that are on, in the protocol's order.</summary>
    public List<string> States { get; } = [];
    public double? Num { get; }
    public double? Min { get; }
    public double? Max { get; }
    public double? Step { get; }
    public int? Pos { get; }
    public int? Size { get; }
    public int? Level { get; }
    public int? Rows { get; }
    public int? Cols { get; }
    public int? Row { get; }
    public int? Col { get; }
    public string? Live { get; }
    public Selection? Selection { get; }
    public Bounds? Bounds { get; }

    /// <summary>Whether the element's value can have more than one line.</summary>
    public bool HasLines { get; }

    public Wired(Element element)
    {
        HasLines = element.Multiline || element.Role is Osc508.Role.Document or Osc508.Role.Code or Osc508.Role.Log;
        Role = Names.Of(element.Role);
        Label = Short(element.Label);
        Description = Short(element.Description);
        Placeholder = Short(element.Placeholder);
        Lang = Short(element.Lang);
        // A secret's value stays here, and so does how long it is (§12.3).
        if (!element.Secret)
        {
            Value = element.Value is null ? null : Text.Clean(element.Value, MaxValue, HasLines);
            if (element.Selection is { } selection)
            {
                var length = Text.CodePoints(Value ?? "", int.MaxValue);
                Selection = new Selection(
                    Math.Clamp(selection.Anchor, 0, length), Math.Clamp(selection.Focus, 0, length));
            }
        }
        foreach (var action in element.Actions)
        {
            // The custom ones are listed by their labels instead (§9.1).
            if (action != ActionName.Custom && Names.Of(action) is not null)
                Actions.Add(action);
        }
        foreach (var action in element.CustomActions)
        {
            if (action.Id is >= 1 and <= 65535 && CustomActions.Count < MaxCustomActions)
                CustomActions.Add(new CustomAction(action.Id, Text.Clean(action.Label, MaxText)));
        }
        Selected = element.Selected;
        Checked = element.Checked;
        Expanded = element.Expanded;
        Pressed = element.Pressed;
        HasPopup = element.HasPopup is { } popup ? Names.Of(popup) : null;
        Orientation = element.Orientation is { } orientation ? Names.Of(orientation) : null;
        State("busy", element.Busy);
        State("disabled", element.Disabled);
        State("required", element.Required);
        State("invalid", element.Invalid);
        State("secret", element.Secret);
        State("multiline", element.Multiline);
        State("multiselectable", element.Multiselectable);
        State("readonly", element.ReadOnly);
        Num = Finite(element.Num);
        Min = Finite(element.Min);
        Max = Finite(element.Max);
        Step = Finite(element.Step);
        Pos = From(1, element.Pos);
        Size = From(1, element.Size);
        Level = From(1, element.Level);
        Rows = From(1, element.Rows);
        Cols = From(1, element.Cols);
        Row = From(0, element.Row);
        Col = From(0, element.Col);
        Live = element.Live is { } live ? Names.Of(live) : null;
        Bounds = element.Bounds is { } bounds ? Cells(bounds) : null;
    }

    /// <summary>Adds everything but what depends on other elements.</summary>
    public Json Write(Json json)
    {
        json.Add("role", Role)
            .Add("label", Label)
            .Add("value", Value)
            .Add("description", Description)
            .Add("placeholder", Placeholder)
            .Add("lang", Lang)
            .List("actions", Actions.ConvertAll(action => $"\"{Names.Of(action)}\""))
            .List("custom_actions", CustomActions.ConvertAll(action =>
                new Json().Add("id", action.Id).Add("label", action.Label).ToString()))
            .Add("selected", Selected)
            .Raw("checked", Checked is not { } value ? null : value == Osc508.Checked.Mixed ? "\"mixed\"" : value.ToString())
            .Add("expanded", Expanded)
            .Add("pressed", Pressed)
            .Add("has_popup", HasPopup)
            .Add("orientation", Orientation);
        foreach (var state in States)
            json.Flag(state, true);
        return json
            .Add("num", Num)
            .Add("min", Min)
            .Add("max", Max)
            .Add("step", Step)
            .Add("pos", Pos)
            .Add("size", Size)
            .Add("level", Level)
            .Add("rows", Rows)
            .Add("cols", Cols)
            .Add("row", Row)
            .Add("col", Col)
            .Add("live", Live)
            .Raw("selection", Selection is { } selection
                ? new Json().Add("anchor", selection.Anchor).Add("focus", selection.Focus).ToString()
                : null)
            .Raw("bounds", Bounds is { } b ? $"[{b.Col},{b.Row},{b.Cols},{b.Rows}]" : null);
    }

    private void State(string name, bool on)
    {
        if (on)
            States.Add(name);
    }

    private static string? Short(string? text) => string.IsNullOrEmpty(text) ? null : Text.Clean(text, MaxText);

    private static double? Finite(double? value) => value is { } number && double.IsFinite(number) ? number : null;

    private static int? From(int least, int? value) => value >= least ? value : null;

    /// <summary>The cells that bounds cover, without what's above or to the left of the screen (§7.5).</summary>
    private static Bounds Cells(Bounds bounds)
    {
        static (int Start, int Length) Span(int start, int length)
        {
            var first = Math.Clamp(start, 0, MaxCells);
            return (first, (int)Math.Clamp((long)start + length - first, 0, MaxCells));
        }

        var (left, width) = Span(bounds.Col, bounds.Cols);
        var (top, height) = Span(bounds.Row, bounds.Rows);
        return new Bounds(left, top, width, height);
    }
}
