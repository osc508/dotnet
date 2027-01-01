namespace Osc508;

/// <summary>What an element is. Roles are ARIA's (§7.6).</summary>
public enum Role
{
#pragma warning disable CS1591 // They're ARIA's, so ARIA explains them.
    Generic,
    Group,
    Region,
    Heading,
    Paragraph,
    Text,
    Separator,
    Toolbar,
    Document,
    Log,
    Status,
    Alert,
    Timer,
    Figure,
    Image,
    Note,
    Code,
    Terminal,

    Button,
    Link,
    Checkbox,
    Radio,
    RadioGroup,
    Switch,
    Textbox,
    Searchbox,
    Combobox,
    Slider,
    SpinButton,
    ProgressBar,
    Meter,
    Scrollbar,

    List,
    ListItem,
    Listbox,
    Option,
    Menu,
    MenuBar,
    MenuItem,
    MenuItemCheckbox,
    MenuItemRadio,
    TabList,
    Tab,
    TabPanel,
    Tree,
    TreeItem,
    Table,
    Grid,
    Row,
    RowGroup,
    Cell,
    GridCell,
    ColumnHeader,
    RowHeader,

    Dialog,
    AlertDialog,
    Tooltip,
#pragma warning restore CS1591
}

/// <summary>Something that can be done to an element (§9.1).</summary>
/// <remarks>Terminals send the first twelve as these numbers.</remarks>
public enum ActionName
{
    /// <summary>Do what the element is for, such as pressing a button.</summary>
    Click = 1,

    /// <summary>Move the user's attention to the element.</summary>
    Focus,

    /// <summary>Open the element.</summary>
    Expand,

    /// <summary>Close the element.</summary>
    Collapse,

    /// <summary>Raise the element's number by a step.</summary>
    Increment,

    /// <summary>Lower the element's number by a step.</summary>
    Decrement,

    /// <summary>Scroll until the element is on screen.</summary>
    ScrollIntoView,

    /// <summary>Scroll the element's content up.</summary>
    ScrollUp,

    /// <summary>Scroll the element's content down.</summary>
    ScrollDown,

    /// <summary>Open the element's context menu.</summary>
    ShowContextMenu,

    /// <summary>Close the element, such as a dialog.</summary>
    Dismiss,

    /// <summary>One of the element's <see cref="Element.CustomActions"/>. List it there, not in
    /// <see cref="Element.Actions"/>.</summary>
    Custom,

    /// <summary>Change the element's text or number.</summary>
    SetValue,

    /// <summary>Move the caret or the selection in the element's text.</summary>
    SetSelection,
}

/// <summary>What an element opens (§7.3).</summary>
public enum Popup
{
    /// <summary>A menu.</summary>
    Menu,

    /// <summary>A list to choose from.</summary>
    Listbox,

    /// <summary>A tree.</summary>
    Tree,

    /// <summary>A grid.</summary>
    Grid,

    /// <summary>A dialog.</summary>
    Dialog,
}

/// <summary>Which way an element runs (§7.3).</summary>
public enum Orientation
{
    /// <summary>From side to side.</summary>
    Horizontal,

    /// <summary>Up and down.</summary>
    Vertical,
}

/// <summary>How changes to an element are announced (§7.4).</summary>
public enum Live
{
    /// <summary>They aren't.</summary>
    Off,

    /// <summary>Once the screen reader has finished speaking.</summary>
    Polite,

    /// <summary>Right away.</summary>
    Assertive,
}

/// <summary>How soon an announcement is spoken.</summary>
public enum Priority
{
    /// <summary>Once the screen reader has finished speaking.</summary>
    Polite,

    /// <summary>Right away.</summary>
    Assertive,
}

/// <summary>Whether a tree stands in for the terminal's text or adds to it (§11.3).</summary>
public enum Presentation
{
    /// <summary>It stands in for the text.</summary>
    Replace,

    /// <summary>It adds to the text.</summary>
    Supplement,
}

/// <summary>Whether something is checked. A <see cref="bool"/> converts to one, so <c>Checked = done</c> works.
/// The third state is <see cref="Mixed"/>.</summary>
public readonly record struct Checked
{
    private enum State : byte
    {
        False,
        True,
        Mixed,
    }

    private readonly State _state;

    private Checked(State state) => _state = state;

    /// <summary>It isn't checked, but can be.</summary>
    public static Checked False => new(State.False);

    /// <summary>It's checked.</summary>
    public static Checked True => new(State.True);

    /// <summary>Some of what it stands for is checked.</summary>
    /// <remarks>This is only for a <c>checkbox</c> or <c>menuitemcheckbox</c> that stands for several others, when only
    /// some of them are checked (§7.3). Terminals take it for false on a <c>radio</c>, <c>menuitemradio</c> or
    /// <c>switch</c>.</remarks>
    public static Checked Mixed => new(State.Mixed);

    /// <summary>Converts a <see cref="bool"/>.</summary>
    public static implicit operator Checked(bool value) => FromBoolean(value);

    /// <summary>Converts a <see cref="bool"/>.</summary>
    public static Checked FromBoolean(bool value) => value ? True : False;

    /// <summary><c>false</c>, <c>true</c> or <c>mixed</c>, as in the protocol.</summary>
    public override string ToString() => _state switch
    {
        State.True => "true",
        State.Mixed => "mixed",
        _ => "false",
    };
}

/// <summary>An action of the program's own (§9.2).</summary>
/// <param name="Id">From 1 to 65535.</param>
/// <param name="Label">What the user is told it does.</param>
public readonly record struct CustomAction(int Id, string Label);

/// <summary>A caret, when both ends are equal, or a selection in an element's <see cref="Element.Value"/>.</summary>
/// <remarks>The protocol counts in code points. An index into a .NET string counts UTF-16 units, which is different
/// after characters like emoji, so convert with <see cref="FromIndexes"/> and <see cref="ToIndexes"/>.</remarks>
/// <param name="Anchor">Where the selection started, in code points.</param>
/// <param name="Focus">Where the caret is, in code points.</param>
public readonly record struct Selection(int Anchor, int Focus)
{
    /// <summary>Converts indexes into a .NET string.</summary>
    /// <param name="value">The element's text.</param>
    /// <param name="anchor">The index where the selection started.</param>
    /// <param name="focus">The index of the caret.</param>
    public static Selection FromIndexes(string value, int anchor, int focus) =>
        new(Text.CodePoints(value, anchor), Text.CodePoints(value, focus));

    /// <summary>Converts the index of a caret, with nothing selected, into a .NET string.</summary>
    /// <param name="value">The element's text.</param>
    /// <param name="index">The index of the caret.</param>
    public static Selection Caret(string value, int index) => FromIndexes(value, index, index);

    /// <summary>Converts to indexes into a .NET string.</summary>
    /// <param name="value">The element's text.</param>
    public (int Anchor, int Focus) ToIndexes(string value) => (Text.Index(value, Anchor), Text.Index(value, Focus));
}

/// <summary>A rectangle of cells, relative to the program's region: the whole screen for a fullscreen program.
/// Terminals use it to show what a screen reader is reading, so give it to the focused element and to those that take
/// actions.</summary>
/// <param name="Col">The leftmost column, from 0.</param>
/// <param name="Row">The top row, from 0.</param>
/// <param name="Cols">The width.</param>
/// <param name="Rows">The height.</param>
public readonly record struct Bounds(int Col, int Row, int Cols, int Rows)
{
    private bool HasCells => Cols > 0 && Rows > 0;

    /// <summary>The part that's inside another rectangle, such as the screen or the pane that the element is in. It's
    /// null if no cell of it is.</summary>
    /// <param name="to">The rectangle to stay inside.</param>
    public Bounds? Clip(Bounds to)
    {
        var (col, row) = (Math.Max(Col, to.Col), Math.Max(Row, to.Row));
        var cols = Math.Min((long)Col + Cols, (long)to.Col + to.Cols) - col;
        var rows = Math.Min((long)Row + Rows, (long)to.Row + to.Rows) - row;
        return cols > 0 && rows > 0 ? new Bounds(col, row, (int)cols, (int)rows) : null;
    }

    /// <summary>The smallest rectangle around both, such as for a label and the field next to it. One without cells
    /// doesn't count.</summary>
    /// <param name="other">The other rectangle.</param>
    public Bounds Union(Bounds other)
    {
        if (!other.HasCells)
            return this;
        if (!HasCells)
            return other;
        var (col, row) = (Math.Min(Col, other.Col), Math.Min(Row, other.Row));
        var cols = Math.Max((long)Col + Cols, (long)other.Col + other.Cols) - col;
        var rows = Math.Max((long)Row + Rows, (long)other.Row + other.Rows) - row;
        return new Bounds(col, row, (int)Math.Min(cols, int.MaxValue), (int)Math.Min(rows, int.MaxValue));
    }
}

/// <summary>One control and what's inside it (§7.3). Properties left out aren't sent.</summary>
/// <param name="role">What the element is.</param>
/// <param name="key">See <see cref="Key"/>.</param>
public sealed class Element(Role role, string? key = null)
{
    /// <summary>What the element is.</summary>
    public Role Role { get; set; } = role;

    /// <summary>Names the element, and has to be the same from one tree to the next for the terminal to see it as the
    /// same element. Use something that belongs to the thing shown, such as a file's path, rather than its row. Keys
    /// are unique in the whole tree. An element with no key is named after its parent and its place in it, and so is
    /// one whose key is already taken.</summary>
    /// <remarks>Items in a list need a key. Without one, an item that scrolls into another's place looks like the same
    /// item with a new label (§7.2).</remarks>
    public string? Key { get; set; } = key;

    /// <summary>The element's name, such as the text on a button.</summary>
    public string? Label { get; set; }

    /// <summary>The element's text, such as what's typed in a textbox. An empty one is sent too.</summary>
    public string? Value { get; set; }

    /// <summary>More about the element, which is read after its name.</summary>
    public string? Description { get; set; }

    /// <summary>A hint that's shown while the element is empty.</summary>
    public string? Placeholder { get; set; }

    /// <summary>The language of the element's text, such as <c>sv</c>.</summary>
    public string? Lang { get; set; }

    /// <summary>Actions the element accepts. The terminal offers no others.</summary>
    public IReadOnlyList<ActionName> Actions { get; set; } = [];

    /// <summary>Actions of the program's own. At most 16 are sent.</summary>
    public IReadOnlyList<CustomAction> CustomActions { get; set; } = [];

    /// <summary><see langword="false"/> says the element can be selected but isn't, which is different from leaving it
    /// out.</summary>
    public bool? Selected { get; set; }

    /// <summary>Whether the element is checked. Left out for one that can't be.</summary>
    public Checked? Checked { get; set; }

    /// <summary>Whether the element is open. Left out for one that doesn't open.</summary>
    public bool? Expanded { get; set; }

    /// <summary>Whether a toggle button is pressed. Left out for other buttons.</summary>
    public bool? Pressed { get; set; }

    /// <summary>What the element opens, such as a menu for a button that opens one. Left out for one that doesn't open
    /// anything of the kind.</summary>
    /// <remarks><see cref="Expanded"/> says whether that's open now.</remarks>
    public Popup? HasPopup { get; set; }

    /// <summary>Which way the element runs, if that isn't the usual way for its role. It tells people which arrow keys
    /// to press.</summary>
    /// <remarks>A <c>slider</c>, <c>tablist</c>, <c>toolbar</c>, <c>menubar</c> and <c>separator</c> are usually
    /// horizontal. A <c>scrollbar</c>, <c>listbox</c>, <c>menu</c> and <c>tree</c> are usually vertical, and a
    /// <c>radiogroup</c> has no usual way. Other roles can't have it (§7.3).</remarks>
    public Orientation? Orientation { get; set; }

    /// <summary>The element is still changing.</summary>
    public bool Busy { get; set; }

    /// <summary>The element can't be used right now.</summary>
    /// <remarks>Only for a <c>button</c>, <c>link</c>, <c>checkbox</c>, <c>switch</c>, <c>radio</c>, <c>radiogroup</c>,
    /// <c>textbox</c>, <c>searchbox</c>, <c>combobox</c>, <c>listbox</c>, <c>option</c>, <c>slider</c>,
    /// <c>spinbutton</c>, <c>scrollbar</c>, <c>menu</c>, <c>menubar</c>, <c>menuitem</c>, <c>menuitemcheckbox</c>,
    /// <c>menuitemradio</c>, <c>tablist</c>, <c>tab</c>, <c>tree</c>, <c>treeitem</c>, <c>grid</c>, <c>row</c>,
    /// <c>gridcell</c>, <c>columnheader</c>, <c>rowheader</c>, <c>group</c>, <c>toolbar</c>, or a <c>separator</c> that
    /// can have the focus (§7.3).</remarks>
    public bool Disabled { get; set; }

    /// <summary>The element has to be filled in.</summary>
    /// <remarks>Only for a <c>checkbox</c>, <c>switch</c>, <c>radiogroup</c>, <c>textbox</c>, <c>searchbox</c>,
    /// <c>combobox</c>, <c>listbox</c>, <c>tree</c>, <c>spinbutton</c>, <c>gridcell</c>, <c>columnheader</c> or
    /// <c>rowheader</c> (§7.3). A choice between radio buttons is required as a whole, so set it on the
    /// <c>radiogroup</c> and not on each <c>radio</c>.</remarks>
    public bool Required { get; set; }

    /// <summary>What's filled in isn't valid.</summary>
    public bool Invalid { get; set; }

    /// <summary>A secret, such as a password. Its value is never sent (§12.3).</summary>
    public bool Secret { get; set; }

    /// <summary>The element's value can have more than one line.</summary>
    public bool Multiline { get; set; }

    /// <summary>More than one of the element's items can be selected.</summary>
    public bool Multiselectable { get; set; }

    /// <summary>The element can be read but not changed.</summary>
    public bool ReadOnly { get; set; }

    /// <summary>The element's number, such as a slider's.</summary>
    public double? Num { get; set; }

    /// <summary>The lowest <see cref="Num"/> can be.</summary>
    public double? Min { get; set; }

    /// <summary>The highest <see cref="Num"/> can be.</summary>
    public double? Max { get; set; }

    /// <summary>How much <see cref="Num"/> changes at a time.</summary>
    public double? Step { get; set; }

    /// <summary>The element's place among its siblings, from 1.</summary>
    public int? Pos { get; set; }

    /// <summary>How many siblings there are. It may be more than the elements present, for long lists that only include
    /// what's on screen.</summary>
    public int? Size { get; set; }

    /// <summary>How deep a heading or a tree item is, from 1.</summary>
    public int? Level { get; set; }

    /// <summary>How many rows a table has, including those that aren't present.</summary>
    public int? Rows { get; set; }

    /// <summary>How many columns a table has, including those that aren't present.</summary>
    public int? Cols { get; set; }

    /// <summary>The row the element is in, from 0.</summary>
    public int? Row { get; set; }

    /// <summary>The column the element is in, from 0.</summary>
    public int? Col { get; set; }

    /// <summary>How changes to the element are announced.</summary>
    public Live? Live { get; set; }

    /// <summary>The caret or selection in <see cref="Value"/>.</summary>
    public Selection? Selection { get; set; }

    /// <summary>Where the element is on screen.</summary>
    public Bounds? Bounds { get; set; }

    /// <summary>Keys of the elements that name this one.</summary>
    public IReadOnlyList<string> LabelledBy { get; set; } = [];

    /// <summary>Keys of the elements that describe this one.</summary>
    public IReadOnlyList<string> DescribedBy { get; set; } = [];

    /// <summary>Keys of the elements that this one changes, such as the results of a search field.</summary>
    public IReadOnlyList<string> Controls { get; set; } = [];

    /// <summary>The key of the focused element's current item, such as the highlighted result of a search field.
    /// </summary>
    public string? ActiveDescendant { get; set; }

    /// <summary>What's inside the element.</summary>
    public IReadOnlyList<Element> Children { get; set; } = [];

    /// <summary>Connects this text field to the list that it filters (§7.10). It sets the field's
    /// <see cref="Controls"/> and <see cref="ActiveDescendant"/>, and <see cref="Expanded"/> if it's a combobox.
    /// An item that isn't in the list doesn't count. The field and the list need keys.</summary>
    /// <param name="list">The list, or null while it isn't showing.</param>
    /// <param name="current">The key of the item that Enter would choose.</param>
    /// <param name="atItem">Whether the user went to that item, such as with the arrow keys. It has to be false
    /// again as soon as a key edits the text or moves the caret, because screen readers only echo typing while
    /// the field has the focus.</param>
    /// <returns>The key to use as the tree's <see cref="Tree.Focus"/>.</returns>
    public string? ConnectList(Element? list, string? current, bool atItem)
    {
        if (Role == Role.Combobox) Expanded = list is not null;
        Controls = list?.Key is { } key ? [key] : [];
        if (current is null || list?.Shows(current) != true) current = null;
        ActiveDescendant = atItem ? null : current;
        return atItem && current is not null ? current : Key;
    }

    /// <summary>Whether something inside has the key.</summary>
    private bool Shows(string key) =>
        Children.Any(child => child.Key == key || child.Shows(key));
}

/// <summary>The part of the screen an inline program draws in (§7.5).</summary>
/// <param name="Rows">How many rows it has.</param>
/// <param name="Cursor">The region's row the cursor is on after a frame, from 0. The last one if it's left out.</param>
public readonly record struct Region(int Rows, int? Cursor = null);

/// <summary>A program's whole interface, as it is on screen now.</summary>
/// <param name="root">The element that everything else is in.</param>
public sealed class Tree(Element root)
{
    /// <summary>The element that everything else is in.</summary>
    public Element Root { get; set; } = root;

    /// <summary>The key of the element the user's attention is on. Left out, or missing from the tree, means the root.
    /// </summary>
    public string? Focus { get; set; }

    /// <summary>Whether the tree stands in for the terminal's text or adds to it.</summary>
    public Presentation Presentation { get; set; }

    /// <summary>The part of the screen the program draws in. Left out for fullscreen programs.</summary>
    public Region? Region { get; set; }

    /// <summary>Writes the tree out as it would be sent, for a test to compare, one element to a line, without a
    /// terminal (§11.5):
    /// <code>
    /// group "Files"
    ///   option "main.cs" selected 1/2 [click] *
    /// </code>
    /// The focus is marked with a star. Don't log the result: it has everything that's on screen in it (§12.4).
    /// </summary>
    public string Format() => Formatter.Format(this);
}

/// <summary>Something a consumer asked the program to do.</summary>
/// <param name="Key">The key of the element to act on.</param>
/// <param name="Name">What to do.</param>
public sealed record ActionRequest(string Key, ActionName Name)
{
    /// <summary>For <see cref="ActionName.Custom"/>, the id of one of the element's
    /// <see cref="Element.CustomActions"/>.</summary>
    public int? CustomId { get; init; }

    /// <summary>For <see cref="ActionName.SetValue"/>, unless <see cref="Num"/> is there. It has no control characters,
    /// except for line breaks and tabs if the element is multiline.</summary>
    public string? Value { get; init; }

    /// <summary>For <see cref="ActionName.SetValue"/> on an element with a number.</summary>
    public double? Num { get; init; }

    /// <summary>For <see cref="ActionName.SetSelection"/>.</summary>
    public Selection? Selection { get; init; }
}
