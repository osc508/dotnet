namespace Osc508;

/// <summary>Writes trees out for tests (§11.5).</summary>
internal static class Formatter
{
    public static string Format(Tree tree)
    {
        var lines = new List<string>();
        Add(lines, tree.Root, "", tree.Focus);
        return string.Join('\n', lines);
    }

    private static void Add(List<string> lines, Element element, string indent, string? focus)
    {
        var wired = new Wired(element);
        var parts = new List<string> { wired.Role };
        if (wired.Label is { } label)
            parts.Add(Json.Quote(label));
        if (element.Secret && element.Value is not null)
            parts.Add("value=\"\"");
        else if (wired.Value is { } value)
            parts.Add($"value={Json.Quote(value)}");
        if (wired.Placeholder is { } placeholder)
            parts.Add($"placeholder={Json.Quote(placeholder)}");
        if (wired.Description is { } description)
            parts.Add($"({description})");
        if (wired.Selected == true)
            parts.Add("selected");
        if (wired.Checked is { } isChecked)
            parts.Add($"checked={isChecked}");
        if (wired.Pressed is { } pressed)
            parts.Add(pressed ? "pressed=true" : "pressed=false");
        if (wired.Expanded is { } expanded)
            parts.Add(expanded ? "expanded" : "collapsed");
        if (wired.HasPopup is { } popup)
            parts.Add($"has_popup={popup}");
        if (wired.Orientation is { } orientation)
            parts.Add($"orientation={orientation}");
        parts.AddRange(wired.States.Where(state => state != "multiline"));
        if (wired.Level is { } level)
            parts.Add($"level={Names.Of(level)}");
        if (wired.Num is { } num)
            parts.Add($"num={Names.Of(num)}");
        if (wired.Pos is { } pos)
            parts.Add($"{Names.Of(pos)}/{(wired.Size is { } size ? Names.Of(size) : "?")}");
        if (wired.Selection is { } selection)
            parts.Add($"caret={Names.Of(selection.Focus)}");
        var actions = wired.Actions.Select(Names.Of).Concat(wired.CustomActions.Select(action => action.Label)).ToList();
        if (actions.Count > 0)
            parts.Add($"[{string.Join(", ", actions)}]");
        if (!string.IsNullOrEmpty(element.Key) && element.Key == focus)
            parts.Add("*");
        lines.Add(indent + string.Join(' ', parts));
        foreach (var child in element.Children)
            Add(lines, child, indent + "  ", focus);
    }
}
