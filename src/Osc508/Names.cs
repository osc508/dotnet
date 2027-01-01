using System.Globalization;

namespace Osc508;

/// <summary>What the protocol calls the library's constants.</summary>
internal static class Names
{
    private static readonly string[] Roles = Lower<Role>();
    private static readonly string[] Popups = Lower<Popup>();
    private static readonly string[] Orientations = Lower<Orientation>();
    private static readonly string[] Lives = Lower<Live>();
    private static readonly string[] Priorities = Lower<Priority>();
    private static readonly string[] Presentations = Lower<Presentation>();

    /// <summary>In the order of <see cref="ActionName"/>, which starts at 1.</summary>
    private static readonly string[] Actions =
    [
        "click", "focus", "expand", "collapse", "increment", "decrement", "scroll_into_view", "scroll_up",
        "scroll_down", "show_context_menu", "dismiss", "custom", "set_value", "set_selection",
    ];

    // A number that was cast to one of these and isn't one of its constants becomes the default, which is the first.
    public static string Of(Role role) => At(Roles, (int)role) ?? Roles[0];

    public static string Of(Live live) => At(Lives, (int)live) ?? Lives[0];

    public static string Of(Priority priority) => At(Priorities, (int)priority) ?? Priorities[0];

    public static string Of(Presentation presentation) => At(Presentations, (int)presentation) ?? Presentations[0];

    public static string? Of(Popup popup) => At(Popups, (int)popup);

    public static string? Of(Orientation orientation) => At(Orientations, (int)orientation);

    public static string? Of(ActionName action) => At(Actions, (int)action - 1);

    public static string Of(double number) =>
        // -0 and 0 are the same to everyone who reads them.
        (number == 0 ? 0 : number).ToString("R", CultureInfo.InvariantCulture);

    private static string? At(string[] names, int index) =>
        index >= 0 && index < names.Length ? names[index] : null;

    /// <summary>The protocol writes these in lower case with nothing between words, such as <c>menuitem</c>.</summary>
    private static string[] Lower<T>() where T : struct, Enum =>
        Array.ConvertAll(Enum.GetNames<T>(), name => name.ToLowerInvariant());
}
